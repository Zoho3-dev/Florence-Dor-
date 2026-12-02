# Prompt — Recette des corrections du 01/12/2026 (connecteur Florence Doré, serveur RAPX01125)

> À donner à une session Claude Code lancée **sur le serveur Sage** (session bureau à distance RAPX01125).
> Version testée : **v15** (`FlorenceDore.Connecteur_20261202_v15.zip`, build du **02/12/2026**), corrections décidées à la réunion du 01/12/2026 avec Patricia.

---

## Ton rôle

Tu es testeur technique. Tu dois **vérifier, cas par cas, les corrections du 01/12/2026** sur la **base de TEST** `FLORENCE_DORE`, puis me rendre un rapport clair. Tu **ne modifies pas le code** et tu **ne corriges rien dans Sage** : tu prépares un lot de test, tu exécutes, tu observes, tu vérifies par SQL et par les fichiers, tu rapportes.

## Règles de sécurité (impératives)

1. **Base de test uniquement** : `FLORENCE_DORE` (fichiers `P:\FLORENCE_DORE.mae` / `P:\FLORENCE_DORE.gcm`, SQL `RAPX01125\SAGE100`). Si les paramètres pointent vers une autre base, **arrête-toi et demande-moi**.
2. **SQL en lecture seule** : uniquement des `SELECT`. Jamais d'`INSERT`, `UPDATE`, `DELETE`, `ALTER`, `DROP`, `TRUNCATE`, ni de procédure stockée. Toutes les écritures dans Sage passent par le connecteur.
3. **Ne modifie pas** `C:\ProgramData\Altais\FlorenceDore\parametres.json` sans mon accord, et **n'affiche jamais** `SageMotDePasseChiffre` / `SqlMotDePasseChiffre`. Si un réglage doit changer, dis-moi lequel et pourquoi : je le fais moi-même dans l'interface (Paramètres > Enregistrer).
4. **Ne supprime aucun fichier**. Ne modifie jamais le lot de référence : tu travailles sur une **copie**. Si un fichier du même nom existe déjà dans `DossierEntree`, demande-moi avant de l'écraser.
5. **Sage et les Paramètres société doivent être fermés** pendant un import : demande-moi de les fermer, n'arrête jamais un processus Sage toi-même.
6. Les actions **dans l'interface Sage ou dans l'interface du connecteur** (fermer Sage, vérifier un écran, cocher une case) sont faites **par moi** : demande-les, puis attends ma confirmation.
7. Les fichiers contiennent des **données client** : n'envoie rien vers l'extérieur (pas d'upload, pas de copie hors du serveur).
8. Avant de modifier un client par l'import (catégorie, infos libres…), **relève son état actuel en SQL** et mets-le dans le rapport, pour que je puisse le remettre si besoin.

## Contexte

- **Nouvelle version** : je l'ai copiée sur le serveur. Je t'indique son dossier ; sinon, cherche le `FlorenceDore.Connecteur.exe` dont `FlorenceDore.Connecteur.Core.dll` est daté du **02/12/2026 ou après**. Si tu ne trouves que l'ancienne version, **arrête-toi et dis-le-moi**. Lance toujours la console depuis le dossier de la nouvelle version.
- Console : `FlorenceDore.Connecteur.exe` (import réel, puis export des factures s'il est dû), `--simulation` (contrôles sans écriture), `--export-factures` (export immédiat). Codes de sortie : 0 terminé, 1 erreur bloquante, 2 paramètres incomplets.
- Paramètres : `C:\ProgramData\Altais\FlorenceDore\parametres.json`. Dossiers d'échange `DossierEntree`, `DossierSortie`, `DossierTraite`, `DossierLogs`, `DossierHistorique` ; nom de fichier attendu `NomFichier` (normalement `FLORENCE_DORE_IMPORT_SAGE.xlsx`).
- Réglages connus : `CorrespondanceCodesTaxe = V20=4`, `CompteVenteDefaut = 70400000`, `CategorieComptaVente = Vente France`, `InfoLibreIdFlowork = ID FLOWORK`.
- Nouvelles clés (absentes d'un ancien fichier → valeurs par défaut) : `InfoLibreClient2/3/4` (défaut « Information libre 2/3/4 »), `InfoLibreDocument4` (défaut « DO Info libre 04 »), `JoursExportFactures` (défaut 90).
- Lot de référence : `FLORENCE DORE - IMPORT SAGE - LOT VALIDATION 100 CLIENTS de flowork recu le 20092026 + DOC ENTETES ET LIGNES 27-11-2026.xlsx` (dossier du connecteur ou dossier de l'ancienne version).

## Ce qui a changé (ce que tu dois vérifier)

**Clients (onglet F_COMPTETCLIENTS)**
- `CT_InformationLibre02` à `04` (21 caractères) sont importées si renseignées, dans les infos libres client dont les intitulés sont `InfoLibreClient2/3/4`. Info libre refusée par Sage : client importé quand même, remarque sur la ligne.
- `CT_FEAssujetti` (0-1), `CT_FEAutreIdentifType` (0-6), `CT_FEEntiteType` (0-2), `CT_FEEmission` (0-4) sont importés tels quels. `CT_FEDateSynchro` n'est **pas** écrite (lecture seule dans les Objets Métiers).
- Nouvelles colonnes facultatives **en fin d'onglet**, dans cet ordre : `FA_CodeFamille` puis `N_CatTarif`. `N_CatTarif` (1 France, 2 CEE, 3 Export) est écrite dans la **catégorie comptable** du client (`F_COMPTET.N_CatCompta`) ; si la colonne est présente, elle est obligatoire et vaut 1, 2 ou 3.

**Documents de vente (F_DOCENTETE + F_DOC_LIGNES VENTES)**
- `DO_Type` 3 → bon de livraison, 6 → facture ; 7 refusé. `DO_Statut` 0, 1 ou 2 repris du fichier (vide = 2). Remarque du retour : « BL créé au statut « … » » ou « Facture créée au statut « … » » (2 = À facturer pour un BL, À comptabiliser pour une facture).
- `DO_InformationLibre01` à `04` importées (69 caractères), dans les infos libres de document « Donneur Ordre 1 », « Donneur Ordre 2 », « Email Donneur Ordre », « DO Info libre 04 » (ou les intitulés des paramètres).
- TVA **calculée par Sage** (catégorie comptable du client × paramétrage de l'article / de sa famille), 0 % accepté. Si `DL_Taxe1` est renseigné et diffère du taux de Sage : document rejeté avec « TVA à X % attendue (DL_Taxe1), mais Sage applique … ».
- Une ligne dont `DO_Type` diffère de son entête rejette le document.
- **Jamais de troncature** : valeur trop longue → rejet « <champ> : N caractères pour M maximum dans Sage (valeur non tronquée, à raccourcir dans Flowork) ». Pour `DO_Coord01…04` (25), c'est le **document entier** qui est rejeté.
- Document déjà présent dans Sage (même n° de pièce) → `DEJA IMPORTE`, jamais réimporté ni modifié.
- Remises : `DL_Remise01REM_Type` 0 = montant, 1 = pourcentage, 2 = unitaire (inchangé, à revérifier).

**Export des factures**
- `DO_Type` **6 et 7**, datées (`DO_Date`) des **90 derniers jours**, **toutes renvoyées à chaque export** (plus d'incrémental). Fichier aux **mêmes colonnes que l'import** (32 + 13), sans `DO_DateEcheance` ni `DL_PieceBL`.

**Interface** (vérifiée par moi, voir étape 9) : mention « Altaïs – Tout pour la gestion » dans l'en-tête ; plus de carte Automatisation dans les Paramètres ; nouveaux champs (infos libres client 2-4, info libre document 4, période d'export des factures).

## Déjà constaté avant ces corrections (ne pas le re-signaler comme une découverte)

- BL créés le 27/11 : FC06135326, FC06124526, FC06129226, FC06104126, FC06133626, FA007651, FA009652 (FC06133626 a ensuite été transformé en facture).
- 7 clients rejetés « numéro déjà utilisé par un tiers qui n'est pas un client » (tiers de type « Autre ») : 41039936, 41118220, 41136742, 41113080, 41230922, 41075959, 41045755.
- Dates de période (`DO_DebutPeriod` / `DO_FinPeriod`) non écrites (1753-01-01) : limite des Objets Métiers.
- Ces 3 documents étaient rejetés avant les corrections : FC06136126 (TVA 0 % export), FC06109026 (DO_Coord03 de 30 caractères), FC06122626 (e-mail de 34 caractères dans une info libre limitée alors à 25).

## Étapes

### 1. Environnement (lecture seule)
- Localise la nouvelle version, donne son chemin et la date de `FlorenceDore.Connecteur.Core.dll`, `FlorenceDore.Connecteur.exe`, `FlorenceDore.Connecteur.App.exe`.
- Lis `parametres.json` (sans les mots de passe) : base, dossiers, réglages connus, et présence ou absence des nouvelles clés. Signale tout écart.
- Teste la lecture SQL (authentification Windows, `ApplicationIntent=ReadOnly`) avec PowerShell `System.Data.SqlClient` ou `sqlcmd -E` :
  ```sql
  SELECT DB_NAME() AS base, COUNT(*) AS documents FROM F_DOCENTETE WHERE DO_Domaine = 0 AND DO_Type IN (3, 6, 7);
  ```

### 2. Paramétrage Sage (lecture seule, SQL)
```sql
-- Informations libres (noms exacts et longueurs) : clients et documents
SELECT CB_File, CB_Pos, CB_Name, CB_Type, CB_Len FROM cbSysLibre WHERE CB_File IN ('F_COMPTET','F_DOCENTETE') ORDER BY CB_File, CB_Pos;
-- Catégories comptables de vente : leur ordre doit être 1 France, 2 CEE, 3 Export
SELECT CA_ComptaVen01, CA_ComptaVen02, CA_ComptaVen03, CA_ComptaVen04 FROM P_CATCOMPTA;
-- Taxes
SELECT TA_Code, TA_Intitule, TA_Taux, TA_TTaux, TA_Type, TA_Sens FROM F_TAXE ORDER BY TA_Code;
-- Compte de vente par défaut
SELECT CG_Num, CG_Intitule FROM F_COMPTEG WHERE CG_Num LIKE '704%' OR CG_Num LIKE '707%' ORDER BY CG_Num;
-- Colonnes de facture électronique et catégorie comptable du client
SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'F_COMPTET' AND (COLUMN_NAME LIKE 'CT_FE%' OR COLUMN_NAME = 'N_CatCompta');
```
Rapporte :
- les intitulés réels des infos libres client 2 à 4 et de la 4e info libre de document, et s'ils correspondent aux paramètres (`InfoLibreClient2/3/4`, `InfoLibreDocument4`). **S'ils ne correspondent pas, arrête-toi et dis-moi les valeurs à saisir dans les Paramètres** : je les corrige, puis tu reprends ;
- la longueur (`CB_Len`) des 4 infos libres de document (69 attendu). Le connecteur accepte désormais 69 caractères mais **ne contrôle pas la longueur réelle** du champ dans Sage : **si une de ces longueurs est inférieure à 69, arrête-toi et demande-moi de l'agrandir dans Sage** (Paramètres société > Information libre) avant tout import, sinon D5 échouera ou la valeur pourrait être tronquée par Sage ;
- l'ordre des catégories comptables de vente ;
- si `CompteVenteDefaut` (70400000) existe dans le plan comptable.

### 3. Préparer le lot de test (copie, jamais le lot de référence)
- Crée un dossier `Tests_0112` dans le dossier de la nouvelle version et construis-y `LOT_TEST_CORRECTIONS_0112.xlsx` avec **seulement 3 onglets** : `F_COMPTETCLIENTS`, `F_DOCENTETE`, `F_DOC_LIGNES VENTES` (les onglets absents sont ignorés par le connecteur).
- **En-têtes strictement identiques** au lot de référence (mêmes noms, même ordre), sauf `F_COMPTETCLIENTS` : ajoute en fin d'onglet `FA_CodeFamille` puis `N_CatTarif` (si la référence a déjà `FA_CodeFamille`, ajoute seulement `N_CatTarif`).
- Chaque ligne de test est une **copie complète** d'une ligne de référence (une cellule vide efface la donnée dans Sage), modifiée seulement sur les colonnes indiquées. `FA_CodeFamille` : garde la valeur de la référence, sinon mets le code famille actuel du client (lu en SQL) ; si tu ne peux pas le déterminer, demande-moi.
- Nouveaux n° de pièce : 13 caractères maximum, majuscules. Nouvelles dates : `DO_Date` = date du jour.
- Outil : Excel par COM s'il est installé, sinon Python + openpyxl, sinon PowerShell 7 avec `ClosedXML.dll` du dossier du connecteur. Si rien ne fonctionne, arrête-toi et demande-moi.

**Clients (F_COMPTETCLIENTS)** — prends des clients du lot déjà présents dans Sage ; relève d'abord leur état (`N_CatCompta`, `CT_FE*`, infos libres 2 à 4).

| Cas | Ligne | Modification | Attendu |
| --- | --- | --- | --- |
| C1 | Client de FC06124526 | `N_CatTarif` = 1 ; `CT_InformationLibre02/03/04` = `TEST IL2 0112` / `TEST IL3 0112` / `TEST IL4 0112` ; `CT_FE*` = valeurs actuelles du client, sauf `CT_FEEmission` changé (ex. 0 → 1) | OK ; en SQL `N_CatCompta` = 1, infos libres 2-4 et `CT_FEEmission` écrits ; relève `CT_FEDateSynchro` (avant / après) |
| C2 | Client de FC06136126 (41256221, pays **ITALIE**, donc Union européenne) | `N_CatTarif` = 2 (CEE) | OK ; `N_CatCompta` = 2 |
| C3 | Un autre client | `N_CatTarif` = 9 | REJET « N_CatTarif : valeur 9 non autorisée (1, 2, 3) » ; client inchangé |
| C4 | Un autre client | `N_CatTarif` vide | REJET « N_CatTarif obligatoire » ; client inchangé |
| C5 | Un autre client | `CT_InformationLibre02` de 22 caractères | REJET « CT_InformationLibre02 : 22 caractères pour 21 maximum dans Sage (valeur non tronquée, à raccourcir dans Flowork) » ; client inchangé |

**Documents (F_DOCENTETE + F_DOC_LIGNES VENTES)** — une entête et ses lignes ont le même `DO_Piece` ; `CT_Num` des lignes = `DO_Tiers`.

| Cas | Base | Modification | Attendu |
| --- | --- | --- | --- |
| D1 | Copie de FC06124526 | `DO_Piece` = `TST0112BL01` ; `DO_Statut` = 1 ; `DO_InformationLibre04` = `TEST INFO LIBRE 04 - 0112` ; 3 lignes (duplique une ligne si besoin) avec remise type 0 valeur 5, type 1 valeur 10, type 2 valeur 1 | OK « BL créé au statut « Confirmé » » ; SQL : `DO_Type` 3, `DO_Statut` 1, info libre 4 écrite, remises (5 ; 0), (10 ; 1), (1 ; 2) |
| D2 | Copie de FC06135326 | `DO_Piece` = `TST0112FA01` ; `DO_Type` = 6 (entête **et** lignes) ; `DO_Statut` vide | OK « Facture créée au statut « À comptabiliser » » ; SQL : `DO_Type` 6, `DO_Statut` 2, `DO_Piece` = `TST0112FA01` (numéro du fichier conservé), totaux identiques à FC06135326 si les lignes sont identiques. Si Sage **refuse le n° de pièce** imposé (numérotation des factures verrouillée dans les Paramètres société) ou en attribue un autre : à rapporter avec le message exact et le paramétrage de numérotation, ce n'est pas forcément un bug |
| D3 | FC06136126 tel quel | Aucune (son client passe en catégorie CEE par C2) | Créé en BL **avec TVA 0 %** (`DL_Taxe1` = 0, TTC = HT) — **si** l'article (ou sa famille) n'a pas de taxe à 20 % pour la catégorie CEE (vérifie en étape 6). Remarque « sans TVA pour ce client » si aucune taxe n'est paramétrée ; aucune remarque si une taxe d'exonération à 0 % est paramétrée. Sinon : rejet TVA explicite (« TVA à 0 % attendue (DL_Taxe1), mais Sage applique … »), à rapporter avec le paramétrage, ce n'est pas forcément un bug |
| D4 | FC06109026 tel quel | Aucune | REJET du document entier « DO_Coord03 : 30 caractères pour 25 maximum dans Sage (valeur non tronquée…) » ; rien créé |
| D5 | FC06122626 tel quel | Aucune | Créé (limite des infos libres de document passée à 69) ; e-mail complet, **non tronqué**, en SQL. Si `CB_Len` < 34 dans Sage : rapporte le refus de Sage |
| D6 | FC06124526 tel quel | Aucune | `DEJA IMPORTE`, rien modifié |
| D7 | Copie de D1 | `DO_Piece` = `TST0112BL07` ; `DO_Type` = 7 (entête et lignes) | REJET « DO_Type : valeur 7 non autorisée (3, 6) » |
| D8 | Copie de D1 | `DO_Piece` = `TST0112BL08` ; entête `DO_Type` 3, **une** ligne `DO_Type` 6 | REJET du document entier « DO_Type 6 différent du type de l'entête (3) » |
| D9 | Copie de D1 | `DO_Piece` = `TST0112BL09` ; `DL_Taxe1` = 5,5 sur une ligne (client France, article à 20 %) | REJET « TVA à 5.5 % attendue (DL_Taxe1), mais Sage applique la taxe … à 20 % … » ; rien créé |
| D10 | Copie de D1 | `DO_Piece` = `TST0112BL10` ; `DO_Coord01` de 26 caractères | REJET « DO_Coord01 : 26 caractères pour 25 maximum dans Sage (valeur non tronquée…) » |

Montre-moi le récapitulatif du lot (cas, n° de pièce ou CT_Num, colonnes modifiées) **avant** de lancer quoi que ce soit.

### 4. Simulation
- Copie le lot dans `DossierEntree` sous le nom `NomFichier` (copie, pas déplacement).
- Lance `FlorenceDore.Connecteur.exe --simulation` depuis le dossier de la nouvelle version. Relève le code de sortie et le dernier journal de `DossierLogs`.
- Ouvre le fichier `…_SIMULATION_….xlsx` (dans `DossierHistorique\Retours`) et compare chaque cas à l'attendu.
- Normal en simulation : D9 (TVA) et D3 passent « document valide », car le taux n'est calculé par Sage qu'à la création. C3, C4, C5, D4, D7, D8, D10 doivent déjà être rejetés ; D6 « Déjà importé ».

### 5. Import réel
- Demande-moi de **fermer Sage et les Paramètres société**, attends ma confirmation.
- Le lot doit encore être dans `DossierEntree` (la simulation ne le déplace pas) ; sinon recopie-le.
- Lance `FlorenceDore.Connecteur.exe` (sans option). Relève le code de sortie et le journal. Note : si l'heure dépasse `ExportHeure` (18:00), la console lance aussi l'export des factures dans la foulée ; signale-le.
- Ouvre le fichier retour (`DossierHistorique\Retours\…_RETOUR_aaaaMMjj_HHmmss.xlsx`) et relève, pour chaque cas, STATUT et REMARQUE.

### 6. Vérifications SQL après import
Remplace `[…]` par les intitulés réels lus à l'étape 2 (entre crochets).
```sql
-- Clients C1 à C5
SELECT CT_Num, N_CatCompta, CT_FEAssujetti, CT_FEAutreIdentifType, CT_FEEntiteType, CT_FEEmission, CT_FEDateSynchro,
       [<info libre client 2>], [<info libre client 3>], [<info libre client 4>]
FROM F_COMPTET WHERE CT_Num IN ('<C1>', '<C2>', '<C3>', '<C4>', '<C5>');

-- Entêtes D1 à D10 (et FC06136126, FC06109026, FC06122626, FC06124526)
SELECT DO_Piece, DO_Type, DO_Statut, DO_Tiers, DO_Date, DO_Coord01, DO_Coord03, DO_TotalHT, DO_TotalTTC,
       [Donneur Ordre 1], [Donneur Ordre 2], [Email Donneur Ordre], [DO Info libre 04]
FROM F_DOCENTETE WHERE DO_Domaine = 0
  AND (DO_Piece LIKE 'TST0112%' OR DO_Piece IN ('FC06136126', 'FC06109026', 'FC06122626', 'FC06124526'))
ORDER BY DO_Piece;

-- Lignes (remises, TVA)
SELECT DO_Piece, DO_Type, AR_Ref, DL_Qte, DL_PrixUnitaire, DL_Remise01REM_Valeur, DL_Remise01REM_Type, DL_Taxe1, DL_MontantHT
FROM F_DOCLIGNE WHERE DO_Domaine = 0
  AND (DO_Piece LIKE 'TST0112%' OR DO_Piece IN ('FC06136126', 'FC06122626'))
ORDER BY DO_Piece, DL_Ligne;

-- Paramétrage TVA de l'article de FC06136126 par catégorie (ACP_Champ / FCP_Champ = n° de catégorie comptable)
SELECT AR_Ref, ACP_Champ, ACP_ComptaCPT_CompteG, ACP_ComptaCPT_Taxe1 FROM F_ARTCOMPTA WHERE ACP_Type = 0 AND AR_Ref IN ('<articles de FC06136126>') ORDER BY AR_Ref, ACP_Champ;
SELECT FA_CodeFamille, FCP_Champ, FCP_ComptaCPT_CompteG, FCP_ComptaCPT_Taxe1 FROM F_FAMCOMPTA WHERE FCP_Type = 0 AND FA_CodeFamille IN ('<familles de ces articles>') ORDER BY FA_CodeFamille, FCP_Champ;
```
Si un nom de colonne n'existe pas dans cette version de Sage, vérifie-le dans `INFORMATION_SCHEMA.COLUMNS` et adapte la requête (en le signalant).

Contrôles :
- aucun document `TST0112BL07`, `BL08`, `BL09`, `BL10`, ni FC06109026 ;
- aucun doublon :
  ```sql
  SELECT DO_Type, DO_Piece, COUNT(*) AS nb FROM F_DOCENTETE WHERE DO_Domaine = 0 AND DO_Type IN (3, 6) GROUP BY DO_Type, DO_Piece HAVING COUNT(*) > 1;
  ```
- aucune valeur tronquée : les valeurs en base sont exactement celles du lot (compare caractère par caractère).

### 7. Relance de l'import (anti-doublon)
- Sage fermé, recopie le même lot dans `DossierEntree` et relance l'import.
- Attendu : tous les documents créés à l'étape 5 (D1, D2, D3 s'il a été créé, D5) en `DEJA IMPORTE`, y compris la facture `TST0112FA01` ; aucun nouveau document ; clients C1 et C2 de nouveau OK (mise à jour), C3 à C5 de nouveau rejetés.

### 8. Export des factures
- Compte d'abord ce qui doit partir :
  ```sql
  SELECT DO_Type, COUNT(*) AS factures FROM F_DOCENTETE
  WHERE DO_Domaine = 0 AND DO_Type IN (6, 7) AND DO_Date >= DATEADD(day, -90, CAST(GETDATE() AS date))
  GROUP BY DO_Type;
  SELECT COUNT(*) AS lignes FROM F_DOCLIGNE l JOIN F_DOCENTETE e
    ON e.DO_Domaine = l.DO_Domaine AND e.DO_Type = l.DO_Type AND e.DO_Piece = l.DO_Piece
  WHERE l.DO_Domaine = 0 AND l.DO_Type IN (6, 7) AND e.DO_Date >= DATEADD(day, -90, CAST(GETDATE() AS date));
  ```
- Lance `FlorenceDore.Connecteur.exe --export-factures`. Relève le message (attendu : « N facture(s) du jj/mm/aaaa à aujourd'hui (90 derniers jours) envoyée(s) : X comptabilisée(s) (7), Y non comptabilisée(s) (6) ; Z ligne(s). ») et le code de sortie.
- Ouvre `FLORENCE_DORE_EXPORT_FACTURES_*.xlsx` dans `DossierSortie` et vérifie :
  - nombre d'entêtes et de lignes = comptages SQL ; `TST0112FA01` présente avec `DO_Type` = 6 ;
  - colonnes **exactement** celles des onglets `F_DOCENTETE` et `F_DOC_LIGNES VENTES` du lot de référence (même ordre), **sans** `DO_DateEcheance` ni `DL_PieceBL` ;
  - colonne `DO_Type` = 6 ou 7 ; `DO_EStatut` et totaux cohérents avec SQL pour 2 ou 3 factures prises au hasard ;
  - aucune facture datée de plus de 90 jours.
- Relance `--export-factures` : attendu un **nouveau fichier avec les mêmes factures** (plus de message « Aucune facture nouvelle ou modifiée »).
- Demande-moi de lancer, dans l'interface (vue Exports), l'export avec la case « Exporter toutes les factures, sans limite de 90 jours » ; compare alors le nombre de factures au total SQL sans filtre de date.

### 9. Interface (vérifiée par moi)
Demande-moi de lancer `FlorenceDore.Connecteur.App.exe` (nouvelle version) et de te confirmer, ou de te décrire :
- la mention « Altaïs – Tout pour la gestion » à droite du titre sur Tableau de bord, Exports et Paramètres (lisible, sans chevaucher la recherche) ;
- dans Paramètres : plus de carte Automatisation ; carte « Règles d'import et d'export » avec Info libre document 4, Info libre client 2 / 3 / 4, Période d'export des factures (90) ; enregistrement sans erreur ;
- dans Exports : carte « Factures et factures comptabilisées », période « 90 derniers jours (date de facture) », case « Exporter toutes les factures, sans limite de 90 jours » ;
- sur la carte Documents de vente du tableau de bord : « bons de livraison (type 3) et factures (type 6) ».

## Rapport attendu

Un rapport en français, court et factuel :
1. **Environnement** : chemin et date de la nouvelle version, paramètres (sans mots de passe), nouvelles clés présentes ou non, écarts.
2. **Paramétrage Sage** : intitulés des infos libres (client 2-4, document 1-4) et longueurs, ordre des catégories comptables, compte de vente, conforme / à corriger.
3. **État des clients avant le test** (C1 à C5), pour pouvoir les remettre.
4. **Tableau des cas** C1 à C5 et D1 à D10 : cas · attendu · obtenu en simulation · obtenu en import réel · preuve (remarque du retour, résultat SQL) · OK / KO.
5. **Relance (anti-doublon)** et **export** : comptages SQL vs fichier, colonnes, second export, export sans limite.
6. **Interface** : ce que je t'ai confirmé.
7. **Écarts et anomalies** (hors liste « déjà constaté »), avec la preuve : extrait de journal, résultat SQL, ligne du fichier retour.
8. **Ce que tu n'as pas pu vérifier** et pourquoi.
9. **Données de test laissées dans Sage** : documents `TST0112*` créés, clients modifiés (avant / après), pour que je décide de les garder ou de les supprimer à la main.

Ne conclus jamais « OK » sans l'avoir vérifié par une requête, un journal ou un fichier.
