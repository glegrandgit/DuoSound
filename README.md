# DuoSound 0.2.0

**Le son se partage.** Application Windows 11 native, gratuite et locale, sans compte ni télémétrie. Licence MIT.

**État : NOT READY pour un usage courant.** Le silence du deuxième casque observé sur le matériel n’a pas encore de cause établie et n’a pas été vérifié sur deux casques physiques avec cette version. Une troisième sortie distincte reste nécessaire comme source de capture : cette restriction fondamentale n’est pas résolue. Les tests simulés et l’installation ne prouvent pas la lecture Bluetooth. [Rapport 0.2.0](docs/RAPPORT-0.2.0.md).

## Installer et mettre à jour

Téléchargez l’artefact `DuoSound-Windows-Installer` du workflow Windows, puis transférez `DuoSound-Setup.exe` sur le PC. Fermez DuoSound et double-cliquez sur le nouvel installateur ; suivez l’assistant. Le runtime est inclus et les préférences de la version précédente sont conservées pendant la mise à jour. Démarrez ensuite DuoSound depuis le menu Démarrer. Désinstallation : Paramètres Windows → Applications → DuoSound → Désinstaller.

L’installateur n’est pas signé : Windows peut afficher un avertissement SmartScreen. Vérifiez sa provenance et sa somme SHA256 ; ne désactivez pas les protections. Les builds autonomes x64 et ARM64 sont produits séparément et réunis dans l’installateur. ARM64 physique reste à vérifier.

## Utilisation et limite impérative

Connectez les casques dans Windows, ajoutez de une à dix sorties et réglez leurs volumes. Dans « Source audio », sélectionnez une sortie Windows active **distincte de tous les casques** et assurez-vous que son haut-parleur est silencieux physiquement. La source doit recevoir le son des applications : un son envoyé explicitement ailleurs ne sera pas capturé. Confirmez la condition avant « Écouter ensemble ». DuoSound ne modifie pas la sortie par défaut et n’installe aucun pilote. Arrêtez le partage avant de changer la source. [Guide](docs/GUIDE-FR.md) · [Dépannage](docs/DEPANNAGE.md).

Une source réellement silencieuse distincte peut ne pas être disponible ; le Surface avec uniquement ses haut-parleurs et deux casques n’est pas validé. La correction de dérive et le réglage de délai n’assurent pas une synchronisation acoustique parfaite. Le délai évolue progressivement. Dix sorties logicielles ne garantissent pas dix connexions Bluetooth simultanées.

## Diagnostic et confidentialité

Le diagnostic peut être copié dans l’application ; il contient des étiquettes anonymisées, les états, erreurs et compteurs, sans échantillon audio. Un test individuel émet un signal puis demande si vous l’avez entendu. Une écriture acceptée par Windows ne prouve pas que le son a été entendu. Les échantillons sont en mémoire volatile uniquement.

## Développement

Le workflow `.github/workflows/windows-release.yml` lance les tests, l’expérience isolée de capture par processus, les builds autonomes et l’installateur Inno Setup, puis vérifie l’installation, le démarrage WPF, la désinstallation et la migration depuis 0.1.1. L’expérience de capture par processus n’est **pas** utilisée par l’application. [Architecture](docs/ARCHITECTURE.md) · [Historique de l’investigation du slot 2](docs/CORRECTION-SORTIE-2.md) · [Notes de version](CHANGELOG.md).
