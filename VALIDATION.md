# Validation

Testé dans Premiere Pro 25.6.4 sous Windows sur un projet neuf, sans média privé :

- **Gridvouille** : chargement natif, grille 2×2 et 4×4 et décalage d’une seconde à 60 images/s.
- **Searchouille 0.1.2** : application de « Noir et blanc » sur un clip sélectionné et retour aux couleurs en une seule annulation.
- **0.1.3** : installation confirmée ; panneau d’actions compact. La chaîne complète depuis le lanceur jusqu’au clip et l’application réelle des images clés restent à vérifier.
- **Alt + Espace (aperçu)** : binaire Windows x64 compilé et transféré ; ce raccourci n’est pas encore validé dans Premiere.

Les tests hors Adobe couvrent le classement des résultats, les valeurs scalaires, les images clés linéaires/en maintien et le rejet des courbes et valeurs non prises en charge. La parité du binaire Gridvouille avec TemporalGrid a également été vérifiée sur des scénarios simulés. Ces vérifications ne remplacent pas un test de réouverture d’anciens projets.
