# Dépannage

## Un casque manque

Un casque appairé dans Bluetooth n’est pas forcément connecté ; un appareil
connecté n’est pas forcément exposé comme sortie audio active. Connectez-le dans
Windows, vérifiez la sortie stéréo puis Actualiser. « Sortie disponible » signifie
qu’un endpoint existe, pas que le son peut déjà être entendu. Au démarrage,
DuoSound vérifie l’ouverture et la demande de rendu. Aucune marque n’est filtrée.

Si un ancien ID disparaît, DuoSound propose un appareil portant exactement le
même nom seulement s’il est unique. Vérifiez le choix. Deux noms identiques
nécessitent une sélection manuelle. Le mode mains libres peut dégrader fortement
le son ; fermez les applications utilisant les micros des casques.

## Aucun son ou son dans la pièce

Le lecteur doit jouer sur la sortie Source, différente des deux casques. Vérifiez
les paramètres de sortie Windows et les réglages propres au lecteur. DuoSound ne
modifie pas la sortie par défaut. Les haut-parleurs de la source continuent à jouer :
coupez-les matériellement. Ne cochez pas la confirmation sans cette condition.
Si aucune source appropriée n’existe, cette version ne convient pas à ce PC.

Une source mise à zéro ou muette dans Windows peut aussi rendre le loopback muet.
Les contenus protégés et les lecteurs exclusifs peuvent ne pas être capturés.
Ne contournez pas les protections du contenu. Vérifiez avec un fichier local
non protégé et une application en mode partagé.

## Décalage, crépitements ou interruptions

Rapprochez les casques du PC. Arrêtez le partage, ajustez le délai du casque qui
joue trop tôt puis relancez. Le réglage ajoute au maximum 400 ms. Windows ne
fournit pas le délai radio/acoustique réel. Le réglage ne remplace pas une mesure
au microphone. La latence vidéo peut demander un réglage dans le lecteur.

« État des tampons » expose les compteurs de manque et débordement, occupation et
correction de dérive, uniquement en mémoire. Ils ne contiennent pas de son.
Une hausse répétée des compteurs signale une configuration à rejeter pour usage
normal. Après déconnexion, veille ou changement de sortie, reconnectez et relancez
manuellement. Le partage s’arrête pour éviter une transition imprévisible.

## Installation et sécurité

Windows 11 64 bits requis. Runtime inclus, aucune installation de .NET nécessaire.
Sans signature valide, SmartScreen peut avertir. Ne désactivez pas la sécurité de
Windows ; vérifiez la provenance. Une politique d’entreprise peut bloquer
l’installation : consultez alors l’administrateur du PC.

L’application ne cherche aucune mise à jour. Installez ultérieurement une nouvelle
version complète issue de la même provenance. Les préférences locales peuvent
être effacées en désinstallant DuoSound. Aucun fichier audio n’est créé.

## Un seul casque émet du son (0.1.1)

Pendant le partage, ouvrir Détails de diagnostic puis Copier le diagnostic.
Réessayer avec les casques inversés. Aucun échantillon audio n’est copié.
Voir CORRECTION-SORTIE-2.md pour l’interprétation des compteurs.
