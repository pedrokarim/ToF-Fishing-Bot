# ToF Fishing Bot

Assistant de pêche en français pour *Tower of Fantasy* sur Windows x64. Tracez un rectangle autour des jauges. Le bot repère le bas des deux arcs, les limites de la piste et la cible orange.

[**Télécharger la dernière version Windows**](https://github.com/pedrokarim/ToF-Fishing-Bot/releases/latest) · [Voir la démo de 19 secondes](https://github.com/pedrokarim/ToF-Fishing-Bot/releases/latest/download/demo.mp4)

![Un rectangle autour des jauges suffit pour placer les repères du poisson, de la cible et de la ligne.](docs/media/selection.gif)

## Première pêche

<img src="docs/media/app.png" width="270" align="right" alt="Fenêtre de préparation avec la zone enregistrée et les touches Q, D et &amp; / 1">

1. Dans [Releases](https://github.com/pedrokarim/ToF-Fishing-Bot/releases/latest), téléchargez le fichier dont le nom finit par `win-x64.zip`. Extrayez tout le dossier, puis ouvrez `ToF_Fishing_Bot.exe`. Le ZIP contient .NET 10.
2. Pour vous entraîner sans le jeu, cliquez sur « Essai ». Cette image de test ne remplace pas vos réglages.
3. Ouvrez le jeu en mode fenêtré sur l’écran principal. Lancez une pêche à la main. Dès que les deux arcs et la cible orange apparaissent, cliquez sur « Sélectionner la zone ». Vous avez trois secondes pour revenir au jeu.
4. Sur l’image figée, encadrez les deux arcs et la piste. Vérifiez que les points « Poisson » et « Ligne » tombent au bas des arcs. Déplacez un point à la souris ou affinez sa position avec les flèches. Si la détection échoue, choisissez « Placer à la main ».
5. Enregistrez la zone. Vérifiez les touches affichées, puis cliquez sur « Démarrer la pêche ». Lancez la première pêche dans le jeu si les jauges ont disparu.

<br clear="right">

## Suivi et relance

![La fenêtre compacte montre les déplacements du curseur puis le résultat de la prise.](docs/media/fishing.gif)

La fenêtre se réduit pendant la session. Le trait blanc représente le curseur et la bande orange indique où le maintenir. L’épingle garde la fenêtre au premier plan. Laissez les jauges et le centre du jeu visibles.

Après le ferrage, le bot cherche le médaillon du poisson et le message « Appuyer n’importe où pour fermer ». Il clique une fois sur le résultat et attend sa disparition avant de relancer. Si le résultat reste affiché, fermez-le à la main. Vous pouvez désactiver la relance dans « Réglages ».

## Touches et réglages

À chaque démarrage, le bot lit le dernier fichier `Input.ini` non vide des profils locaux du jeu. Il utilise l’axe `MoveRight` pour identifier les deux directions. Si le profil ne précise aucune touche de ferrage, le bot propose celle de `WeaponSkill`. Comparez-la à la touche indiquée sous le bouton de pêche.

Pour corriger un raccourci, ouvrez « Réglages », décochez « Lire Input.ini à chaque session », cliquez sur la commande et appuyez sur la touche voulue. Enregistrez les changements.

Le fichier `settings.json` conserve vos repères et vos préférences. Si vous activez les notifications Discord, il contient aussi l’adresse du webhook. Gardez ce fichier privé.

## Dépannage

| Symptôme | Que vérifier |
| --- | --- |
| « Droits différents » ou commande refusée | Lancez de préférence le jeu et le bot avec des droits standard. Si le jeu exige les droits administrateur, le bot doit avoir le même niveau de privilèges. Le passage en fenêtré seul n’a pas résolu le refus de commande pendant nos essais. |
| Capture noire ou repères décalés | Utilisez le mode fenêtré sur l’écran principal. Refaites la sélection après un déplacement de la fenêtre ou un changement de résolution. Le plein écran exclusif reste à tester. |
| La pêche s’interrompt | Vérifiez les couleurs au bas des arcs. Si la cible ou le curseur disparaît, le bot relâche les touches de direction. |
| Le résultat reste affiché | Vérifiez l’option de relance et dégagez le centre du jeu ainsi que le message en bas de l’écran. |

« Journaux » ouvre `%LOCALAPPDATA%\ToF_Fishing_Bot\Logs`. Chaque session consigne les commandes envoyées et les changements d’état. Les positions du curseur et de la cible sont relevées une fois par seconde. Le journal ne contient aucune capture d’écran.

Vérifiez les règles du jeu avant d’utiliser un outil d’automatisation.

## Compilation

Sous Windows avec le SDK .NET 10, ouvrez PowerShell à la racine du dépôt.

```powershell
dotnet run --project Checks -c Release
dotnet run --project ToF_Fishing_Bot -c Release
```

Pour créer une archive autonome, lancez `./scripts/package.ps1` avec PowerShell 7. Le script exécute les tests et écrit le ZIP et son empreinte SHA-256 dans `artifacts`.

Pour publier une version, mettez à jour `Version` dans `ToF_Fishing_Bot.csproj` et les notes dans [RELEASE.md](RELEASE.md). Poussez le tag correspondant, par exemple `v3.0.0`. [GitHub Actions](.github/workflows/release.yml) vérifie la version et publie les fichiers si les tests réussissent.

## Origine du projet

Cette version reprend [ToF Fishing Bot de Michael David Pascual](https://github.com/mdnpascual/ToF-Fishing-Bot) sous [licence MIT](LICENSE.txt).
