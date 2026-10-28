# DuoSound 0.1.1

**Un ordinateur. Deux casques. Le même son.**

Utilitaire Windows 11 x64 / ARM64, C# .NET 10, WPF et WASAPI. Gratuit,
local, sans compte, sans télémétrie ni stockage audio. Licence MIT.

## Deuxième casque : diagnostic 0.1.1

[Investigation et limites](docs/CORRECTION-SORTIE-2.md) ·
[Remplacer la version installée](docs/REMPLACER-VERSION.md).
Le contrôle du démarrage a été corrigé. Les sorties sont instrumentées séparément.
Le silence physique du slot 2 reste à revalider sur les deux casques réels.

## État réel

Version de validation. **NOT READY pour un usage normal tant que les essais
physiques et la validation du routage sur le Surface ne sont pas terminés.**
Consulter [le rapport](docs/RAPPORT.md) et [la matrice](docs/VALIDATION.md).
Un succès de compilation, d’installation ou de simulation ne prouve pas la
lecture Bluetooth. Aucun modèle de casque ni Surface n’est certifié ici.

## Installer

Le workflow `Windows installer` produit l’artefact `DuoSound-Windows-Installer`
contenant **DuoSound-Setup.exe**, sa somme SHA256 et le résultat de vérification.
Téléchargez l’archive depuis l’exécution GitHub Actions, extrayez-la puis
transférez uniquement l’installateur sur Windows. Aucune connexion à GitHub
n’est nécessaire sur le Surface une fois le fichier transféré.

1. Double-cliquez sur `DuoSound-Setup.exe`.
2. Lisez la limitation de source, puis choisissez Installer.
3. Terminez l’installation et ouvrez DuoSound.

L’installateur choisit la version native x64 ou ARM64, contient le runtime,
crée les raccourcis Bureau et Démarrer, et installe pour l’utilisateur courant.
Désinstallation : Paramètres Windows → Applications → Applications installées
→ DuoSound → Désinstaller. Les préférences et l’entrée de démarrage sont retirées.

L’installateur est **non signé** ; Windows peut afficher SmartScreen. Ne
désactivez aucune protection. Vérifiez la provenance et l’empreinte du fichier.
Les versions portables autonomes sont des livrables secondaires.

## Limite de routage à lire avant utilisation

Cette version requiert **trois sorties Windows actives et distinctes** : une
source et deux casques. La source ne reçoit jamais la lecture DuoSound.
Cela interdit une boucle de recapture numérique. Le film doit jouer sur cette
source ; le son des autres sorties ne sera pas capturé.

La source continue aussi à jouer normalement. Elle doit être silencieuse
**matériellement**, par exemple un écran dont les haut-parleurs sont coupés.
DuoSound ne coupe pas le volume Windows : cette action peut aussi couper le
loopback. Le Surface avec seulement ses haut-parleurs et deux casques n’est
pas une configuration validée. Cette limite empêche de présenter DuoSound
comme une solution universelle « deux casques, un bouton ».

Le contrôle de confirmation est volontaire, non mémorisé et obligatoire à chaque
lancement. Aucun pilote, sortie virtuelle ou réglage système silencieux n’est
installé. [Architecture et alternatives](docs/ARCHITECTURE.md).

## Utiliser

[Guide très court](docs/GUIDE-FR.md) · [Dépannage](docs/DEPANNAGE.md)

## Construire et vérifier

La compilation de référence et l’empaquetage se font sur Windows via
`.github/workflows/windows-release.yml`. Le workflow publie une distribution
autonome par architecture, construit Inno Setup et vérifie installation,
ouverture WPF sans audio et désinstallation sur le runner x64.
Il vérifie les en-têtes PE des deux exécutables ; cela ne teste pas ARM64.

Sur un poste développeur Windows avec .NET 10 SDK et Inno Setup 6.7.1 :
`./scripts/build.ps1` puis `./scripts/test-install.ps1`.
Sur macOS : `dotnet test tests/DuoSound.Tests -c Release` vérifie uniquement
le cœur portable. L’interface et Core Audio demandent Windows.

## Versions et mises à jour

Version SemVer dans Directory.Build.props et installer/DuoSound.iss.
Aucun serveur ni mise à jour automatique. Une version future se distribue par
installateur complet, avec empreinte publiée séparément. Avant distribution
publique : signature Authenticode avec horodatage et tests de mise à niveau.
Aucune GitHub Release publique n’est créée automatiquement.
