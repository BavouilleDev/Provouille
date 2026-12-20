# Gridvouille · Provouille
Effet vidéo natif de grille temporelle pour Windows x64, dérivé de TemporalGrid.

## Installation
1. Ferme Premiere.
2. Si `TemporalGrid.aex` est déjà installé, mets-le de côté **hors** des dossiers de plugins Adobe. Ne laisse pas les deux en place : ils ont volontairement le même identifiant interne pour que les anciens projets puissent retrouver l’effet.
3. Copie `Gridvouille.aex` dans `C:\Program Files\Adobe\Common\Plug-ins\7.0\MediaCore\`. Windows peut demander des droits administrateur.
4. Redémarre Premiere. Dans **Effets**, cherche **Gridvouille** (catégorie **Provouille**), puis fais glisser l’effet sur le clip. Pour revenir en arrière, ferme Premiere et remplace Gridvouille par ton fichier TemporalGrid original, sans laisser les deux en place.

## Réglage rapide
- **Grid Size : 4** pour 16 cases (1 = 1, 2 = 4, 8 = 64, 16 = 256). Utilise des images clés de type **Maintien** pour passer d’un nombre de cases à l’autre sans afficher les valeurs intermédiaires.
- **Time Offset (frames) : 60** pour un décalage d’environ 1 s par case sur une séquence à 60 i/s si le pas temporel hôte est d’une image. Mets 0 si tu veux le même instant partout ; une valeur négative remonte dans le temps. Utilise un clip avec suffisamment d’images accessibles autour du point de départ.
- **Randomize** change l’ordre des cases ; **Seed** permet de choisir puis retrouver cet ordre. **Spacing (px)** et **Border Color** ne servent que si tu veux des séparations visibles.
- Les grandes grilles peuvent être coûteuses : à 256 cases, le test synthétique demande jusqu’à 255 images décalées en plus de l’image courante. Commence par 16 cases pour l’aperçu.

## Vérifié / restant
L’effet x64 conserve exactement le moteur et les paramètres de l’ancien TemporalGrid ; seuls le nom visible et la catégorie ont changé. Les sorties de rendu du binaire nouveau et de l’ancien sont identiques au pixel près pour neuf cas simulés, dont des grilles à 1, 4, 16 et 256 cases, décalages positifs/négatifs, graines différentes et bordures. Ce n’est pas un test de chargement dans Premiere : compatibilité réelle, réouverture d’anciens projets, formats de pixels et lecture temps réel restent à contrôler sur Windows. Aucun changement de code d’effet ni promesse de support GPU/32 bits par canal.

SHA-256 : `95835e7ba2df87587374d15a93c821e084f4fb28c5dd0c74d007b8d33e4c0004`.
