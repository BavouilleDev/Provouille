# Searchouille 0.2.5 (bêta native, Windows)

Searchouille est une palette de recherche pour Premiere Pro. Les presets Adobe viennent du **profil local de chaque utilisateur**. Aucun preset de Bavouille n'est fourni et aucune donnée n'est envoyée sur Internet.

## Installation (une fois)
1. Décompresser le ZIP dans un dossier permanent. Configuration testée : Windows 11 64 bits, Premiere Pro 2025 25.6+, profil Adobe unique et local, OCR Windows français.
2. Fermer Premiere et l'ancien lanceur Searchouille (Gestionnaire des tâches, si nécessaire). Double-cliquer sur `Searchouille-0.2.5-Beta.ccx` pour l'installer via Creative Cloud, puis lancer `Searchouille.exe`.
3. Ouvrir Premiere, puis **Fenêtre > Modules externes UXP > Searchouille**. Dans le panneau, cliquer sur `… > Lier Windows` et choisir `%LOCALAPPDATA%\Provouille\Bridge`. Si le lien a été conservé par la mise à jour, cette étape est inutile. Laisser le panneau chargé.

## Utilisation
- Garder le panneau **Effets** visible et l'infobulle des clips activée. Sélectionner un seul clip vidéo, avec le pointeur sur son milieu, puis `Alt+Espace`. Chercher le nom du preset, faire `Entrée` et ne pas déplacer la souris durant la vérification. La palette se ferme après l'envoi du glisser natif. `Échap` ferme sans appliquer.
- Les lignes **Adobe** utilisent le preset original dans Premiere, et non une reconstruction des paramètres. Les masques et les images clés peuvent ainsi être conservés. Une ligne JSON de même nom est masquée lorsqu'un preset Adobe correspondant existe.
- Les étoiles ajoutent des favoris. Les nouveaux presets Adobe apparaissent automatiquement lorsque Premiere écrit son catalogue local (actualisation à l'ouverture et chaque seconde tant que la palette est affichée).
- Les effets ordinaires restent disponibles via le panneau UXP. Les presets propres à Searchouille utilisent l'ancien moteur JSON.

## Limites de cette bêta
La reconnaissance du nom utilise le filtre exact de Premiere, un contrôle du chemin du preset et, si nécessaire, une tolérance OCR limitée qui refuse les correspondances ambiguës dans le catalogue. Le dépôt natif est sécurisé par vérification du projet actif (empreinte locale du chemin), du clip sélectionné, de l'infobulle, de la piste, du résultat et de son icône. Si le résultat ne peut être reconnu, il est refusé plutôt que déposé à l'aveugle. Ceci peut demander de remettre le pointeur sur le clip et de réessayer après l'ouverture du panneau Effets. Attendre la fin des vérifications sans toucher à la souris ou changer de fenêtre. Aucun deuxième geste automatique n'est tenté. Vérifier le résultat dans Options d'effet. Ne pas utiliser sur un montage important avant d'avoir testé sa configuration.

Cette bêta est testée sur des clips vidéo simples à 60 i/s et sur un seul poste ; les sélections multiples, clips audio seuls, timebases non entières/drop-frame, profils multiples, noms de presets ambigus et autres configurations Premiere ne sont pas déclarés compatibles. L'application native est générique pour les presets vidéo reconnus, mais une validation exhaustive de chaque effet tiers n'a pas été réalisée. Il ne faut pas désactiver les protections Windows/Adobe pour installer ce logiciel non signé.

## Démarrage automatique (facultatif)
Créer un raccourci de `Searchouille.exe` dans `shell:startup` pour l'ouvrir à l'ouverture de session Windows. Supprimer l'ancien raccourci de Searchouille, s'il existe. Ne lancer qu'une seule version du lanceur.

## Désinstallation
Arrêter Searchouille, retirer son raccourci de démarrage et désinstaller le panneau dans Creative Cloud. Ne pas supprimer le profil Adobe : il contient tes propres presets. Le lien Bridge et les favoris peuvent être conservés.

[Guide officiel d'installation des plugins Adobe](https://developer.adobe.com/premiere/uxp/plugins/distribution/install/).



## Sources et vérification

Le ZIP de la bêta 0.2.5 R2 contient le lanceur et le CCX validés. SHA-256 du ZIP : 2A03368BA1C702BC70193557083834ACEC6CE4CED787D7E37E80F0BDF70E627C.

Pour compiler les sources du lanceur sous Windows avec .NET Framework 4.8, utiliser Build.ps1 dans ce dossier. Le script compile seulement ; il ne modifie pas Premiere ou son démarrage. Exécuter NativePlannerTests.exe et NativeApplyPlannerTests.exe, puis node --test selection.test.cjs (Node.js requis). 69 assertions/tests automatisés passent ; essais dans Premiere sur un poste : masque, keyframes, saturation et preset vidéo multi-effets. Pas de garantie pour tous les plugins tiers ni tous les postes.
