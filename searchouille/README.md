> **Bêta actuelle :** [Searchouille 0.2.5 R2, presets Adobe natifs et Alt + Espace](native-beta/README.md). Le contenu ci-dessous concerne la version historique.

# Searchouille
Palette de recherche pour Premiere 25.6+ (Windows x64 pour la popup au raccourci). Pas de compte, pas de réseau, pas de service distant.

## Installer et lancer
1. Installer le panneau Searchouille par le fichier .ccx fourni ou, en développement, ajouter `uxp/manifest.json` dans **Adobe UXP Developer Tool**. Pour le chargement développeur seulement, activer le mode développeur de Premiere (Paramètres → Plugins), redémarrer puis utiliser **Load** dans UXP Developer Tool.
2. Ouvrir le panneau **Searchouille** dans le menu des plugins de Premiere. Dans une séquence de test, sélectionner un clip, chercher un effet dans le panneau, appuyer sur **Entrée**. **Ctrl+Z** annule l’opération une fois appliquée.
3. En option pour le raccourci : lancer `Searchouille.exe`, puis dans le panneau faire **••• → Lier le raccourci Windows** et choisir `%LOCALAPPDATA%\Provouille\Bridge`. Le dossier est créé au lancement ; le reconnaître via son fichier marqueur. Laisser le panneau et le compagnon ouverts.
4. Quand Premiere est au premier plan : **Ctrl+Alt+Espace** → taper → **↑/↓**, puis **Entrée**. **Échap** ferme la popup sans appliquer. Comme le raccourci est enregistré auprès de Windows, la combinaison est réservée à Searchouille pendant son exécution même quand une autre application a le focus. Pour quitter le compagnon, terminer **Searchouille.exe** dans le Gestionnaire des tâches. Quitter ne désinstalle rien.

La popup n’est pas signée. Pour un parcours sans exécutable ni alerte Windows, utiliser le panneau seul. Ne pas désactiver les protections Windows.

## Presets
Le panneau indexe les effets audio et vidéo annoncés par Premiere. Il ne voit pas la liste des presets Adobe ni ne lit de `.prfpset`. Pour migrer un preset pris en charge : appliquer le preset natif à un clip de test, sélectionner ce seul clip, puis **••• → Capturer un effet**. Entrer un nom et choisir l’effet vidéo voulu. Les presets Searchouille sont recherchables comme les effets et transférables en JSON depuis le menu **•••**.
- Capture un effet vidéo ajouté à la fois, paramètres scalaires et images clés linéaires/maintien. Pas de presets de transitions, d’empilements natifs, de masques, de paramètres complexes, de poignées Bézier ni d’interpolation spatiale personnalisée. Si une valeur ou une courbe n’est pas prise en charge, aucune capture partielle n’est créée.
- Les images clés sont ancrées au point d’entrée du clip. Pas de mode Proportionnel/Point de sortie. L’application refuse un clip ralenti, inversé ou trop court. Tester sur une copie de projet avant de l’utiliser sur une séquence importante.
- **Gridvouille** apparaît dans les résultats si son effet natif est installé, avec « Temporal Grid » comme synonyme.

## Construire et vérifier
Le compagnon Win32 est écrit en Rust sans crates externes. À la racine de Searchouille, avec un Rust Windows stable et les outils de liaison MSVC :
```powershell
New-Item -ItemType Directory -Force bin
rustc --edition=2021 -C opt-level=s -C strip=symbols native/main.rs -o bin/Searchouille.exe
```
Tests : `node --test tests/engine.test.js` et `rustc --edition=2021 --test native/catalog.rs -o catalog-test.exe`, puis `.\catalog-test.exe` sous Windows. Ces tests vérifient répertoire/recherche, format et actions sur un hôte simulé ; ils ne remplacent pas un essai du panneau, du raccourci et des images clés sur ta version de Premiere.

## Dossier d’échange
Le compagnon n’écoute aucun port. Le panneau écrit la liste des noms d’effets et presets dans le dossier choisi. Le compagnon écrit uniquement une requête locale éphémère avec génération, date et identifiant opaque. La liste ne contient ni clips, ni chemin du projet, ni paramètres. Le panneau refuse de réappliquer les requêtes expirées ou correspondant à un catalogue ancien. Partager ou synchroniser ce dossier avec d’autres logiciels n’est pas nécessaire.
