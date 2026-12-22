> **Searchouille 0.2.5 R2 (bêta actuelle) :** [guide dédié](searchouille/native-beta/README.md). Ce document conserve les instructions pour les anciennes versions 0.1.3 et Gridvouille.

# Provouille · Premiere Pro sous Windows

**Provouille** rassemble Searchouille et Gridvouille. Pour avoir les deux, prends le pack Provouille plutôt que d’installer les deux ZIP séparément. La palette s’ouvre dans Premiere et l’effet natif apparaît dans le panneau Effets.

## Installer le pack Windows 0.1.3

1. Décompresse `Provouille-0.1.3-Windows.zip`. Ferme Premiere.
2. Si `TemporalGrid.aex` est déjà dans `C:\Program Files\Adobe\Common\Plug-ins\7.0\MediaCore\`, déplace-le dans un dossier de sauvegarde **hors de MediaCore**. Ne laisse pas les deux AEX dans MediaCore ; ils utilisent le même identifiant interne pour tenter de préserver les projets existants.
3. Copie `Gridvouille.aex` dans `C:\Program Files\Adobe\Common\Plug-ins\7.0\MediaCore\`. Windows peut demander un compte administrateur pour ce dossier.
4. Installe `Provouille.ccx` en l’ouvrant avec Creative Cloud Desktop. Le pack et Searchouille seul sont deux variantes du même panneau : si l’autre variante est déjà installée, désinstalle-la d’abord dans Creative Cloud.
5. Ouvre Premiere Pro **25.6 ou ultérieur**, puis **Fenêtre → Extensions UXP → Provouille** (le libellé exact du menu peut varier avec la langue ou la version). Pour Gridvouille seul, cherche l’effet **Gridvouille** dans le panneau Effets.
6. Lance `Searchouille.exe`. Dans le panneau, ouvre **⋯ → Lier Windows**, puis sélectionne `%LOCALAPPDATA%\Provouille\Bridge` dans le sélecteur. Laisse le panneau chargé. Avec Premiere au premier plan, **Ctrl + Alt + Espace** ouvre la recherche ; **↑ / ↓** choisit un résultat, **Entrée** l’applique, **Échap** ferme.
7. Fais un essai sur une copie de séquence : choisis un clip vidéo non verrouillé, cherche un effet connu et applique-le. Vérifie le panneau Options d’effet et Annuler. Puis teste Gridvouille sur un rush assez long : une grille de 4 par côté donne 16 cases. Un décalage se mesure en images, pas en secondes.

L’installation de la palette et celle de l’effet restent séparées : Premiere charge un panneau UXP et un effet natif AEX par deux mécanismes différents. Le ZIP n’installe rien en arrière-plan.

## Presets

Dans **⋯ → Capturer un effet**, sélectionne un clip vidéo qui porte l’effet, donne un nom, et clique l’effet à mémoriser. La palette accepte les valeurs simples et les images clés **linéaires** ou **en maintien**, en les recalant depuis le point d’entrée du clip. Active les presets de Premiere qui te servent directement dans Premiere si tu veux conserver leurs courbes Bézier, ou lorsque l’effet ne peut pas être capturé. Les imports/exports de la palette sont au format JSON Searchouille, **pas** des `.prfpset` Adobe.

## Modules séparés

- **Searchouille-0.1.3-Windows.zip** : installer `Searchouille.ccx` via Creative Cloud et ouvrir **Searchouille** dans le menu Fenêtre.
- **Gridvouille-Windows.zip** : ne faire que les étapes MediaCore (2 et 3), puis redémarrer Premiere.

Pour revenir à Temporal Grid, ferme Premiere, enlève `Gridvouille.aex` de MediaCore et remets ta sauvegarde. Garde un projet de test à part jusqu’à avoir vérifié que les projets existants rouvrent correctement.

Sources : [Adobe, installation UXP](https://developer.adobe.com/premiere/uxp/plugins/distribution/install/) · [Adobe, format CCX](https://developer.adobe.com/premiere/uxp/plugins/distribution/package/).
