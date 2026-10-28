# Architecture et décisions

## Routage retenu

Un endpoint de rendu S sert de source WASAPI loopback ; A et B sont deux autres
endpoints de rendu partagés. L’application rejette S=A, S=B et A=B dans le cœur
avant d’ouvrir les clients. Aucun appel à une interface non documentée permettant
de changer la sortie par défaut. La source est choisie explicitement et la sortie
multimédia par défaut est proposée à l’ouverture. Les volumes logiciels ne modifient
pas les volumes des endpoints. Rien n’est à restaurer dans le routage système.

Cette séparation interdit la recapture du rendu de DuoSound par S, sous réserve
d’absence d’un autre logiciel de mixage rebouclant les endpoints. Elle n’élimine
pas le son original émis par S. La confirmation utilisateur n’est pas une mesure
acoustique : l’isolation matérielle doit être vérifiée réellement.

## Alternatives examinées

- Rejouer le mix d’un casque sur ce même casque : rejeté, recapture/duplication.
- Un casque direct et une copie : ne donne ni deux gains logiciels indépendants
  ni un contrôle indépendant de leurs délais.
- Routage d’une application : possible dans Windows mais ne capture que la source
  choisie, ne crée pas un endpoint indépendant et ajoute une manipulation.
- Loopback par processus avec exclusion de DuoSound : API Windows disponible
  via activation asynchrone et arbre de processus. Candidat à une future version
  supprimant la troisième sortie, mais **non implémenté ni validé ici**.
- Driver virtuel : utile pour une source silencieuse mais ajoute signature,
  installation et maintenance d’un pilote, exclu de cette livraison.
- Partage natif Windows/LE Audio : disponibilité liée au matériel, aux pilotes et
  à Windows. Ne constitue pas une garantie pour deux casques Bluetooth Classic.

## Chaîne audio

NAudio.Wasapi 2.2.1 figé pour l’API connue. Capture partagée normalisée en
stéréo float 48 kHz par WASAPI ; format source d’origine géré par la conversion
partagée Windows/NAudio. Chaque sortie utilise son propre IAudioClient/IAudioRenderClient en mode
partagé événementiel, conversion au format accepté par Windows (par exemple
44,1 kHz). La compatibilité des formats doit être confirmée matériellement.
Les canaux multicanaux ne sont pas traités par un downmix cinéma personnalisé.

Les paquets reçoivent un horodatage Stopwatch à leur livraison et un compteur
de trames par tampon. Ce sont des métadonnées de réception, **pas** la position
QPC native précise de chaque échantillon ni la position acoustique du casque.
Chaque tampon stéréo a une capacité fixe de 96 000 trames, soit 2 s/768 ko.
Cible 180 ms + 0 à 400 ms de réglage ; deux délais différents peuvent être
appliqués. Les buffers Core Audio et le transport ajoutent d’autres délais.

Le lecteur interpole linéairement entre deux trames en conservant la phase
fractionnaire. Une boucle proportionnelle observe l’occupation corrigée de la
moitié du bloc demandé, ajuste le rapport jusqu’à ±3 000 ppm et limite sa pente.
Le rééchantillonnage nominal est confié à WASAPI ; cette interpolation ne réalise
qu’une petite correction continue de dérive, avec effet spectral à mesurer.
Une occupation bornée n’est pas une preuve de synchronisation acoustique.

Gain initial 35 %, restauration plafonnée à 50 %, gain progressif, suppression
NaN/Inf et saturation de sécurité ±1. Ce plafond numérique n’est pas un limiteur
de niveau sonore : le volume système et la sensibilité du casque restent inconnus.

Le manque de données produit du silence, incrémente un compteur puis réamorce
le tampon. Débordement exceptionnel : abandon des trames les plus anciennes,
compteur et réapparition progressive. Aucun agrandissement de mémoire. Une
coupure de capture peut donc produire une interruption audible ; aucun mécanisme
ne promet de rendre les pertes de transport inaudibles.

## Cycle de vie

Deux sorties doivent être actives, ouvertes, initialisées et avoir demandé un bloc
avant l’état de partage. Cela prouve une demande de rendu Windows, pas l’émission
radio. Une sortie active n’est jamais annoncée comme vérifiée avant ces contrôles.
Le catalogue n’énumère que des endpoints Core Audio : il **ne prétend pas** lister
les périphériques Bluetooth seulement appairés ni connaître l’état de leur radio.

Notifications IMMNotificationClient avec regroupement événementiel de 350 ms,
arrêt sur changement pertinent (dont format/propriétés), pas de polling permanent.
Mise en veille/réveil : arrêt et reprise manuelle. Un sémaphore sérialise démarrage,
arrêt, erreur et sortie. Les callbacks audio ne détruisent pas leur propre thread.
Les tampons sont remis à zéro à l’arrêt. Les erreurs de périphériques réels,
changements de format et ordres des callbacks restent à tester sur Windows.

Préférences JSON dans LocalAppData/DuoSound, remplacement atomique. Restauration
par ID ; nom exact unique proposé si nouvel ID. Aucun lancement automatique du son.
Zone de notification ; fermer masque, Quitter libère les ressources. Le démarrage
Windows optionnel écrit uniquement HKCU/Run et reste désactivé par défaut.

## Sources techniques

- [Microsoft : WASAPI loopback](https://learn.microsoft.com/windows/win32/coreaudio/loopback-recording)
- [Microsoft : loopback par processus](https://learn.microsoft.com/samples/microsoft/windows-classic-samples/applicationloopbackaudio-sample/)
- [NAudio 2.2.1 WasapiOut](https://github.com/naudio/NAudio/blob/v2.2.1/NAudio.Wasapi/WasapiOut.cs)
- [Inno Setup : architectures](https://jrsoftware.org/ishelp/topic_setup_architecturesallowed.htm)

Depuis 0.1.1, voir CORRECTION-SORTIE-2.md : adaptateur WASAPI instrumenté et
preuve de démarrage native. Les règles de routage et le DSP sont conservés.
