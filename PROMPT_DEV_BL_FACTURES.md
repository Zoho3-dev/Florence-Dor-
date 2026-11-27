# Prompt de développement — Palier 2 : import des bons de livraison et export des factures

> À donner tel quel à un développeur ou à un agent de code qui travaille dans ce dépôt.
> Rédigé le 27/11/2026 à partir du dictionnaire du 26/11/2026, des réponses écrites d'Altaïs à Flowork et du fichier d'échanges Flowork/Altaïs.

---

## 1. Rôle et objectif

Tu es développeur C# senior, spécialiste de Sage 100c V12 (Objets Métiers) et de ce connecteur.
Tu dois ajouter au connecteur **FlorenceDore.Connecteur** les deux flux du palier 2, sans rien casser du palier 1 :

1. **Import des documents de vente Flowork en bons de livraison (BL) Sage**, au statut « À facturer ».
2. **Export vers Flowork des factures comptabilisées** (et des avoirs), avec leur statut de facture électronique.

Le résultat doit être **prêt pour la recette sur la base de test FLORENCE_DORE** : compilé, testé en simulation, documenté.

---

## 2. Ce qui existe (à lire avant d'écrire une ligne)

| Élément | Où | À retenir |
|---|---|---|
| Moteur d'import | `FlorenceDore.Connecteur.Core/Import/TraitementClasseur.cs` | Onglets traités dans l'ordre de `Imports()`, contrôle d'en-têtes strict, contrôle ligne (`ControleLigne`), import ligne par ligne (`IImportOnglet.Importer`), seconde passe (`DependanceAbsenteException`), fichier retour, historique. |
| Description des colonnes | `Import/ChampSpec.cs` | Texte / Entier / Decimal / Date, longueur, obligatoire, majuscules, valeurs autorisées, colonne `Facultative` en fin d'onglet. |
| Noms des onglets | `Import/Onglets.cs` | `DocumentsVente = "F_DOCENTETE"` existe déjà ; ajouter `LignesVente = "F_DOC_LIGNES VENTES"`. |
| Connexion Sage | `Sage/SageConnexion.cs` | `Compta` (BSCPTAApplication100c) et `Gescom` (BSCIALApplication100c), ouvertes une seule fois. |
| Lecture SQL | `Sage/SageSql.cs` | **Lecture seule** (`ApplicationIntent.ReadOnly`), utilisée pour `LI_No` et `CT_No`. Aucune écriture SQL n'est autorisée. |
| Fichier retour | `Excel/FichierRetour.cs` | Colonnes statut/remarque ajoutées après les colonnes attendues ; `EcrireNumero`, `EcrireDate`. |
| Historique | `Historique/*.cs` | Résumé JSON + `*.lignes.json` séparé. |
| Paramètres | `Config/Parametres.cs` | `ExportAutomatique`, `ExportToutesLesHeures`, `ExportHeure` existent déjà (prévus pour l'export des factures). |
| Interface | `FlorenceDore.Connecteur.App` (WinForms .NET 10, sans Designer) | Carte « Documents de vente » via `CreerCarteAVenir` (`MainForm.Dashboard.cs`, l. ~119) ; carte « Factures » (`MainForm.Export.cs`, `BuildFacturesCard`) ; colonnes du détail dans `UI/ImportRowColumns.cs`. |
| Interop Sage | `Core/lib/Interop.Objets100cLib.dll` | Généré par TlbImp (`/namespace:Objets100cLib /machine:X86`) depuis `objets100c.dll`. |

Conventions du projet, à respecter strictement :
- .NET 10 `net10.0-windows`, **x86** obligatoire (Objets Métiers 32 bits), appels Sage sur thread STA (`ExecuteurSage`).
- Code, commentaires, messages d'erreur et journal **en français**, même style que les classes `*Import.cs` existantes.
- Pas de nouveau paquet NuGet (ClosedXML, Microsoft.Data.SqlClient et ProtectedData suffisent).
- Interface : composants maison (`Card`, `FlatButton`, `AppPalette`…), Brand seule couleur Altaïs, aucun « Bientôt disponible ».
- **Ne pas générer de paquet de livraison (zip / publish)** : il est produit plus tard, sur demande.

---

## 3. Sources de vérité

1. Dictionnaire : `…\Downloads\Sage100_Dictionnaire_F_COMPTET_FAMILLE_ARTICLE_DOCENTETE 26-11-2026.xlsx`, onglets **F_DOCENTETE** (32 champs) et **F_DOC_LIGNES VENTES** (13 champs), plus le Lisez-moi.
2. Réponses Altaïs à Flowork (WorkDrive, « REPONSES ALTAIS - CHAMPS NON PRIS EN CHARGE 16-11-2026.docx »).
3. Fichier d'échanges (« ECHANGES FLOWORK ALTAIS … 02:07:2026.xlsx »), onglets « CHAMPS PIECE DE VENTE » et « INFOS A REMONTER ».
4. Documentation Objets Métiers : `…\Downloads\V12_Sage 100cloud Objets metiers v1220.pdf` (exemple `CreateProcess_Document` p. 110-111, propriétés `IBODocumentVente3` en annexe p. ~400).
5. Fichier de test : `…\Florence Doré\Livraison\FLORENCE DORE - IMPORT SAGE - LOT VALIDATION 100 CLIENTS + BL TEST 27-11-2026.xlsx`.

En cas de contradiction, l'ordre ci-dessus fait foi. Tout ce qui n'est pas tranché ici va dans « Points ouverts » (§ 10) : **ne pas trancher seul**.

---

## 4. Règles métier décidées (ne pas les remettre en cause)

1. **Documents importés en BL** : `DO_Domaine = 0`, `DO_Type = 3` (bon de livraison ; 5 est un bon d'avoir, c'était une erreur du dictionnaire du 16/11), `DO_Statut = 2` « À facturer » (= `DocumentStatutType.DocumentStatutTypeAPrepare`).
   Raison : Flowork ne peut pas garantir une numérotation de facture continue. L'utilisatrice transforme les BL en factures dans Sage, qui numérote.
2. **DO_Piece** = numéro Flowork, unique, conservé tel quel sur le BL, identique sur l'entête et toutes ses lignes.
3. **Un document = une entête + toutes ses lignes, dans le même fichier**, importé en une seule fois : tout ou rien.
4. **Anti-doublon** : un `DO_Piece` déjà connu de Sage est rejeté (« déjà importé »). Cela vaut aussi s'il a déjà été transformé en facture : le BL a alors disparu, mais les lignes de la facture gardent `DL_PieceBL`.
5. **Pas de modification par réimport** : Altaïs a conseillé de ne pas modifier dans Flowork un document déjà envoyé. Une correction se fait à la main dans Sage.
6. **Adresses** : l'adresse de facturation est celle de la fiche client. Le lieu de livraison (`LI_No`) doit exister sur ce client ; s'il est vide, le **lieu principal** du client est utilisé.
7. **Champs libres de l'entête**, tels que figés dans le dictionnaire et les réponses Altaïs :
   - `DO_Ref` : n° de devis / dossier de production (chaîne Flowork, transmise dans l'UBL) ;
   - `DO_Coord01` : n° de bon de commande (PO) client ;
   - `DO_Coord02` : centre de coût ;
   - `DO_Coord03` : nom de l'événement ;
   - `DO_Coord04` : réservé, contenu à préciser ;
   - `DO_InformationLibre01` / `02` : donneurs d'ordre 1 et 2 ;
   - `DO_InformationLibre03` : e-mail du donneur d'ordre ;
   - `DO_InformationLibre04` : réservé, contenu à préciser ;
   - `DO_DebutPeriod` / `DO_FinPeriod` : dates de l'événement (champs natifs, transmis dans l'UBL) ;
   - `DO_Period` : 1 sans dates d'événement, 2 avec.
8. **Taxe** : seule la TVA collectée à 20 % (taux en %, TVA/débit) est traitée. Une ligne dont la taxe calculée par Sage n'est pas 20 % est rejetée, avec le document entier.
9. **Devise** : seule la valeur 0 (aucune) est acceptée.
10. **Retour d'import** : même structure que le fichier reçu, avec statut et remarque par ligne, comme pour le palier 1.
11. **Export des factures** : fichiers « retour » sur la même structure que l'aller (onglets F_DOCENTETE et F_DOC_LIGNES VENTES), fréquence réglable en heures ou lancement manuel.
12. **Statut de facture électronique** : `DO_EStatut`, valeurs 0 à 7 (0 Aucun, 1 À transmettre, 2 Transmise, 3 Réceptionnée, 4 Traitée, 5 Refusée, 6 Bon à payer, 7 Postée destinataire), mis à jour par la plateforme Sage et **lu en SQL** : les Objets Métiers ne l'exposent pas pour les ventes.

---

## 5. Étape 0 — vérifications bloquantes, avant de coder

Faire ces contrôles, consigner le résultat dans `DOCUMENTATION.md`, et **s'arrêter pour demander une décision** si l'un échoue.

1. **Dates de période (`DO_DebutPeriod`, `DO_FinPeriod`)**.
   L'interop actuel (`Interop.Objets100cLib.dll`, version 12.0.0.0, généré sur le poste de développement) **n'expose pas ces propriétés**. Une recherche par réflexion sur tous les types n'a rien donné. Il n'expose pas non plus `DO_EStatut`.
   → Régénérer l'interop depuis `objets100c.dll` **du serveur RAPX01125**, qui peut être plus récent, puis rechercher ces membres par réflexion (PowerShell 32 bits : `C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe`).
   → S'ils sont toujours absents, **ne pas contourner**, ni par une écriture SQL, ni en les déplaçant dans un autre champ. Remonter le point à Altaïs (Patricia Tourel) : c'est l'un des trois champs transmis dans l'UBL. Options à leur soumettre : mise à jour des Objets Métiers, écriture SQL contrôlée (compte en écriture, contraire au principe actuel), ou saisie manuelle.
   → En attendant la décision, coder l'import **sans** ces deux champs, mais garder leur contrôle de format, et signaler sur chaque document la remarque « Dates de période non écrites (Objets Métiers) ».
2. **Colonnes SQL** : vérifier par `INFORMATION_SCHEMA.COLUMNS` sur FLORENCE_DORE l'existence de `F_DOCENTETE.DO_EStatut`, `DO_DebutPeriod`, `DO_FinPeriod`, `F_DOCLIGNE.DL_PieceBL` et `F_DOCREGL.DR_Date`. L'onglet « Vérification SQL » du dictionnaire contient la requête.
3. **Paramétrage Sage** : les informations libres de document « Donneur Ordre 1 », « Donneur Ordre 2 » et « Email Donneur Ordre » doivent exister. Il faut aussi vérifier le libellé exact des périodicités d'indice 1 et 2.
4. **Numérotation** : le préfixe des pièces Flowork (les données de test utilisent `FW26…`) ne doit pas chevaucher les souches BL de Sage. Sinon, une saisie manuelle dans Sage peut prendre un numéro que Flowork enverra ensuite.

---

## 6. Flux 1 — import des bons de livraison

### 6.1 Onglets et colonnes (en-têtes stricts, dans cet ordre)

**F_DOCENTETE** (32 colonnes) :
`DO_Domaine, DO_Type, DO_Piece, DO_Date, DO_Ref, DO_Tiers, DO_Period, DO_Devise, LI_No, CT_NumPayeur, DO_Coord01, DO_Coord02, DO_Coord03, DO_Coord04, DO_DebutPeriod, DO_FinPeriod, DO_InformationLibre01, DO_InformationLibre02, DO_InformationLibre03, DO_InformationLibre04, DO_Statut, DO_Heure, DO_Contact, DO_DateLivrRealisee, DO_PieceOrig, DO_EStatut, DO_TotalHT, DO_DocType, DO_TotalHTNet, DO_TotalTTC, DO_NetAPayer, DO_MontantRegle`

| Champ | Contrôle à l'aller |
|---|---|
| DO_Domaine | Entier obligatoire, = 0 |
| DO_Type | Entier obligatoire, = 3 |
| DO_Piece | Texte 13, obligatoire, majuscules, unique dans l'onglet |
| DO_Date | Date obligatoire |
| DO_Ref | Texte 17 |
| DO_Tiers | Texte 17, obligatoire, majuscules, client existant |
| DO_Period | Entier, 1 ou 2 |
| DO_Devise | Entier, 0 |
| LI_No | Entier facultatif ; s'il est renseigné, doit appartenir au client |
| CT_NumPayeur | Texte 17, majuscules, client existant ; vide = le client lui-même |
| DO_Coord01…04 | Texte 25 |
| DO_DebutPeriod / DO_FinPeriod | Dates ; fin ≥ début ; obligatoires si DO_Period = 2 |
| DO_InformationLibre01…04 | Texte **25** : longueur SQL réelle, la plus stricte, tant qu'Altaïs n'a pas tranché 25 ou 69 (voir § 10) |
| DO_Statut | Entier, = 2 |
| DO_Heure | Ignoré à l'aller : heure système |
| DO_Contact | Texte 35 ; s'il est renseigné, doit correspondre à un contact du client (nom, ou « nom prénom ») |
| DO_DateLivrRealisee | Date facultative |
| DO_PieceOrig, DO_EStatut, DO_TotalHT, DO_DocType, DO_TotalHTNet, DO_TotalTTC, DO_NetAPayer, DO_MontantRegle | **Colonnes de retour** : ignorées à l'aller (vides attendues, non bloquant si remplies) |

**F_DOC_LIGNES VENTES** (13 colonnes) :
`DO_Domaine, DO_Type, CT_Num, DO_Piece, AR_Ref, DL_Design, DL_Qte, DL_Remise01REM_Valeur, DL_Remise01REM_Type, DL_PrixUnitaire, DL_Taxe1, DL_TypeTaux1, DL_TypeTaxe1`

| Champ | Contrôle |
|---|---|
| DO_Domaine / DO_Type | = entête (0 / 3) |
| CT_Num | = DO_Tiers de l'entête |
| DO_Piece | Doit exister dans F_DOCENTETE |
| AR_Ref | Texte 18, obligatoire, majuscules, article existant |
| DL_Design | Texte 69 ; vide = désignation de l'article |
| DL_Qte | Décimal obligatoire, ≠ 0 |
| DL_Remise01REM_Valeur | Décimal ≥ 0, défaut 0 |
| DL_Remise01REM_Type | Entier 0, 1 ou 2 (montant, %, unité), défaut 0 |
| DL_PrixUnitaire | Décimal ; vide = prix proposé par Sage |
| DL_Taxe1 | 20 ou vide |
| DL_TypeTaux1 | 0 ou vide |
| DL_TypeTaxe1 | 0 ou vide |

### 6.2 Architecture

Le modèle « une ligne = un enregistrement » de `IImportOnglet` ne convient pas : un BL regroupe une entête et N lignes, sur deux onglets.
- Créer une classe dédiée, `Import/DocumentVenteImport.cs` (+ `DocumentVente`, `LigneDocumentVente`), et un traitement spécifique appelé par `TraitementClasseur` **après** les articles (ordre : … familles d'articles, articles, documents).
- Réutiliser `ChampSpec`, `LigneExcel`, `ControleLigne`, `FichierRetour`, `ResultatOnglet`, `LigneTraitee` : mêmes en-têtes stricts, mêmes colonnes de statut, même historique.
- Produire **deux `ResultatOnglet`** (entêtes, lignes) pour que l'interface et l'historique fonctionnent sans cas particulier.
- Un onglet absent donne le statut `Absent`, comme aujourd'hui. Si un seul des deux onglets est présent, tous les documents sont rejetés avec un message explicite.

### 6.3 Étapes du traitement

1. **Lecture et contrôle de format** de chaque ligne des deux onglets (`ControleLigne`).
2. **Regroupement** des lignes par `DO_Piece`, puis contrôles de cohérence :
   - entête en double ;
   - entête sans ligne ;
   - lignes sans entête ;
   - `CT_Num` ≠ `DO_Tiers` ;
   - type ou domaine différent de l'entête.
3. **Contrôles Sage**, avant toute écriture :
   - client, payeur et articles existants ;
   - lieu de livraison du client ;
   - contact ;
   - `DO_Piece` déjà présent : `Gescom.FactoryDocumentVente.ExistPiece(DocumentTypeVenteLivraison, piece)`, **et** en SQL dans `F_DOCENTETE` (`DO_Domaine = 0`) ou dans `F_DOCLIGNE.DL_PieceBL` (BL déjà transformé). Sans SQL, ne faire que le contrôle Objets Métiers et le signaler dans le journal.
4. **Création** via le processus `IPMDocument`, transactionnel, recommandé par Sage :
   ```csharp
   IPMDocument process = sage.Gescom.CreateProcess_Document(DocumentType.DocumentTypeVenteLivraison);
   var doc = (IBODocumentVente3)process.Document;
   doc.SetDefaultClient(client);
   doc.DO_Piece = piece;                 // numéro Flowork
   doc.DO_Date = date; doc.DO_Ref = reference;
   doc.DO_Coord[1..4] = …;              // propriété indexée (1 à 4)
   doc.TiersPayeur = payeur;            // si renseigné
   doc.LieuLivraison = lieu;            // IBOClientLivraison3 (voir 6.4)
   doc.DO_Contact = contact;
   doc.DO_DateLivrRealisee = …;
   doc.Periodicite = …;                 // IBPPeriodicite d'indice DO_Period
   doc.DO_Statut = DocumentStatutType.DocumentStatutTypeAPrepare; // 2 = À facturer
   doc.InfoLibre["Donneur Ordre 1"] = …; // noms issus des paramètres
   foreach (ligne)
   {
       var l = (IBODocumentVenteLigne3)process.AddArticle(article, qte);
       l.DL_Design = …; l.DL_PrixUnitaire = …;   // si fournis
       l.Remise.FromString(…);                     // "10%" ou "15" (montant) ou "2U" ; vérifier la syntaxe avec la doc
   }
   if (!process.CanProcess) → rejet avec le texte de process.Errors (IFailInfo.Text) ;
   else process.Process();
   ```
   - Vérifier chaque nom de membre sur l'interop par réflexion avant de l'utiliser. Les membres confirmés le 27/11/2026 sont :
     - `IBODocumentVente3` : `DO_Coord`, `DO_Contact`, `DO_DateLivrRealisee`, `DO_Statut`, `LieuLivraison`, `TiersPayeur`, `Periodicite`, `InfoLibre`, `SetDefaultClient` ;
     - `IBODocumentVenteLigne3` : `Remise`, `Taxe`, `DL_PieceBL` ;
     - `IPMDocument` : `AddArticle`, `CanProcess`, `Errors`, `Process`.
   - Après `Process`, relire le document créé pour vérifier la taxe de chaque ligne (règle 8). En cas d'écart, **supprimer le BL créé** et rejeter le document. Mieux, contrôler la taxe de chaque ligne avant `Process`, via `l.Taxe[1]` et le taux.
   - Toute exception COM d'un document est attrapée : le document est rejeté, le traitement continue avec le suivant.
   - Le message « Ce fichier est en cours d'utilisation ! » (Sage ou les Paramètres société ouverts) doit être traduit en message clair : « Fermez Sage et les Paramètres société sur le serveur, puis relancez l'import. »
5. **Retour** :
   - statut et remarque sur **chaque** ligne des deux onglets. Si un document est rejeté, son entête et toutes ses lignes portent le même motif ;
   - pour un BL créé, remplir dans l'onglet entête `LI_No` (lieu réellement utilisé, lu en SQL) et `DO_Heure`, ainsi que `DO_TotalHT`, `DO_TotalHTNet`, `DO_TotalTTC` et `DO_NetAPayer`, relus sur le document Sage ;
   - `DO_Statut` reste 2.
6. **Simulation** (`--simulation` ou bouton) : format et cohérence. Si la lecture SQL est configurée, ajouter les contrôles d'existence du client, des articles, du lieu et des doublons, en lecture seule. Ne jamais ouvrir Sage en écriture en simulation.

### 6.4 Lieu de livraison

`LI_No` n'est pas exposé par les Objets Métiers (constaté au palier 1).
- `LI_No` renseigné : lire en SQL `LI_Intitule` pour (`CT_Num`, `LI_No`), puis `client.FactoryClientLivraison` et rechercher par intitulé, comme `LieuLivraisonImport.Trouver`. S'il n'est pas trouvé, le document est rejeté. Sans SQL, rejeter avec « LI_No renseigné mais lecture SQL non configurée ».
- `LI_No` vide : `client.LivraisonPrincipal`. S'il n'y a pas de lieu principal, laisser la valeur par défaut de Sage et l'indiquer dans la remarque.

---

## 7. Flux 2 — export des factures comptabilisées

1. **Sélection**, en SQL lecture seule : `F_DOCENTETE` avec `DO_Domaine = 0` et `DO_Type = 7` (facture comptabilisée), avoirs compris (`DO_Provenance` = 1 retour, 2 avoir). Ajouter les lignes de `F_DOCLIGNE` et l'échéance (`F_DOCREGL`, plus petite `DR_Date` non réglée).
2. **Rapprochement avec Flowork** : `F_DOCLIGNE.DL_PieceBL` donne le n° du BL Flowork à l'origine de chaque ligne de facture. Une facture peut regrouper plusieurs BL.
3. **Incrémental** : un état local (JSON dans `DossierHistorique`) mémorise, pour chaque facture exportée, `DO_EStatut` et `DO_MontantRegle`. Une facture est réexportée quand l'une de ces valeurs change, ce qui permet de suivre le cycle de la facture électronique et des règlements. Un bouton « Tout réexporter » remet l'état à zéro.
4. **Fichier produit** dans `DossierSortie`, nommé `FLORENCE_DORE_EXPORT_FACTURES_<aaaaMMjj_HHmmss>.xlsx` :
   - onglet **F_DOCENTETE**, les 32 colonnes dans l'ordre de l'aller. On y remplit :
     - `DO_Piece` (n° de facture Sage), `DO_Date`, `DO_Ref`, `DO_Tiers`, `CT_NumPayeur` ;
     - `DO_Coord01…04`, `DO_InformationLibre01…04` ;
     - `DO_PieceOrig` et `DO_DocType` pour un avoir ;
     - `DO_EStatut`, `DO_TotalHT`, `DO_TotalHTNet`, `DO_TotalTTC`, `DO_NetAPayer`, `DO_MontantRegle`, `DO_Type = 7` ;
   - onglet **F_DOC_LIGNES VENTES**, les 13 colonnes ;
   - **colonnes ajoutées en fin d'onglet, à faire valider (§ 10)** : `DL_PieceBL` (onglet lignes) et `DO_DateEcheance` (onglet entêtes). Les placer en dernier, sur le modèle de `FA_CodeFamille` au palier 1.
5. **Déclenchement** :
   - **manuel** : carte « Factures » de l'onglet Export, bouton actif qui remplace le message « palier 2 » ;
   - **automatique** : paramètres existants `ExportAutomatique`, `ExportToutesLesHeures` / `ExportHeure`, et option console `--export-factures` pour le Planificateur de tâches. La case « Activer l'automatisation » suspend aussi l'export.
6. **Historique** : une entrée `Flux = "Export"`, avec le nombre de factures et d'avoirs et le fichier produit. Elle est visible dans l'historique des retours, avec les actions ouvrir, redéposer et supprimer existantes.

---

## 8. Interface et paramètres

- `ImportKind.DocumentsVente` : carte « Documents de vente » du tableau de bord **active**, à la place de `CreerCarteAVenir`, avec simulation et import. Elle est aussi incluse dans « Import complet ».
- `ImportRowColumns.ForDisplay` : colonnes pour les entêtes (N° pièce, Client, Date, Réf., Événement, Total HT) et pour les lignes (N° pièce, Article, Désignation, Qté, PU HT, Remise).
- Paramètres, carte « Règles d'import », nouveaux champs :
  - noms des 3 informations libres de document (par défaut « Donneur Ordre 1 », « Donneur Ordre 2 », « Email Donneur Ordre ») ;
  - préfixe attendu des pièces Flowork (facultatif, contrôle d'alerte).
- `DOCUMENTATION.md`, `README.md` et le `LISEZMOI.txt` de livraison sont mis à jour : flux, colonnes, règles, paramétrage Sage à faire une fois (informations libres de document), option console.

---

## 9. Tests et définition du « terminé »

**Non-régression** : sur le fichier de test, la simulation des 6 onglets du palier 1 doit rester **729 lignes OK, 0 rejet**.

**Fichier de test** (`… LOT VALIDATION 100 CLIENTS + BL TEST 27-11-2026.xlsx`) : 20 entêtes et 52 lignes. Les 18 premiers documents sont valides (`FW260000001` à `FW260000018`). Trois cas sont volontairement en erreur :

| Pièce | Cas | Résultat attendu |
|---|---|---|
| FW260000019 | Article `ART-INCONNU` | Document rejeté (entête + ligne), motif « article inconnu » |
| FW260000020 | Client `41999999` | Document rejeté, motif « client inconnu » |
| FW260000021 | Ligne sans entête | Ligne rejetée, motif « entête absente » |

Scénarios à dérouler, et à consigner dans `DOCUMENTATION.md` avec le résultat obtenu :
1. Simulation : 18 documents valides, 3 rejets ci-dessus.
2. Import réel sur une copie de FLORENCE_DORE : 18 BL créés au statut « À facturer », visibles dans Sage avec tous les champs. Fichier retour complété : `LI_No`, totaux.
3. Relance du même fichier : les 18 documents sont rejetés « déjà importé », aucun doublon dans Sage.
4. Dans Sage, transformer 2 BL en une seule facture, puis comptabiliser : l'export produit cette facture avec ses 2 `DL_PieceBL`, son `DO_EStatut` et son échéance.
5. Changer le statut de facture électronique, ou saisir un règlement, puis relancer l'export : seule cette facture est réexportée.
6. Sage ouvert pendant l'import : message clair, pas de plantage, historique en erreur.

**Terminé quand** :
- la solution compile en x86 sans nouvel avertissement ;
- les 6 scénarios ont passé ;
- l'interface n'a plus aucun message « palier 2 » ;
- la documentation est à jour ;
- les points de l'étape 0 sont tranchés ou explicitement remontés ;
- **aucun paquet de livraison n'a été généré**.

---

## 10. Points ouverts — à faire valider par Altaïs (Patricia Tourel), ne pas trancher seul

1. Dates de période non exposées par les Objets Métiers V12 du poste (§ 5.1).
2. Longueur des informations libres de document : 25 (SQL) ou 69 (dictionnaire) ? Question F4 de Flowork, sans réponse.
3. Contenu de `DO_Coord04` et de `DO_InformationLibre04`.
4. Colonnes de fin ajoutées à l'export : `DL_PieceBL` et `DO_DateEcheance`, à accepter par Flowork.
5. Périmètre de l'export : toutes les factures comptabilisées, ou seulement celles issues d'un BL Flowork ?
6. Compte de vente par défaut : Flowork signale que 707100 n'est pas dans le plan de Florence Doré (comptes réels 704…, 7085…, 7096…). Le fichier articles porte déjà ses comptes (70413000, 70850000…).
7. Préfixe de numérotation Flowork et souches BL Sage (§ 5.4).
