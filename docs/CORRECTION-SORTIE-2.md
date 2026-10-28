# Investigation du deuxième casque — 0.1.1

## Cause confirmée et incertitude matérielle

Référence auditée : d21ca5a, version 0.1.0. Deux AdaptiveBuffer étaient déjà
alloués séparément, avec des curseurs, gains et verrous distincts. OnData copiait
le même PCM dans chacun. Les trois IDs source/casque1/casque2 étaient vérifiés
distincts ; la boucle sélectionnait devices[i+1]. Aucune file partagée destructive,
réutilisation du premier ID ou mise à zéro systématique du gain 2 n’a été trouvée.

Défaut confirmé : OutputProvider.Read déclenchait Requested au premier remplissage ;
AudioSession.Start attendait seulement ce drapeau pour valider les deux sorties.
Or NAudio 2.2.1, WasapiOut.PlayThread, appelle FillBuffer AVANT IAudioClient.Start.
Le drapeau pouvait donc être vrai avant le démarrage natif. PlaybackState.Playing
était également posé avant le lancement du worker dans NAudio.

C’est une preuve insuffisante de démarrage, pas une preuve que ce défaut explique
à lui seul le silence physique signalé. PlaybackStopped existait déjà ; le chemin
précédent ne permettait ni d’exposer le HRESULT natif de Start ni de contrôler une
soumission postérieure sur les deux sorties. La cause physique reste NON ÉTABLIE.

## Correction délimitée

Le DSP, la capture, le PCM 48 kHz stéréo float, les règles de routage et l’installateur
sont conservés. Seul le rendu WasapiOut est remplacé par un adaptateur instrumenté :

- WasapiRenderEndpoint active l’ID choisi sur son worker, garde les HRESULT réels
  via PreserveSig et possède ses clients IAudioClient/IAudioRenderClient/IClock et
  son événement. La conversion nominale appartient au moteur partagé Windows.
- EndpointPlaybackWorker ne complète Ready qu’après Start réussi ET une soumission
  de rendu postérieure. Un échec empêche le démarrage de toute la session.
- DualOutputPipelines rend le fan-out de production testable : chaque copie part
  du PCM original. Un consommateur ou un gain ne modifie pas l’autre sortie.
- Initialize, Start, rendu, Stop et libération COM restent sur le worker propriétaire.
  Les diagnostics sont conservés après l’arrêt jusqu’au prochain démarrage.

Aucun repli silencieux vers un casque unique. Aucun changement du volume global.

## Diagnostic sans terminal

Avec la version 0.1.1, démarrer le partage puis ouvrir **Détails de diagnostic** et
cliquer **Copier le diagnostic**. Le rapport reste disponible si le lancement a
échoué. Répéter avec les casques inversés et comparer les deux rapports.

Seuls les IDs techniques des endpoints et des compteurs sont copiés. Aucun nom
de casque, nom d’utilisateur, chemin, échantillon ou empreinte audio n’est inclus.
Rien n’est envoyé automatiquement ; ne transmettre le rapport que volontairement.

Pour chaque slot :

- InitializationHResult : retour réel de IAudioClient.Initialize ; null si non atteint.
- StartHResult : retour réel de Start ; null si non tenté.
- FailureHResult / Stage : résultat d’échec et étape.
- EnqueuedFrames / ConsumedFrames : trames originales copiées / retirées du FIFO.
- GeneratedPcmFrames : trames générées par le DSP ; distinctes des zéros d’amorçage.
- SubmittedFrames : trames soumises à Windows, préremplissage silencieux compris.
- PostStartRenderRequests : soumissions postérieures au Start natif réussi.
- NativeClockFrames : position déclarée par IAudioClock, si disponible.
- OccupancyFrames, Underruns, Overruns, SoftwareGain, TargetGain : état du DSP.

Les instantanés sont pris par sortie pendant que l’audio continue ; de petits écarts
transitoires entre compteurs sont possibles. Les trames soumises et l’horloge native
ne prouvent pas l’émission acoustique. CaptureSetupResult concerne le retour du setup
NAudio ; le HRESULT du Start capture natif n’est pas exposé par cette bibliothèque.

## Distinguer les causes lors de l’essai physique

Vérifier les trois IDs et la source du film. Arrêter DuoSound doit couper les copies,
mais pas le son original de la source : éviter de confondre original et copie.

Si CapturePackets augmente et un seul FIFO reçoit, inspecter le fan-out. Si les deux
reçoivent mais un seul consomme, examiner le HRESULT et le compteur post-Start de
cette sortie. Si les deux consomment et soumettent à gain non nul, vérifier le mixeur
par application/endpoint Windows, la sourdine, le profil stéréo/mains libres puis
le pilote et le son réellement entendu. Ne pas remettre les volumes à fond.

## Vérifications

Les tests utilisent les mêmes workers, fan-out et buffers que la production, avec
deux faux endpoints déterministes. Ils couvrent PCM équivalent, rendu non nul,
ordre inversé, indépendance des curseurs/gains, préremplissage avant Start, échecs
HRESULT et libération sur le thread propriétaire. La suite précédente est conservée.

Un test Windows distinct active réellement Core Audio puis recherche un ID absent :
il vérifie le marshaling COM, l’HRESULT d’échec et l’absence de faux Start. Ce n’est
pas un test de lecture sur un endpoint réel ou sur Bluetooth.

Sur macOS : 33 tests PASS, 0 FAIL, 0 SKIP. La compilation croisée de l’interface
et du test Windows est passée sans avertissement ni erreur. Les reçus CI Windows
livrés décrivent les vérifications supplémentaires de la version finale.
**Deux casques physiques Windows : NOT TESTED. Problème utilisateur : NON VALIDÉ.**

## Contrats consultés

[NAudio 2.2.1, WasapiOut](https://github.com/naudio/NAudio/blob/v2.2.1/NAudio.Wasapi/WasapiOut.cs)
montre le préremplissage avant le démarrage natif.
[Microsoft, IAudioClient.Start](https://learn.microsoft.com/windows/win32/api/audioclient/nf-audioclient-iaudioclient-start)
et [Initialize](https://learn.microsoft.com/windows/win32/api/audioclient/nf-audioclient-iaudioclient-initialize)
définissent les appels et résultats natifs utilisés par l’adaptateur.
