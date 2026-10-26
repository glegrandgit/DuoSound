# Notes de version

## 0.1.0 — 26 octobre 2026

Première version de validation Windows 11 : deux pipelines WASAPI, tampons bornés
avec correction de dérive, volumes logiciels indépendants, délai avant démarrage,
interface française claire/sombre, tray, préférences et arrêt événementiel.
Installateur autonome universel x64/ARM64, sans élévation, construit en CI Windows.

Limites : troisième sortie source silencieuse matériellement nécessaire ; aucun
loopback par processus ni driver virtuel ; aucun test Bluetooth physique ; aucune
signature de code. Ce n’est pas une certification de compatibilité Surface.
