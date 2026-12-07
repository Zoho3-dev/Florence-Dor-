# Revue qualité et simplicité du code — 03/12/2026

> Audit en lecture seule mené selon `PROMPT_QUALITE_CODE.md`. **Aucun fichier de code n'a été modifié.**
> Les corrections ne seront appliquées qu'après validation, lot par lot (§ 5).

## 1. Périmètre et méthode

- **Code relu en entier** : 60 fichiers C#, 12 236 lignes (moteur, console, interface).
- **État de départ** : `dotnet build -c Debug` → **0 erreur, 0 avertissement**.
- **Relecture** : quatre relectures indépendantes (moteur d'import ; configuration, Sage, export et services ; détail d'exécution et historique ; fenêtre principale et composants).
- **Contre-vérification** : chaque constat Critique et la plupart des Importants ont été **revérifiés dans le code** (colonne « Vérifié »).
  - ✔ = confirmé à la lecture du code.
  - ~ = probable, à confirmer (test ou écran).
- **Abréviations des chemins** :
  - `Core/` = `FlorenceDore.Connecteur.Core/` ;
  - `App/` = `FlorenceDore.Connecteur.App/` ;
  - `Console/` = `FlorenceDore.Connecteur/`.
- **Gravité** :
  - **Critique** : bug, perte de données, plantage.
  - **Important** : stabilité, ressource non libérée, duplication d'une règle métier.
  - **Mineur** : lisibilité, nommage, code mort.
- **Comportement** :
  - « aucun » = même résultat pour l'utilisateur et dans Sage ;
  - « à valider » = un message, une limite ou un résultat change, et il faut ton accord.

## 2. Synthèse

**Ce qui est déjà solide**

- SQL en lecture seule, dans des requêtes fixes : aucune valeur du fichier n'est concaténée, et les identifiants sont vérifiés.
- Une erreur sur une ligne rejette la ligne avec un motif clair, jamais le classeur entier. La seconde passe pour les dépendances fonctionne bien.
- `Read()` après échec est en place sur les objets principaux : client, article, contact, famille, lieu.
- Aucun accès à un contrôle depuis un autre thread. Le thread STA du COM est bien isolé, et le double clic pendant un traitement est bloqué.
- Mots de passe :
  - jamais affichés, journalisés ni passés à GecoMaes ;
  - réécrits seulement s'ils sont modifiés.
- Les décisions de réunion sont datées dans les commentaires. La compatibilité de `parametres.json` et de l'historique est bien tenue.

**Ce qui doit être corrigé en priorité**

1. Deux fichiers sources ne sont **pas versionnés** à cause du `.gitignore`. Ils manquent aussi dans le zip des sources du 03/12.
2. Plusieurs **chemins d'erreur** ne sont pas protégés :
   - fermeture de la fenêtre pendant un traitement ;
   - paramètres illisibles ;
   - export CSV vers un fichier ouvert ;
   - console sans filet.
3. Des **fuites de contrôles** dans l'historique, reconstruit à chaque frappe de la recherche.
4. Un **clic sous la dernière ligne** du détail agit sur une ligne de la page suivante.
5. Environ **700 lignes de code mort ou recopié** peuvent être supprimées sans changer le comportement.

## 3. Constats

### 3.1 Critique

| N° | Fichier:ligne | Constat | Correction proposée | Risque | Comportement | Vérifié |
|---|---|---|---|---|---|---|
| C1 | `.gitignore:12-13` | `Historique/` et `Logs/` sans `/` initial excluent aussi le dossier de code `Core/Historique/`. `EntreeHistorique.cs` et `HistoriqueStore.cs` n'ont **jamais été commités** : un clone du dépôt GitHub ne compile pas. Le **zip des sources du 03/12 ne les contient pas non plus** (il a été construit à partir de la liste Git). Le livrable compilé, lui, est correct. | Écrire `/Historique/` et `/Logs/`. Ajouter les deux fichiers au prochain commit. Refaire le zip des sources. | faible | aucun | ✔ |
| C2 | `App/UI/Forms/MainForm.Import.cs:109` · `App/Services/ExecuteurSage.cs:30` | Rien n'empêche de fermer la fenêtre pendant un import ou un export. Le thread de travail est en arrière-plan : il est tué en pleine écriture Sage. Conséquences possibles : document partiel, historique non écrit, fichier ni retourné ni archivé. | `OnFormClosing` : si un traitement est en cours, message « Un traitement est en cours dans Sage… » et fermeture annulée. | faible | à valider | ✔ |
| C3 | `App/UI/Forms/MainForm.Dashboard.cs:323` · `MainForm.Export.cs:697` · `MainForm.Theme.cs:117` · `App/UI/HistoryRowBuilder.cs:192-227` | `Controls.Clear()` ne libère pas les contrôles retirés. Une ligne d'historique compte environ 14 contrôles et 9 polices, et l'historique va jusqu'à 500 lignes. La liste est reconstruite à chaque frappe dans la recherche, à chaque fermeture du détail et à chaque changement de thème. Avec la tâche planifiée, l'historique se remplit vite : à terme, « Error creating window handle ». | Libérer les anciennes lignes avant de vider la liste. Rendre statiques les polices de `HistoryRowBuilder`. | faible (moyen pour le changement de thème) | aucun | ✔ (fuite) ~ (seuil) |
| C4 | `App/UI/RunDrawer.cs:920-923` et `950` | Le clic et le double-clic ne vérifient pas que la ligne visée existe sur la page. Le survol, lui, le vérifie. Dans une fenêtre haute, un clic dans le vide sous la dernière ligne vise la 1ʳᵉ ligne de la page suivante. Un **double-clic peut donc ouvrir dans Sage un document que l'utilisateur n'a pas choisi**. | Une seule fonction `RowAt(y)`, utilisée par le survol, le clic et le double-clic. | faible | aucun | ✔ |
| C5 | `App/UI/Forms/MainForm.Settings.cs:536` · `Core/Export/ExportFactures.cs:99` | La période d'export n'a pas de limite haute. Une faute de frappe (ex. 900000) fait lever une exception à `AddDays`. L'application **ne démarre plus** tant que le json n'est pas corrigé à la main. | Accepter seulement de 1 à 3650 jours (même message, complété). Repli sur 90 jours si la valeur lue est hors limites. | faible | à valider | ✔ |
| C6 | `App/UI/Forms/MainForm.cs:125-126` · `Core/Commun/Json.cs:24-28` | Un `parametres.json` illisible est remplacé **en silence** par les valeurs par défaut (base TEST, dossiers `C:\Echanges`). Le premier « Enregistrer » écrase le vrai fichier : chemins, `Production` et mots de passe chiffrés sont perdus. De plus, l'écriture JSON se fait en place (`File.Create` vide le fichier d'abord) : une coupure peut laisser un fichier tronqué. | Message au démarrage (chemin + erreur) et blocage de l'enregistrement par-dessus un fichier illisible. Écriture dans `.tmp`, puis `File.Move(…, overwrite: true)`. | faible | à valider | ✔ |

### 3.2 Important

| N° | Fichier:ligne | Constat | Correction proposée | Risque | Comportement | Vérifié |
|---|---|---|---|---|---|---|
| I1 | `Console/Program.cs:57-78` · `Core/Import/TraitementClasseur.cs:139-141` | `Executer` annonce « ne lève pas d'exception », mais l'enregistrement de l'historique et la dernière ligne du journal sont hors du `try`. La console n'a pas de filet global (seul le chargement des paramètres est protégé). Une erreur disque fait planter la console, et l'**export des factures du même passage est sauté**. | `try/catch` autour de l'enregistrement de l'historique, et `try/catch` global dans `Main` (code retour 1). | faible | aucun | ✔ |
| I2 | `App/UI/Forms/MainForm.Export.cs:314-317` · `MainForm.Import.cs:161-164` | Une erreur fatale d'export ou d'import n'est écrite que dans un journal **invisible** (I11). Le pied de page reste sur « Export des factures en cours… » ; l'import affiche « interrompu » sans la raison. | Dans les deux `catch` : mettre à jour le statut et afficher un `MessageBox` avec la raison. | faible | à valider | ✔ |
| I3 | `App/Program.cs:27-29` · `App/UI/ImportRowCsvExporter.cs:48` · `App/UI/RunDrawer.cs:1377` · `MainForm.Dashboard.cs:516` · `App/Services/OuvertureSage.cs:46` | Exceptions non gérées dans l'interface, qui affichent la boîte technique .NET : export CSV vers un fichier **ouvert dans Excel** ; `Process.Start` de GecoMaes (la méthode promet « null ou un message », sans le tenir) ; suppression d'un historique. Aucun gestionnaire global. | `try/catch` + `MessageBox` en français aux trois endroits. `Application.ThreadException` en dernier filet. `using` sur le `Process`. | faible | à valider | ✔ |
| I4 | `Core/Import/LieuLivraisonImport.cs:58` | Si Flowork désigne comme principal un lieu absent de Sage, le connecteur reprend **le lieu principal existant, quel qu'il soit**, puis le renomme et écrase son adresse. Ce lieu peut être un lieu déjà importé et utilisé par des BL. La règle ne visait que le lieu créé par Sage avec le client. | Ne reprendre le lieu principal que s'il a l'intitulé du client (à vérifier sur la base de test). Sinon, créer le lieu puis le désigner principal. | moyen | à valider | ~ |
| I5 | `Core/Import/ArticleImport.cs:101`, `120-134`, `139-144` | Le compte de vente, le code taxe et la catégorie sont contrôlés **après** l'écriture de l'article. Résultat : article enregistré, puis ligne rejetée. `ClientImport` fait l'inverse. De plus, le paramétrage comptable n'est pas relu (`Read()`) après un échec d'écriture. | Contrôler avant `Create()`. `try { Write } catch { Read(); throw; }` sur le paramétrage. | faible | à valider | ✔ |
| I6 | `Core/Import/LieuLivraisonImport.cs:87-96` | Si la désignation comme lieu principal échoue (`client.Write()`), seul le lieu est relu : le client garde en mémoire un état non enregistré. Le message est celui de Sage, brut. | `client.Read()` dans le `catch`, et message « Lieu enregistré, mais désignation comme principal refusée (…) ». | faible | à valider (message) | ✔ |
| I7 | `Core/Import/TraitementClasseur.Documents.cs:319-322` | En simulation, un document déjà présent dans Sage reçoit aussi les erreurs d'existence : il sort « rejeté » en simulation et « déjà importé » en réel. **La simulation ne prédit pas le réel.** | `continue;` après avoir marqué « déjà importé ». | faible | à valider | ✔ |
| I8 | `Core/Import/TraitementClasseur.Documents.cs:301-311` | La simulation relit les pièces et les lieux, déjà lus par `ChargerContexteSql` (6 requêtes au lieu de 4). Si seule la lecture des clients ou des articles échoue, l'erreur est avalée sans avertissement : les documents paraissent valides. | Réutiliser le contexte SQL déjà lu. Avertissement dans le `catch`. | faible | à valider | ✔ |
| I9 | `Core/Sage/SageConnexion.cs:34-38`, `104-105` | Si `gescom.Open()` échoue après avoir ouvert la comptabilité, celle-ci n'est pas refermée : le .mae peut rester verrouillé dans l'interface. `Dispose` ne ferme pas la comptabilité si la fermeture de la gestion commerciale lève une exception. | Fermer la comptabilité sur toute erreur d'ouverture. `try/finally` dans `Dispose`. | faible | aucun | ✔ |
| I10 | `Core/Config/Parametres.cs:197-202` | Un `parametres.json` copié depuis un autre poste (cas prévu dans la documentation, § 8) donne un message technique : « Clé non valide pour une utilisation dans l'état spécifié ». | Message clair : « Mot de passe chiffré sur un autre poste : ressaisissez-le dans Paramètres. » | faible | à valider (message) | ✔ |
| I11 | `App/UI/Forms/MainForm.cs:162-163` · `MainForm.Import.cs:149-157`, `238-265` · `MainForm.Theme.cs:111-121` | Journal interne jamais affiché (`Visible = false`, 1×1 px). On trouve 19 appels `AppendLog`, un `BeginInvoke` par ligne du moteur, une copie RTF avec deux `catch {}` vides, et un contenu qui grossit sans limite. Le moteur écrit déjà son fichier journal. | Supprimer (environ 50 lignes), **après** I2. | faible | aucun | ✔ |
| I12 | `Core/Excel/LigneExcel.cs:81-84` | `double.TryParse` accepte « NaN » et « Infinity » : une cellule texte « nan » passe le contrôle et part vers Sage (quantité, prix, remise). | `&& double.IsFinite(valeur)`. | faible | à valider (devient un rejet) | ✔ |
| I13 | `App/UI/RunDrawer.cs:61`, `203-205`, `651` | Une page fait toujours 15 lignes, sans défilement. Selon la hauteur de la fenêtre, les 1 à 5 dernières lignes de chaque page pourraient être coupées. | Nombre de lignes par page calculé selon la hauteur visible. | moyen | à valider | ~ (à vérifier à l'écran) |
| I14 | `App/UI/RunDrawer.cs:999`, `1051-1056` | Le menu « Colonnes » (`AutoClose = false`) peut rester ouvert après la fermeture du détail. Un clic dessus fait alors un `BeginInvoke` sur un formulaire libéré, ce qui lève une exception. Deux clics ouvrent deux menus. | Un seul menu en champ, fermé avec le détail. | faible | aucun | ~ |
| I15 | `App/UI/Forms/MainForm.Dashboard.cs:475-493` | « Vider l'historique » annonce le nombre d'**imports**, mais supprime aussi les **exports**. Pas de `try/catch` (fichier verrouillé), et le bouton reste actif pendant un import. | Compter imports + exports dans le message. `try/catch`. Ignorer le clic pendant un traitement. | faible | à valider (texte) | ✔ |
| I16 | `Core/Import/TraitementClasseur.cs:205` ↔ `TraitementClasseur.Documents.cs:166` · `ControleLigne.cs:52` ↔ `DocumentVenteImport.cs:131` · `LieuLivraisonImport.cs:107` ↔ `DocumentVenteImport.cs:339` · `FamilleArticleImport.cs:33-62` ↔ `FamilleClientImport.cs:44-72` · `ContactImport.cs:66` / `ClientImport.cs:198` / `DocumentVenteImport.cs:364` | **Règles métier écrites deux ou trois fois** : contrôle des en-têtes, lecture d'une date et d'un entier, recherche d'un lieu par intitulé, création d'une famille Détail, « rang dans une liste Sage » (l'une des copies donne un message COM incompréhensible). | Une seule méthode pour chaque règle. | faible (moyen pour le rang) | aucun | ✔ |
| I17 | `App/UI/Forms/MainForm.Dashboard.cs:595` · `MainForm.Export.cs:464` · `RunDrawer.cs:773`, `1179` · `MainForm.cs:288`, `369-373` · `FlatButton.cs:88-108` · `NavItem.cs:101-109` · `Card.cs:79` · `HistoryRowBuilder.cs:127` | Ressources graphiques non libérées : `ToolTip` recréés à chaque construction ; `StringFormat`, `Region` et `SolidBrush` créés à chaque dessin ; logo rechargé à chaque reconstruction, avec une image source jamais libérée (fichier `logo.png` verrouillé). | Objets partagés statiques, ou `using`. Un seul `ToolTip` par fenêtre. Logos chargés une fois. | faible | aucun | ✔ |
| I18 | `App/UI/Forms/MainForm.Settings.cs:323-324`, `380-381` | Le fichier .gcm est relu sur le disque **à chaque caractère tapé**. Sur un chemin réseau, cela peut bloquer l'interface plusieurs secondes par frappe. | Relire seulement quand le chemin se termine par `.gcm`, ou à la sortie du champ. | faible | aucun | ~ |
| I19 | `App/UI/RunDrawer.cs:613-615` | Les erreurs bloquantes (traitement sans aucune ligne) s'affichent dans une colonne de 200 px, la largeur par défaut d'un panneau pas encore placé. | Largeur calculée comme dans le panneau des colonnes (ligne 1383). | faible | à valider (affichage) | ✔ |
| I20 | `App/UI/HistoryRowBuilder.cs:250-252` · `MainForm.Export.cs:738` | Vue Exports : le bouton « DÉPOSER » a un glyphe vide. Il est invisible mais reste cliquable, et lance un redépôt (après confirmation). | Mettre un glyphe visible, ou ne pas créer le bouton si le masquage est voulu. | faible | à valider | ~ (à vérifier à l'écran) |

### 3.3 Mineur

| N° | Fichier:ligne | Constat | Correction proposée | Risque | Comportement |
|---|---|---|---|---|---|
| M1 | voir détail | **Code mort** (vérifié par recherche dans tout le dépôt) :<br>• `App/UI/ConfirmImportForm.cs` (288 lignes, jamais instancié) ;<br>• badge d'état des cartes jamais affiché (`ImportCardFactory.cs:119-121`, `208-285`, `ImportCardState.cs`) ;<br>• ombre du panneau invisible (`RunDrawer.cs:252-262`) ;<br>• rapprochement erreur/ligne jamais utilisé (`ImportErrorFormatter.cs:83-86`, `EnrichRows`, `ColumnValidationResult.FormatMessage`) ;<br>• propriétés `PrimaryHeader`, `ActionHeader`, `TrailingHeader`, `ActionImage` et paramètre `selected` (`HistoryRowBuilder.cs:64-77`) ;<br>• `_exportHistoryHost`, `_lastImportId`, `preselectedFilePath`, `DateField.ValueChanged`, `marginBottom`, `hintLabel` ;<br>• `DL_PieceBL` lu mais jamais écrit (`ExportFactures.cs:42`, `282`) ;<br>• branche « statistique non paramétrée », devenue impossible (`FamilleClientImport.cs:86-87`) ;<br>• 4 propriétés qui ne font que relayer `IntitulesSage` (`Parametres.cs:61-100`) ;<br>• paramètres par défaut jamais utilisés (`ArticleImport.cs:39-46`) ;<br>• `using` inutiles. | Supprimer (environ 600 lignes au total). | faible | aucun |
| M2 | `Core/Import/DocumentVenteImport.cs:400`, `415`, `436`, `465-467` · `ArticleImport.cs:125`, `134` · `FamilleClientImport.cs:75-76` | **Messages à corriger** :<br>• « BL » écrit dans des messages qui concernent aussi les factures ;<br>• taux de TVA écrit dans la culture courante à l'intérieur d'un format invariant (« 5,5 » ou « 5.5 ») ;<br>• « Remise de la ligne {0} » reçoit la référence de l'article au lieu du n° de ligne ;<br>• « Paramètres > Règles d'import » au lieu de « Règles d'import et d'export » ;<br>• refus de la statistique famille remonté avec le message brut de Sage. | Corriger les textes et les arguments. | faible | à valider (textes) |
| M3 | `Core/Import/DocumentVenteImport.cs:380-382` | Toute erreur de lecture de la taxe est confondue avec « aucune taxe ». | Remarque « TVA non contrôlée (lecture impossible) », sauf pour le vrai cas « aucune taxe ». | moyen | à valider |
| M4 | `Core/Import/ArticleImport.cs:136`, `157-163` | La catégorie comptable est cherchée deux fois, avec deux règles de comparaison (avec ou sans majuscules). | Une seule `TrouverCategorie()` qui renvoie l'objet. | faible | aucun |
| M5 | `MainForm.Dashboard.cs:158`, `208`, `304-309` · `MainForm.Export.cs:264`, `616` · `ImportRowColumns.cs:228-243` · `RunDrawer.cs:151-152`, `247`, `1382`, `1593` · `HistoryRowBuilder.cs:103`, `152` | **Couleurs écrites en dur** :<br>• `(248,249,251)` répété ;<br>• crème hérité d'un ancien thème ;<br>• badges qui recopient la palette ;<br>• date du dernier lancement en vert/rouge clair, même en thème sombre. | Ajouter les teintes manquantes à `AppPalette` (mêmes valeurs) et les utiliser. | faible | aucun (sauf la date en thème sombre) |
| M6 | `MainForm.Settings.cs:253-281` ↔ `345-373` · `MainForm.Dashboard.cs:183-242` ↔ `MainForm.Export.cs:589-673` · `FlatButton.cs:118` / `NavItem.cs:115` / `Card.cs:106` · `RunDrawer.cs` (bordures ×4, boutons glyphe ×4) · `MainForm.Export.cs:477-560` | **Code d'interface recopié** :<br>• boutons « Tester » de Paramètres ;<br>• cartes d'historique Imports et Exports ;<br>• chemins à coins arrondis (`GraphicsHelper` existe déjà) ;<br>• bordures et boutons du détail ;<br>• champs de Paramètres rangés dans `MainForm.Export.cs`. | Une méthode partagée par motif. Déplacer les champs dans `MainForm.Settings.cs`. | faible à moyen | aucun |
| M7 | voir constat | **Méthodes trop longues** :<br>• `BuildImportsView` (~195 lignes) ;<br>• `RunImportAsync` (~165, toute la fin d'import dans un `finally`) ;<br>• `HistoryRowBuilder.Create` (~144) ;<br>• `DocumentVenteImport.Creer` (~140) ;<br>• `ClientImport.Importer` (~113) ;<br>• `TraiterDocuments` (~105) ;<br>• `TraiterOnglet` (~100, bloc try/catch recopié entre les deux passes) ;<br>• `ExportFactures.Executer` (~86) ;<br>• `LoadSnapshot` (~80, 5 niveaux). | Extraire des sous-méthodes nommées, sans changer l'ordre des appels COM. | faible à moyen | aucun |
| M8 | `App/UI/RunDrawer.cs` (1 636 lignes) | Fichier trop gros pour être relu facilement. | Découpage en fichiers partiels, **sans modifier le code** :<br>• `RunDrawer.cs` (noyau) ;<br>• `.EnTete.cs` (en-tête, tuiles, colonnes, CSV) ;<br>• `.Tableau.cs` (tableau, pagination, souris) ;<br>• `.Erreurs.cs` (colonnes invalides, erreurs bloquantes).<br>À faire en dernier, dans un commit séparé. | faible | aucun |
| M9 | `App/Services/ImportHistoryStore.cs:50-55` · `MainForm.Import.cs:180-182` · `MainForm.Export.cs:682` · `RunDrawer.cs:1078-1091` | **Lectures et calculs répétés** :<br>• historique relu environ 6 fois en fin d'import, et à chaque frappe de la recherche ;<br>• colonnes du détail recalculées à chaque frappe. | Une seule lecture, puis filtrage en mémoire. Colonnes calculées une fois. | faible | aucun |
| M10 | voir constat | **Valeurs magiques** :<br>• « Onglet absent du fichier reçu. » ×5 ;<br>• 90 jours et 18:00 en littéraux ;<br>• « Import » / « Export » ×7 ;<br>• `Substring(10)` couplé au format du journal ;<br>• versions « 1.0.0 » et « v1.0 » ;<br>• index de colonnes 7 et 9 ;<br>• hauteurs 80/106/52 ;<br>• marge « + 16 » écrite deux fois. | Constantes nommées. | faible | aucun |
| M11 | voir constat | **Commentaires faux ou obsolètes** :<br>• « préfixe » (`DocumentVenteImport.cs:93`) ;<br>• ordre des onglets (`Onglets.cs:4`) ;<br>• double résumé (`DocumentVenteImport.cs:13-21`) ;<br>• « sérialisé » (`ImportRowsSnapshot.cs`) ;<br>• « GUID » (`ImportRecord.cs`) ;<br>• références à d'autres projets (« effortless-work », « vue Missions ») ;<br>• commentaires en anglais dans `RunDrawer.cs` ;<br>• en-têtes de `NavItem`, `AppPalette`, `UiFonts`, `GraphicsHelper` ;<br>• `IntervalleImportMinutes` (jamais lu). | Réécrire en français, alignés sur le code. | faible | aucun |
| M12 | `Core/Export/ExportFactures.cs:216-217` · `Core/Sage/SageSql.cs:106`, `141-146` | **SQL** :<br>• dates concaténées (sans risque aujourd'hui, mais contraire à la règle) ;<br>• `Requete` public ;<br>• `Lire` sans délai de 120 s ;<br>• connexion non libérée si `Open()` échoue. | Paramètres `@du` / `@au`. `internal`. `Lire` via `Parcourir`. `Dispose` sur échec. | faible | aucun |
| M13 | `App/Services/OuvertureSage.cs:25` | Dans l'expression régulière du n° de pièce, `$` accepte un saut de ligne final (le filtre ne tient aujourd'hui que grâce au `Trim()`). | `\z` au lieu de `$`. | faible | aucun |
| M14 | `App/UI/Forms/MainForm.Settings.cs:236-238`, `329-331` | Le mot de passe est déchiffré pour préremplir le champ, et reste en clair dans le contrôle toute la session (masqué à l'écran, jamais journalisé). | Champ vide avec « •••••••• (inchangé) » ; même logique de modification. | faible | à valider |
| M15 | `Console/Program.cs:42-46` | `--simulation --export-factures` : la simulation est ignorée et un vrai fichier est déposé pour Flowork. | Refuser la combinaison (code 2). | faible | à valider |
| M16 | `Core/Export/ExportFactures.cs:178` | Un export manuel, quelle que soit sa période, compte comme l'export du jour pour l'automatisation. | À décider quand la tâche planifiée sera créée. | faible | à valider |
| M17 | `App/UI/RunDrawer.cs:744-746`, `857` | Les libellés de pagination ne sont repositionnés qu'au redimensionnement : risque de chevauchement quand le texte change. | Une fonction `LayoutPager()` appelée aussi après la mise à jour. | faible | aucun |
| M18 | `App/UI/DateField.cs:271-288` · `RunDrawer.cs:89-96` | **Polices** :<br>• le calendrier recrée 5 polices à chaque mouvement de souris ;<br>• dans le détail, 5 polices statiques identiques. | Polices partagées. **Attention** : retirer alors les `using` qui les libéreraient. | moyen | aucun |

## 4. Les 10 corrections au meilleur rapport gain / risque

| Ordre | Constat | Pourquoi |
|---|---|---|
| 1 | **C1** `.gitignore` + zip des sources | Bloquant : le code sur GitHub et dans le zip ne compile pas. Une ligne à changer. |
| 2 | **C2** Garde à la fermeture | Évite un document Sage à moitié écrit. 10 lignes. |
| 3 | **C4** `RowAt(y)` dans le détail | Évite d'ouvrir dans Sage un document non choisi. 10 lignes. |
| 4 | **C3** Libérer les lignes d'historique | Évite le plantage de l'interface une fois la tâche planifiée en place. |
| 5 | **C6** Paramètres illisibles + écriture atomique | Évite de perdre les chemins et les mots de passe. |
| 6 | **C5** Limite de la période d'export | Évite qu'une faute de frappe empêche l'application de démarrer. |
| 7 | **I1** Console et historique protégés | La tâche planifiée ne doit jamais s'arrêter sans exporter ni journaliser. |
| 8 | **I2 + I3** Erreurs toujours montrées | Plus de « en cours… » figé ni de boîte d'exception .NET. |
| 9 | **I7** Simulation = réel pour les documents déjà importés | La simulation doit prédire exactement l'import réel. 1 ligne. |
| 10 | **M1 + I11** Code mort | Environ 650 lignes en moins, sans aucun effet sur le comportement. |

## 5. Lots proposés (à valider)

Après chaque lot :

- `dotnet build -c Debug` doit donner 0 erreur et 0 avertissement ;
- je relance l'interface et je contrôle les écrans touchés ;
- si le moteur est touché, je relis le diff ligne à ligne et je te dis quel test en simulation relancer.

| Lot | Contenu | Effet sur le comportement | Test à relancer |
|---|---|---|---|
| **1. Dépôt** | C1, puis nouveau zip des sources | aucun | compilation à partir du zip |
| **2. Stabilité de l'interface** | C2, C3, C4, C5, C6, I2, I3, I14, I15, I17, I19 | messages ajoutés, fermeture bloquée pendant un traitement | écrans Imports, Exports, Paramètres, détail |
| **3. Stabilité du moteur, sans changement métier** | I1, I6, I8, I9, I10, I12, M12, M13, `Read()` du paramétrage comptable (I5, 2ᵉ partie) | messages d'erreur plus clairs | simulation du lot 7 complet |
| **4. Décisions à valider** (à voir avec toi, certaines avec Patricia) | I4 lieu principal, I5 contrôles avant écriture, I7, I13, I20, M2, M3, M14, M15, M16 | **oui**, cas par cas | simulation + test réel sur la base de test pour I4 et I5 |
| **5. Simplification** | M1, I11, I16, M4, M6, M9 | aucun | simulation du lot 7 + écrans |
| **6. Lisibilité** | M5, M7, M10, M11, M17, M18, puis M8 (découpage de RunDrawer) en dernier | aucun | écrans + simulation |

## 6. Hors périmètre de cette revue

- Aucune fuite de mot de passe constatée.
- Aucun SQL en écriture.
- Aucun accès à l'interface depuis un autre thread.
- Ce qui n'a pas été vérifié faute de Sage sur ce poste : le comportement réel des Objets Métiers dans les cas I4, M3 et dans le cas « rang dans une liste » de I16 (index à partir de 0 ou de 1). Ces points sont à tester sur le serveur avant toute correction.
