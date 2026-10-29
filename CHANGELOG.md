# Notes de version

## 0.3.0 — version de test

- Interface limitée à deux casques ; arrêt si un flux échoue ou est déconnecté.
- Assistant de validation physique avec tests individuels, réponses d’écoute, problèmes constatés, chronomètres 30 minutes / 2 heures et diagnostic copiable.
- Les préférences de sorties supplémentaires de 0.2.0 sont conservées hors de la sélection principale.
- Mode direct expérimental sans troisième sortie : Windows joue sur un casque, DuoSound copie vers l’autre. Le volume du casque direct dépend de Windows ou du casque. Les routes particulières des applications peuvent entraîner des doublons.
- Limites bloquantes : cause du deuxième casque muet non confirmée ; mode direct et Bluetooth réels non testés.

# Notes de version

## 0.2.0 — 2026-10-29

- Graphe de 1 à 10 sorties logicielles indépendantes, ajout/retrait et gestion partielle des erreurs.
- Interface WPF repensée, volumes et décalages individuels, thèmes, diagnostic copiable et test sonore confirmé par l’utilisateur.
- Migration des préférences à deux casques et essais simulés de distribution et de cycle de vie.
- Expérience de capture par processus séparée : non utilisée pour le routage de l’application.
- **Limites critiques :** source distincte physiquement silencieuse toujours nécessaire ; cause du deuxième casque silencieux non établie ; lecture physique Bluetooth non testée.

# Notes de version

## 0.1.1 — 28 octobre 2026

Contrôle de démarrage corrigé : chaque sortie doit confirmer le succès de son
IAudioClient.Start et une soumission de rendu postérieure avant de déclarer le
partage actif. Le préremplissage n’est plus utilisé comme preuve de démarrage.
Chaque worker possède son endpoint, son client, son événement et sa file.
Le fan-out et le DSP existants sont conservés et couverts par des tests à deux
endpoints simulés : PCM équivalent, ordre inversé, consommation et gains indépendants.

Diagnostic JSON copiable : IDs des endpoints, HRESULT réels d’initialisation et
de démarrage, formats, état, trames copiées/consommées/soumises, occupation,
sous-alimentations/débordements, gain logiciel et horloge native si disponible.
Aucun échantillon, nom de casque, compte utilisateur ou chemin n’est exporté.

Le défaut de contrôle du démarrage est confirmé dans le code. Son lien avec le
casque 2 muet n’a pas été établi sans rapport ni essai sur la machine concernée.
La correction physique reste NON VALIDÉE. Le routage à trois endpoints est conservé.


## 0.1.0 — 26 octobre 2026

Première version de validation Windows 11 : deux pipelines WASAPI, tampons bornés
avec correction de dérive, volumes logiciels indépendants, délai avant démarrage,
interface française claire/sombre, tray, préférences et arrêt événementiel.
Installateur autonome universel x64/ARM64, sans élévation, construit en CI Windows.

Limites : troisième sortie source silencieuse matériellement nécessaire ; aucun
loopback par processus ni driver virtuel ; aucun test Bluetooth physique ; aucune
signature de code. Ce n’est pas une certification de compatibilité Surface.
