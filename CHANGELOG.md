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
