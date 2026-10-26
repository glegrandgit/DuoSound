# Rapport d’ingénierie — DuoSound 0.1.0

Rapport de travail, à compléter avec les reçus Windows avant livraison.

Implémenté : cœur DSP borné, capture/rendu WASAPI séparés, interface WPF française,
préférences locales, notifications de périphériques, arrêt sur interruption,
zone de notification, démarrage optionnel et configuration Inno Setup autonome.

Routage : troisième sortie source obligatoire, distincte des deux sorties casque.
L’isolation numérique est contrôlée par le code. La source doit être silencieuse
matériellement ; cette condition n’est pas détectable par l’application.

Validation locale : 19 tests PASS, 0 FAIL, 0 SKIP, dont 4 simulations de dérive
sur 2 heures de temps audio chacune. Ce sont des simulations, pas des écoutes.
La compatibilité physique et les performances Windows restent NOT TESTED.

L’installateur et le rapport d’installation seront issus de GitHub Actions Windows.
Consulter la version finale du rapport et les artefacts de la dernière exécution.

Verdict à ce stade : **NOT READY** pour l’usage normal demandé sur le Surface.
La présence d’un installateur ne changera pas les limites de routage et de matériel.
