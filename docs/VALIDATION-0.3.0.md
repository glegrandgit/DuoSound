# Protocole Surface et deux casques — 0.3.0

État initial : **NOT TESTED** tant que ces étapes ne sont pas réellement effectuées. Le mode direct est expérimental et requiert qu’un des casques soit la sortie audio Windows par défaut. Le mode alternatif requiert une troisième sortie distincte, physiquement silencieuse. Ne pas augmenter les volumes pour compenser un silence inexpliqué.

1. Connecter deux casques. Vérifier chacun seul dans les paramètres Windows, à faible niveau.
2. Ouvrir DuoSound, choisir les deux sorties et ouvrir « Vérifier les deux casques ». Lancer les signaux individuels et répondre honnêtement pour chaque casque. Si un test échoue, arrêter et copier le diagnostic.
3. Dans les paramètres son Windows, définir l’un des casques comme sortie par défaut. Garder le mode direct activé dans DuoSound et faire jouer un film sur cette sortie. Le casque direct est géré par Windows ; DuoSound envoie une copie sur l’autre casque. Les applications qui jouent directement ailleurs peuvent ne pas être partagées ou produire un doublon.
4. Démarrer le partage. Confirmer séparément l’écoute du casque 1, du casque 2 puis simultanément des deux. Noter écho, décalage, distorsion ou coupures dans l’assistant. Ne pas déduire l’écoute des seuls compteurs.
5. Répéter avec les deux casques inversés. Copier le diagnostic de chaque essai. Dans le rapport, comparer les compteurs de chaque slot, HRESULT, formats, trames ajoutées, consommées et soumises, occupations, sous-alimentations et gains. Les étiquettes sont anonymisées ; aucun échantillon audio n’est inclus.
6. Pour l’essai de 30 minutes puis celui de deux heures, laisser la même session et le même contenu audio actifs et utiliser les chronomètres correspondants. Observer réellement et signaler les coupures et défauts. Une durée atteinte est une mesure de temps, pas un résultat acoustique PASS. Une interruption ou nouvelle session invalide le chronomètre en cours.
7. Arrêter et vérifier que les copies s’arrêtent ; le casque de sortie par défaut continue à jouer le son original Windows. Tester ensuite la déconnexion/reconnexion, la veille et la restauration habituelle. Copier les résultats.

Documenter Windows, Surface, mode de source, modèles de casques, application utilisée et toute anomalie dans un message séparé si souhaité. Le rapport automatique évite les identifiants, noms et audio. Aucune donnée n’est envoyée automatiquement.
