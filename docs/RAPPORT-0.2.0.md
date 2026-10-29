# Rapport d’ingénierie 0.2.0

## Constats et portes de qualité

- **A — Fan-out : vérifié par tests simulés.** Les blocs PCM sont distribués à des tampons indépendants, de une à dix sorties. Ce résultat ne prouve pas la lecture matérielle.
- **B — Routage sans troisième sortie : NON RÉSOLU.** La capture par processus est expérimentale et isolée, sans preuve de l’exclusion effective ni de l’absence de son doublé. Le produit continue à exiger une source distincte physiquement silencieuse.
- **C — Sorties indépendantes : PARTIEL.** Sessions et transports simulés testés, y compris échecs et ajout/retrait. Le fonctionnement WASAPI simultané sur casques réels reste NOT TESTED.
- **D — Diagnostic : PARTIEL.** État et compteurs observés, erreurs, test acoustique confirmé par l’utilisateur et rapport anonymisé. Un rendu accepté ne prouve pas un son audible ; tous les problèmes matériels ne sont pas identifiables avec certitude. Certains détails de diagnostic restent en français lorsque l’anglais est sélectionné.
- **E — Interface : PARTIEL.** Nouvelle interface WPF native, cartes, modes clair/sombre et commandes accessibles ; une capture de validation peut utiliser des appareils explicitement simulés. Audit d’accessibilité complet et évaluation sur Surface : NOT TESTED.
- **F — Installation : voir les résultats du workflow et ses fichiers de validation.** Compilation et exécution du scénario automatique ne valident pas le son ni un matériel ARM64.
- **G — Deux casques Bluetooth physiques : NOT TESTED.** Trois casques ou plus, marques mixtes, synchronisation acoustique, autonomie, sessions longues, veille/réveil et performances réelles : NOT TESTED.

Le défaut initial du deuxième casque n’a pas de cause confirmée. L’amélioration de vérification du démarrage dans 0.1.1 et les nouveaux tests logiciels ne démontrent pas qu’il est corrigé. La capacité de dix sorties est une limite logicielle, pas une garantie sur les connexions Bluetooth.

Les changements maintiennent le routage existant, les préférences et la sécurité des tampons. L’interface permet le test sonore individuel et une confirmation explicite, sans enregistrement. La mesure de latence acoustique n’existe pas ; le décalage manuel évolue progressivement. Les données de diagnostic ne contiennent pas de PCM ni d’identifiants bruts. Aucune mesure réelle de CPU, batterie ou mémoire n’est revendiquée.

**Verdict : NOT READY**, car la lecture réelle à deux casques et le routage sans source supplémentaire ne sont pas vérifiés ou restent impossibles dans cette version. Les résultats précis de compilation et d’installation sont dans les journaux et artefacts du workflow pour le commit livré.
