# Matrice de validation

| Contrôle | Preuve / résultat |
|---|---|
| Cœur portable .NET 10 / macOS ARM64 | PASS : 19 tests, 0 échec, 0 ignoré, 2 min 46 s |
| Dérive synthétique | PASS : 4 simulations de 2 h, ±250 / ±1000 ppm |
| Bornes mémoire, sous-alimentation, gains, stéréo | PASS : tests du cœur |
| Routage dangereux rejeté | PASS : 5 cas + route valide |
| Préférences, JSON corrompu, ID réapparié ambigu | PASS : tests du cœur |
| Compilation WPF Windows | PENDING : voir rapport final / CI |
| Installation, démarrage WPF et désinstallation x64 | PENDING : CI |
| Structure PE ARM64 | PENDING : CI |
| Exécution native ARM64 | NOT TESTED |
| Deux endpoints réels, 44,1 / 48 kHz | NOT TESTED |
| Bluetooth Classic, deux marques, Surface | NOT TESTED |
| Absence de feedback et de son original sur le Surface | NOT TESTED |
| Mesure acoustique, image/son et effet spectral | NOT TESTED |
| Deux heures de lecture physique, CPU et mémoire | NOT TESTED |
| Déconnexion/reconnexion et callbacks Windows | NOT TESTED |
| Veille, changement de format, sortie par défaut | NOT TESTED |
| Navigation clavier, lecteur d’écran, DPI 100/150/200 % | NOT TESTED |
| Mise à niveau depuis ancienne version | NOT TESTED |
| Signature de code / SmartScreen réputation | NOT SIGNED |

## Protocole matériel à exécuter

Noter modèle Surface, architecture, version Windows, adaptateur/pilote Bluetooth,
modèles et firmwares des deux casques. Vérifier d’abord la lecture individuelle.
Préparer une source tierce silencieuse matériellement. Vérifier que la source
n’est ni un casque sélectionné ni une sortie rebouclée par un logiciel tiers.

Émettre un fichier local à clics, observer les deux canaux avec mesure acoustique
commune. Relever le décalage initial, à 15/30/60/120 minutes, les compteurs et
occupations des tampons. Séparer dérive des tampons et dérive acoustique.
Tester 44,1/48 kHz, silence de plusieurs minutes, pause/reprise, changement de
format, navigateur, lecteur local et contenu protégé (capture possiblement absente).

Déconnecter chacun des casques ; vérifier arrêt des deux, message compréhensible,
reconnexion et reprise manuelle. Tester veille, changement de sortie, sortie de
l’application, fermeture masquée et Quitter, installation/désinstallation sans admin,
relance et préférences. Contrôler l’absence d’audio après arrêt et de processus
résiduel après Quitter. Consigner chaque échec, sans assimiler ce protocole à un test
réalisé. Aucune case NOT TESTED ne devient PASS sans preuve.
