> Historique 0.1.0 conservé. Pour 0.1.1, lire [CORRECTION-SORTIE-2.md](CORRECTION-SORTIE-2.md) et les rapports CI de la nouvelle livraison.

# Rapport d’ingénierie — DuoSound 0.1.0

## Réalisation

Application C#/.NET 10 et WPF, sans navigateur embarqué. Capture WASAPI loopback,
deux sorties WASAPI partagées indépendantes, conversion de format, tampons fixes,
correction de dérive bornée, gains progressifs indépendants et réglage de délai.
Interface française claire/sombre, onboarding, préférences, notifications,
zone de notification, démarrage Windows optionnel, arrêt sur interruption/veille.

Aucun enregistrement audio sur disque, compte, serveur, abonnement ou analyse
d’usage. Paramètres JSON uniquement dans LocalAppData. Détails techniques en mémoire.

## Routage et raison du choix

Trois sorties actives distinctes : source du film et deux casques. La lecture de
DuoSound ne retourne jamais à sa source, évitant la recapture numérique propre à
l’application. La source continue à émettre : elle doit être silencieuse
matériellement. Cette condition est confirmée par l’utilisateur, non mesurée.
Aucun réglage de sortie ou de volume Windows n’est modifié automatiquement.

Ce choix évite un pilote virtuel et des interfaces de routage non documentées,
mais **ne réalise pas** l’objectif universel « Surface seul + deux casques ».
Le loopback avec exclusion du processus serait une évolution à implémenter et
valider. Voir ARCHITECTURE.md pour les alternatives et les limites précises.

## Tests exécutés

- macOS ARM64 : 19 tests audio PASS (0 échec, 0 ignoré), puis 4 tests du cycle
  de vie PASS. Compilation croisée de l’interface sans avertissement ni erreur.
- Windows, runner GitHub Windows Server 2025 x64 : **23 PASS, 0 FAIL, 0 SKIP,
  durée 29 s**, exécution [40309952507](https://github.com/mrlegrandg-debug/DuoSound/actions/runs/40309952507).
- Quatre simulations intégrées de 2 h chacune : dérive ±250 / ±1000 ppm ;
  occupation bornée, zéro débordement et zéro sous-alimentation dans ces scénarios.
- Tests de sous-alimentation, débordement, silence, alignement stéréo, gain,
  concurrence producteur/lecteur, routes dangereuses, préférences et corruption,
  changement d’ID ambigu, perte de périphérique dans le modèle de cycle de vie.
- Construction Windows des distributions autonomes x64 et ARM64 : PASS.
- Construction Inno Setup, installation x64, ouverture WPF sans audio,
  vérification des en-têtes PE x64/ARM64 et désinstallation : PASS sur ce runner.

La vérification WPF utilise --smoke-test et ouvre l’interface sans initialiser
Core Audio. Ce n’est pas un test de capture ni de rendu. Le runner possède le SDK ;
la livraison finale contrôle aussi la présence du runtime autonome dans le paquet.
L’exécution ARM64 et l’installation en compte standard Windows 11 sont NOT TESTED.

Les premiers essais CI ont échoué sur l’installation d’une ancienne version
Inno Setup puis sur le code de retour de son aide. Ces erreurs ont été corrigées.
Le reçu de livraison final désigne l’exécution correspondant au fichier fourni.

## Compatibilité et limites restantes

**NOT TESTED** : Surface, Windows 11 réel, deux casques physiques, Bluetooth,
formats matériels, absence de son dans la pièce, rendu acoustique, synchronisation
avec l’image, longue écoute réelle, performances CPU/mémoire, déconnexion et veille
réelles, clavier/lecteur d’écran/DPI et mise à niveau. Aucune marque n’est filtrée,
mais aucune compatibilité matérielle n’est certifiée.

L’horodatage est celui de réception des paquets, pas celui du signal acoustique.
Les statistiques des tampons ne mesurent pas le délai radio Bluetooth. Les pertes
peuvent produire du silence ; la correction ne promet ni absence de craquement
sur matériel réel ni synchronisation parfaite. Contenu protégé et mode exclusif
peuvent empêcher la capture. Troisième source silencieuse obligatoire.

## Livraison et installation simple

L’artefact GitHub Actions DuoSound-Windows-Installer contient DuoSound-Setup.exe,
SHA256.txt et verification.json. L’installateur inclut les deux architectures et
sélectionne la bonne ; aucun runtime ou outil développeur n’est requis pour le
chemin normal. Raccourcis et désinstallation sont configurés. Il n’est pas signé :
SmartScreen peut avertir. Ne désactivez pas les protections Windows.

Pour votre mère : transférer DuoSound-Setup.exe, double-cliquer, Installer,
Terminer. Une personne doit ensuite préparer la source silencieuse, connecter les
deux casques et valider réellement la configuration avant usage autonome.
Voir GUIDE-FR.md. Aucune publication publique ou mise à jour automatique.

## Verdict

**NOT READY pour l’usage normal demandé sur le Surface.** Un installateur réel
et des tests automatisés sont livrés, mais le routage simplifié universel et la
validation audio physique sont encore des conditions non satisfaites.
