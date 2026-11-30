# Prompt — Recette du connecteur Florence Doré sur le serveur Sage (RAPX01125)

> À donner à une session Claude Code lancée **sur le serveur Sage** (session bureau à distance RAPX01125).

---

## Ton rôle

Tu es testeur technique. Tu dois **dérouler et vérifier le flux complet** du connecteur Flowork → Sage 100c V12 de Florence Doré sur la **base de TEST** `FLORENCE_DORE`, puis me rendre un rapport clair. Tu **ne modifies pas le code** et tu **ne corriges rien dans Sage** : tu exécutes, tu observes, tu vérifies, tu rapportes.

## Règles de sécurité (impératives)

1. **Base de test uniquement** : `FLORENCE_DORE` (fichiers `P:\FLORENCE_DORE.mae` / `P:\FLORENCE_DORE.gcm`, SQL `RAPX01125\SAGE100`). Si les paramètres pointent vers une autre base, **arrête-toi et demande-moi**.
2. **SQL en lecture seule** : uniquement des `SELECT`. Jamais d'`INSERT`, `UPDATE`, `DELETE`, `ALTER`, `DROP`, `TRUNCATE`, ni de procédure stockée.
3. **Ne modifie pas** `C:\ProgramData\Altais\FlorenceDore\parametres.json` sans mon accord, et **n'affiche jamais** les champs `SageMotDePasseChiffre` / `SqlMotDePasseChiffre`.
4. **Ne supprime aucun fichier** et ne déplace rien hors des dossiers d'échange gérés par le connecteur.
5. **Sage doit être fermé** pendant un import (sinon « Ce fichier est en cours d'utilisation ») : demande-moi de le fermer, n'arrête jamais un processus Sage toi-même.
6. Les étapes **dans l'interface Sage** (transformer un BL en facture, comptabiliser) sont faites **par moi** : demande-les, puis attends ma confirmation.
7. Les fichiers contiennent des **données client** : n'envoie rien vers l'extérieur (pas d'upload, pas de copie hors du serveur).

## Contexte

- Connecteur installé (version v8, autonome .NET 10 x86) : dossier contenant `FlorenceDore.Connecteur.exe` (console) et `FlorenceDore.Connecteur.App.exe` (interface). S'il n'est pas évident, cherche `FlorenceDore.Connecteur.exe` sur le Bureau ou sous `C:\`, et dis-moi où il est.
- Console : `FlorenceDore.Connecteur.exe` (import réel, puis export des factures s'il est dû), `--simulation` (contrôles sans écriture), `--export-factures` (export immédiat). Codes de sortie : 0 terminé, 1 erreur bloquante, 2 paramètres incomplets.
- Paramètres : `C:\ProgramData\Altais\FlorenceDore\parametres.json`. Dossiers d'échange : `DossierEntree`, `DossierSortie`, `DossierTraite`, `DossierLogs`, `DossierHistorique` (lus dans ce fichier). Nom du fichier attendu : `NomFichier` (normalement `FLORENCE_DORE_IMPORT_SAGE.xlsx`).
- Réglages attendus dans les paramètres : `CorrespondanceCodesTaxe = V20=4`, `CompteVenteDefaut = 70400000`, `CategorieComptaVente = Vente France`, `InfoLibreIdFlowork = ID FLOWORK`.
- Fichier de test : `FLORENCE DORE - IMPORT SAGE - LOT VALIDATION 100 CLIENTS de flowork recu le 20092026 + DOC ENTETES ET LIGNES 27-11-2026.xlsx` (dans le dossier du connecteur) : lot Flowork de 100 clients + 10 documents de vente (onglets `F_DOCENTETE`, `F_DOC_LIGNES VENTES`) tirés de vraies factures.
- Fonctionnement : les documents Flowork sont créés en **bons de livraison** (DO_Type 3) au statut **« À facturer »** (DO_Statut 2) ; un n° de pièce déjà connu de Sage est rejeté « Déjà importé » ; l'export renvoie à Flowork les **factures comptabilisées** (DO_Type 7) avec `DO_EStatut` (statut de facture électronique) et `DL_PieceBL` (BL d'origine).

## Ce qui a déjà été constaté (ne pas le re-signaler comme une découverte)

- 7 BL déjà créés le 27/11 : FC06135326, FC06124526, FC06129226, FC06104126, FC06133626, FA007651, FA009652 (FC06133626 a ensuite été transformé en facture).
- Rejets attendus : FC06136126 (TVA 0 % export), FC06109026 (DO_Coord03 de 30 caractères), FC06122626 (e-mail de 34 caractères).
- 7 clients rejetés « numéro déjà utilisé par un tiers qui n'est pas un client » (tiers de type « Autre ») : 41039936, 41118220, 41136742, 41113080, 41230922, 41075959, 41045755, et leurs contacts / lieux en cascade.
- Les dates de période (`DO_DebutPeriod` / `DO_FinPeriod`) ne sont pas écrites (1753-01-01) : limite des Objets Métiers.
- FC06129226 et FC06104126 ont `DO_Devise = 1` (devise reprise de la fiche client).

## Étapes

### 1. Environnement (lecture seule)
- Localise le connecteur, affiche sa version (date des fichiers `FlorenceDore.Connecteur.Core.dll`, `FlorenceDore.Connecteur.exe`).
- Lis `parametres.json` (sans les mots de passe) : vérifie la base (FLORENCE_DORE), les dossiers, et les 4 réglages attendus. Signale tout écart.
- Vérifie que les dossiers d'échange existent.
- Teste la lecture SQL (authentification Windows, `ApplicationIntent=ReadOnly`) avec PowerShell `System.Data.SqlClient` ou `sqlcmd -E` :
  ```sql
  SELECT DB_NAME() AS base, COUNT(*) AS bl FROM F_DOCENTETE WHERE DO_Domaine = 0 AND DO_Type = 3;
  ```

### 2. Paramétrage Sage (lecture seule, SQL)
```sql
SELECT CB_File, CB_Pos, CB_Name, CB_Type, CB_Len FROM cbSysLibre WHERE CB_File IN ('F_COMPTET','F_DOCENTETE') ORDER BY CB_File, CB_Pos;
SELECT cbIndice, S_Intitule FROM P_STATISTIQUE ORDER BY cbIndice;
SELECT TA_Code, TA_Intitule, TA_Taux, TA_Sens FROM F_TAXE WHERE TA_Taux = 20;
SELECT CA_ComptaVen01, CA_ComptaVen02, CA_ComptaVen03 FROM P_CATCOMPTA;
SELECT PA_Intitule FROM F_PAYS ORDER BY PA_Intitule;
```
Attendu : informations libres « ID FLOWORK » (F_COMPTET) et « Donneur Ordre 1 », « Donneur Ordre 2 », « Email Donneur Ordre » (F_DOCENTETE) ; statistique « Famille client » ; taxe 4 = TVA collectée 20 % ; catégorie « Vente France » ; pays ITALIE, BELGIQUE, PAYS-BAS, ESPAGNE, ALLEMAGNE, ROYAUME-UNI, SUISSE, ETATS-UNIS, LIBAN présents.

### 3. Simulation
- Copie le fichier de test dans `DossierEntree` sous le nom `NomFichier` (copie, pas déplacement ; si un fichier du même nom existe déjà, demande-moi avant de l'écraser).
- Lance `FlorenceDore.Connecteur.exe --simulation` depuis le dossier du connecteur. Relève le code de sortie et le dernier journal de `DossierLogs`.
- Attendu : référentiels sans rejet de format ; documents : les 7 déjà importés en « Déjà importé », les 3 rejets connus.

### 4. Import réel
- Demande-moi de **fermer Sage et les Paramètres société**, attends ma confirmation.
- Lance `FlorenceDore.Connecteur.exe` (sans option). Relève le code de sortie et le journal.
- Ouvre le fichier retour (copie dans `DossierHistorique\Retours`, nom `…_RETOUR_aaaaMMjj_HHmmss.xlsx`) et résume par onglet : nombre de lignes OK / REJET et les motifs distincts (colonne REMARQUE).
- Vérifie l'anti-doublon : aucun BL en double.
  ```sql
  SELECT DO_Piece, COUNT(*) AS nb FROM F_DOCENTETE WHERE DO_Domaine = 0 AND DO_Type = 3 GROUP BY DO_Piece HAVING COUNT(*) > 1;
  ```
  Attendu : aucune ligne.

### 5. Contrôle des BL
```sql
SELECT DO_Piece, DO_Statut, DO_Tiers, DO_Date, DO_Ref, DO_Coord01, DO_Coord02, DO_Coord03, DO_Coord04,
       DO_Devise, LI_No, DO_DebutPeriod, DO_FinPeriod, DO_TotalHT, DO_TotalTTC
FROM F_DOCENTETE WHERE DO_Domaine = 0 AND DO_Type = 3 ORDER BY DO_Piece;
SELECT DO_Piece, AR_Ref, DL_Design, DL_Qte, DL_PrixUnitaire, DL_MontantHT, DL_Taxe1
FROM F_DOCLIGNE WHERE DO_Domaine = 0 AND DO_Type = 3 ORDER BY DO_Piece, DL_Ligne;
```
Totaux HT attendus : FA007651 19 887,05 · FA009652 7 244 · FC06104126 1 670 · FC06124526 176 · FC06129226 1 336 · FC06135326 3 622 (FC06133626 : 28 144,50, s'il est encore en BL). TVA 20 % partout.

### 6. Facturation (faite par moi dans Sage)
- Demande-moi de transformer **un ou deux BL** en facture puis de **comptabiliser** (mise à jour comptable). Attends ma confirmation et les n° de facture.
- Vérifie :
  ```sql
  SELECT e.DO_Piece, e.DO_Type, e.DO_Tiers, e.DO_TotalTTC, e.DO_EStatut, l.DL_PieceBL
  FROM F_DOCENTETE e JOIN F_DOCLIGNE l ON l.DO_Domaine = e.DO_Domaine AND l.DO_Type = e.DO_Type AND l.DO_Piece = e.DO_Piece
  WHERE e.DO_Domaine = 0 AND e.DO_Type IN (6, 7) ORDER BY e.DO_Piece;
  ```
  Attendu : la facture en DO_Type 7 (comptabilisée), `DL_PieceBL` = n° du BL d'origine.

### 7. Export des factures
- Lance `FlorenceDore.Connecteur.exe --export-factures`. Relève le message et le code de sortie.
- Ouvre le fichier `FLORENCE_DORE_EXPORT_FACTURES_*.xlsx` produit dans `DossierSortie` : onglets `F_DOCENTETE` (32 colonnes + `DO_DateEcheance`) et `F_DOC_LIGNES VENTES` (13 colonnes + `DL_PieceBL`). Vérifie pour chaque facture : n° Sage, client, totaux, `DO_EStatut`, échéance, `DL_PieceBL`.
- Relance `--export-factures` : attendu « Aucune facture nouvelle ou modifiée ».

### 8. Relance de l'import (anti-doublon)
- Sage fermé, relance l'import avec le même fichier : tous les documents déjà créés ou facturés doivent être rejetés « Déjà importé », aucun nouveau BL.

## Rapport attendu

Un rapport en français, court et factuel :
1. **Environnement** : chemin du connecteur, version, paramètres (sans mots de passe), écarts.
2. **Paramétrage Sage** : conforme / manquant.
3. **Tableau des étapes 3 à 8** : étape · commande · résultat obtenu · attendu · OK / KO.
4. **Écarts et anomalies** nouveaux (hors liste « déjà constaté »), avec la preuve : extrait de journal, résultat SQL, ligne du fichier retour.
5. **Ce que tu n'as pas pu vérifier** et pourquoi.

Ne conclus jamais « OK » sans l'avoir vérifié par une requête, un journal ou un fichier.
