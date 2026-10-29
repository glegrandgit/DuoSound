# DuoSound 0.3.0 — version de test

**Deux casques. Un même son.** Application Windows 11 gratuite et locale.

> **Important : cette version n’est pas prête pour un usage courant.** La cause du deuxième casque silencieux n’est pas établie et la lecture simultanée sur deux casques Bluetooth réels n’a pas été vérifiée. Le nouveau mode direct est expérimental et n’a pas encore été essayé sur les casques réels : il utilise un casque comme sortie par défaut Windows et envoie une copie à l’autre. Un ancien mode utilisant une troisième sortie reste disponible.

## Télécharger l’installateur Windows

1. Ouvrez [la page de la version 0.3.0 de test](https://github.com/mrlegrandg-debug/DuoSound/releases/tag/v0.3.0-preview).
2. Si GitHub vous le demande, connectez-vous avec un compte autorisé à accéder à ce dépôt **privé**.
3. Sous **Assets**, cliquez sur **DuoSound-Setup.exe**. Vous pouvez aussi [télécharger directement DuoSound-Setup.exe](https://github.com/mrlegrandg-debug/DuoSound/releases/download/v0.3.0-preview/DuoSound-Setup.exe).
4. Transférez le fichier sur le PC Windows, fermez une ancienne version de DuoSound, puis double-cliquez sur le fichier et suivez l’assistant. Aucun outil de développement ni installation de .NET n’est nécessaire.

Les préférences sont conservées lors de la mise à jour. L’installateur est non signé : Windows peut afficher SmartScreen. Vérifiez la provenance et l’empreinte SHA256 publiée avec la version ; ne désactivez pas les protections. Pour désinstaller : Paramètres Windows → Applications → DuoSound → Désinstaller.

Si la page ne s’ouvre pas, vérifiez que le compte GitHub possède l’accès au dépôt. Le dépôt étant privé, les liens ne sont pas publics. En alternative, dans l’onglet **Actions**, ouvrez l’exécution Windows réussie correspondant à 0.3.0 et téléchargez l’artefact **DuoSound-Windows-Installer** ; les artefacts Actions expirent après 30 jours.

## Essayer les deux casques

1. Connectez les deux casques à Windows et ajoutez leurs sorties dans DuoSound.
2. Cliquez sur **Vérifier les deux casques**, puis testez chaque casque seul à un volume confortable.
3. Dans les paramètres audio Windows, choisissez l’un des deux casques comme **sortie par défaut**. Laissez activé le mode direct de DuoSound : Windows joue sur ce casque et DuoSound envoie une copie au second. Réglez le volume du casque direct dans Windows ou sur le casque. Ce mode est expérimental.
4. Cliquez sur **Écouter ensemble**, lancez le film et répondez aux questions de l’assistant. Un démarrage de flux et des trames soumises ne démontrent pas qu’un son est entendu.
5. En cas de problème, cliquez sur **Copier le diagnostic et mes réponses** et transmettez le texte à la personne qui vous aide. Aucun son n’est enregistré. Si le casque 2 est muet, refaites l’essai en inversant les casques.

L’assistant propose un chronomètre de 30 minutes et un de deux heures. La durée écoulée ne prouve pas la qualité ou la stabilité acoustique : il faut encore indiquer ce que vous entendez. [Protocole complet](docs/VALIDATION-0.3.0.md) · [Dépannage](docs/DEPANNAGE.md).

## Ce qui reste à vérifier

Le mode direct capture la sortie Windows par défaut et ne reproduit la copie que sur l’autre casque. Une application configurée pour jouer directement sur ce second casque peut toutefois y produire un son doublé ou échapper au partage. La capture Windows par processus a été activée dans une expérience séparée, mais n’est pas intégrée au partage. Le retard Bluetooth réel n’est pas mesuré et aucune synchronisation parfaite n’est garantie. La capacité du Surface et le problème du deuxième casque restent à tester physiquement.

Le code, les tests, les limitations, les fichiers d’installation et la documentation sont dans ce dépôt. [Architecture](docs/ARCHITECTURE.md) · [Notes de version](CHANGELOG.md) · [Rapport 0.3.0](docs/RAPPORT-0.3.0.md).
