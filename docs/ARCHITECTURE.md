# Architecture 0.3.0

Le mode direct expérimental capte la sortie Windows par défaut lorsqu’elle est l’un des deux casques sélectionnés. Windows y joue le son original ; DuoSound crée un seul client de rendu pour copier ce son vers l’autre casque, sans rejouer sur le casque direct. Le volume du casque direct est géré par Windows ou par le casque. Aucun réglage système n’est modifié. Une application envoyant directement son audio au second casque peut provoquer un doublon ou ne pas être capturée. Toute écoute réelle et absence de doublon restent à vérifier. Le mode alternatif à deux clients et troisième source reste décrit ci-dessous. Voir le [rapport 0.3.0](RAPPORT-0.3.0.md).

# Architecture 0.2.0

WPF / .NET 10, capture WASAPI loopback de la sortie source et graphe borné de 1 à 10 sorties. Chaque destination possède un tampon, un adaptateur de fréquence et correction de dérive, son gain, un worker et un client de rendu propres. La capture distribue chaque bloc aux tampons indépendants : aucune file commune destructrice. Une erreur d’une destination peut laisser fonctionner les autres. Les tampons sont bornés ; la dérive est estimée à partir de leur occupation, pas du son acoustique.

## Routage effectif

La source doit être un endpoint actif distinct de toutes les sorties, et ses haut-parleurs doivent être physiquement silencieux. Windows continue d’y jouer le son original ; DuoSound ne le coupe pas et ne change pas la sortie par défaut. Ainsi les sorties DuoSound ne sont pas recapturées par le loopback de la source. La confirmation utilisateur est demandée à chaque démarrage. Les applications dirigées explicitement vers une autre sortie ne sont pas capturées ; les contenus protégés et exclusifs peuvent être indisponibles. Un changement de source ou de sortie par défaut provoque un arrêt prudent. Le processus ne modifie pas de réglage global à restaurer.

## Capture par processus : expérimentation, non intégrée

Le canari séparé dans `tests/DuoSound.ProcessLoopback.Canary` demande l’exclusion de l’arbre de processus DuoSound via NAudio 3 et l’API Windows correspondante. Il teste l’activation et le démarrage lorsque le runner le permet, sans enregistrer ni conserver de PCM. Il ne teste ni l’exclusion effective du rendu ni l’absence de son doublé. En particulier, si Windows joue directement dans un casque sélectionné, capturer les autres processus et rejouer le signal dans ce même casque peut le doubler. Les routes propres à certaines applications compliquent aussi l’appartenance du flux. Ces points bloquent l’intégration de cette stratégie comme solution universelle sans troisième sortie. Aucun pilote virtuel caché ni mutation silencieuse des paramètres système n’est utilisé.

## Constat sur le slot 2

Le rapport historique [CORRECTION-SORTIE-2](CORRECTION-SORTIE-2.md) décrit la vérification de démarrage modifiée en 0.1.1. La cause réelle de l’absence de son matériel sur la deuxième sortie n’a pas été établie. Les tests de fan-out, de clients simulés et de l’état ne démontrent pas la lecture physique.

Les diagnostics indiquent les éléments observables : état de démarrage, erreurs HRESULT disponibles, formats, débit, files, sous-alimentations et gain. Ils ne déduisent pas que l’utilisateur entend. Le test sonore individuel recueille seulement sa réponse ; aucun micro n’est utilisé. Les préférences existantes sont migrées à partir des deux anciens emplacements.
