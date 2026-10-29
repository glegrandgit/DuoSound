# Dépannage 0.2.0

- **Un casque est absent :** reconnectez-le dans les paramètres Bluetooth Windows ; vérifiez qu’une sortie audio active existe. DuoSound ne gère pas l’appairage.
- **Un casque ne produit aucun son :** arrêtez le partage, lancez son test individuel et indiquez si vous entendez le signal. Vérifiez son volume et sa connexion. Copiez ensuite le diagnostic. La cause historique du silence du deuxième casque reste inconnue ; aucun correctif physique n’est affirmé.
- **Impossible de démarrer :** choisissez une source active distincte de toutes les sorties, vérifiez qu’elle reçoit l’audio et que son haut-parleur est physiquement silencieux, puis confirmez. Sans cette source supplémentaire, le routage de cette version ne peut pas démarrer.
- **Son décalé :** adaptez progressivement le délai de la sortie concernée. Les retards Bluetooth et acoustiques ne sont pas mesurés automatiquement.
- **Déconnexion ou changement de sortie par défaut :** vérifiez la sélection puis relancez. Une sortie défaillante peut être retirée sans arrêter les autres ; la perte de la source interrompt la capture.
- **Contenu protégé ou mode exclusif :** certains contenus ne sont pas accessibles par le loopback Windows.

Le rapport copié ne contient pas d’audio ni les identifiants bruts des casques. Les compteurs indiquent des opérations logicielles, pas une preuve de son entendu.
