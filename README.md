# Connecteur Florence Doré – Flowork ↔ Sage 100c

Import des référentiels envoyés par Flowork dans Sage 100c v12, via les Objets Métiers :
familles d'articles, articles, clients, contacts, lieux de livraison (palier 1),
avec une interface graphique WinForms (même socle et mêmes composants que Plastem Import) et une console pour l'automatisation.

Documentation technique complète (règles, correspondance des champs, messages de rejet, interface, tests) : **DOCUMENTATION.md**.
Guide d'utilisation illustré : vue **Guide** de l'interface (`FlorenceDore.Connecteur.App/Guide/guide.md`, captures refaites par `Outils/CapturesGuide`, DOCUMENTATION.md § 10).

Familles clients : importées dans la table F_FAMILLE de Sage (type Détail), comme le prévoit le dictionnaire.

Palier 2 (développé le 27/11/2026, à recetter sur la base de test) :
- **documents de vente** (onglets F_DOCENTETE + F_DOC_LIGNES VENTES) importés en **bons de livraison (DO_Type 3) ou en factures (DO_Type 6)**, jamais 7, au statut DO_Statut du fichier, un document entier ou rien, anti-doublon sur DO_Piece ;
- **export des factures (6) et factures comptabilisées (7)** des 90 derniers jours (et avoirs) vers Flowork, toutes renvoyées à chaque export, avec leur statut de facture électronique, lu en SQL lecture seule.
Point bloquant possible : dates de période non exposées par les Objets Métiers V12 (DOCUMENTATION.md § 11.3).

Corrections suite à la réunion du 01/12/2026 (développées le 02/12/2026, à recetter sur FLORENCE_DORE du serveur V12c de test) :
infos libres clients 2 à 4 et document 4, champs de facture électronique des clients, catégorie France / CEE / Export (N_CatTarif),
TVA déterminée par Sage (0 % accepté), aucune troncature (rejet explicite), export 6 + 7 sur 90 jours, mention « Altaïs – Tout pour la gestion »,
carte Automatisation retirée (tâche planifiée à définir plus tard). Détail : DOCUMENTATION.md, encadré en tête.

## Solution

| Projet | Rôle |
| --- | --- |
| `FlorenceDore.Connecteur.Core` | Moteur : paramètres, connexion Sage, lecture Excel, imports, fichier retour, historique |
| `FlorenceDore.Connecteur` | Console `FlorenceDore.Connecteur.exe [--simulation \| --export-factures]`, pour le Planificateur de tâches |
| `FlorenceDore.Connecteur.App` | Interface WinForms `FlorenceDore.Connecteur.App.exe` (projet de démarrage) |

## Prérequis

- Visual Studio 2022 ou plus récent, SDK .NET 10, compilation **x86** (Objets Métiers = COM 32 bits).
  Sur le serveur : runtime **.NET 10 Desktop (x86)**.
- Objets Métiers Sage 100c v12 installés sur le poste.
- Référence Objets Métiers : `FlorenceDore.Connecteur.Core\lib\Interop.Objets100cLib.dll`, générée par TlbImp depuis
  `C:\Program Files (x86)\Common Files\Sage\Objets métiers\objets100c.dll` (voir DOCUMENTATION.md § 9.2).
- Paquets NuGet ClosedXML 0.104.2 et System.Security.Cryptography.ProtectedData (restaurés automatiquement).
- Dans Sage (base de test ET base de production) : créer l'information libre client
  « ID FLOWORK » qui reçoit l'ID Flowork (nom réglable dans Paramètres > Client et ERP), et les autres
  informations libres client et document aux intitulés fixés dans `Config/IntitulesSage.cs`.

## Configuration

Fichier commun aux deux programmes : `%ProgramData%\Altais\FlorenceDore\parametres.json`
(créé au premier lancement ; autre emplacement possible avec la variable `FLORENCEDORE_PARAMETRES`).
Le plus simple est de le remplir depuis l'interface : **Paramètres** > Connexion Sage > **Tester la connexion** > **Enregistrer les paramètres**.
Le mot de passe Sage y est chiffré (DPAPI, propre au poste) : un fichier copié d'un autre poste demande de le ressaisir.
Un fichier illisible n'empêche pas d'ouvrir l'interface : elle le signale, et garde une copie `parametres.json.illisible` à l'enregistrement.
La carte **Client et ERP** des Paramètres règle le nom du client, celui de l'ERP et l'information libre de l'identifiant :
ils sont repris dans toute l'interface, les messages, le guide et le nom des classeurs d'export (DOCUMENTATION.md § 8).

## Lancement

Interface : `FlorenceDore.Connecteur.App.exe` → **Imports** > carte **Import complet** (ou une carte d'onglet) > **Lancer l'import**,
puis choix du fichier (le dialogue s'ouvre sur le dossier d'entrée). La simulation reste disponible en console.

Console (Planificateur de tâches, toutes les `IntervalleImportMinutes` minutes) :

```
FlorenceDore.Connecteur.exe                     import réel, puis export des factures s'il est dû
FlorenceDore.Connecteur.exe --simulation        contrôles + fichier retour, rien n'est écrit dans Sage
FlorenceDore.Connecteur.exe --export-factures   export des factures 6 et 7 des 90 derniers jours, tout de suite
```

Déroulé :
1. Lecture de `DossierEntree\NomFichier` (un onglet par table, en-têtes = noms SQL du dictionnaire).
2. Onglets traités dans l'ordre : F_FAMILLE_CLIENTS, F_COMPTETCLIENTS, F_CONTACT CLIENT, Client Lieu Livraison,
   F_FAMILLE_ARTICLES, F_ARTICLE, puis F_DOCENTETE + F_DOC_LIGNES VENTES (documents de vente : BL type 3 ou facture type 6).
3. Chaque ligne est contrôlée (obligatoire, longueur, type, valeurs autorisées), puis créée ou mise à jour dans Sage.
   Une valeur trop longue n'est jamais tronquée : la ligne est rejetée avec un motif explicite.
   Une cellule vide efface la donnée existante (« on écrase »).
4. Un client dont le compte payeur n'existe pas encore est retenté à la fin de l'onglet.
5. Fichier retour : le classeur reçu + colonnes STATUT (OK / REJET / DEJA IMPORTE pour un document déjà dans Sage) et REMARQUE ;
   CT_DateMAJ = date et heure du traitement pour les clients importés.
   Déposé dans `DossierSortie` (sauf simulation) et conservé dans `DossierHistorique\Retours`.
6. Import réel complet : le fichier reçu est renommé avec la date et l'heure et déplacé dans `DossierTraite`.
7. Historique (`DossierHistorique` : un résumé JSON + le détail des lignes par traitement, affiché dans l'interface)
   et journal texte (`DossierLogs`). Un historique impossible à enregistrer est signalé, sans mettre le traitement en erreur.

Codes de sortie de la console : 0 = terminé ou rien à traiter, 1 = erreur bloquante ou inattendue, 2 = configuration invalide
(ou `--simulation` combiné à `--export-factures`, refusé : l'export n'a pas de simulation).
Dans l'interface, la fenêtre ne se ferme pas pendant un import ou un export.

## Clés de rapprochement

| Onglet | Clé |
| --- | --- |
| F_FAMILLE_ARTICLES | FA_CodeFamille |
| F_ARTICLE | AR_Ref |
| F_COMPTETCLIENTS | CT_Num (ID Flowork stocké dans l'info libre) |
| F_CONTACT CLIENT | CT_Num + CT_Nom + CT_Prenom |
| Client Lieu Livraison | CT_Num + LI_Intitule ; le lieu principal créé par Sage à la création du client est mis à jour, pas dupliqué |
| F_DOCENTETE + F_DOC_LIGNES VENTES | DO_Piece (n° Flowork) : un document déjà connu de Sage est marqué « DEJA IMPORTE » (ignoré, pas une erreur), jamais mis à jour |

## Points à vérifier sur la base de test

1. **Recette de l'interface sur la base de test** : l'interface compile et s'affiche (vues vérifiées sur un fichier
   de test en simulation) ; un import réel dans Sage reste à faire.
2. **N_Service / N_Contact** : pris comme rang dans les paramètres Sage (services et types de contacts).
   Vérifier que 1 = Facturation, 2 = Comptabilité, 3 = Autre dans le dossier Florence Doré.
3. **Code taxe** : écrit via `param.Taxe[1] = FactoryTaxe.ReadCode(code)` (compile ; à valider sur la base).
4. **Compte de vente par défaut** : 707100 (dictionnaire) doit exister dans le plan de Florence Doré
   (leurs comptes sont sur 8 chiffres). Sinon, les 17 articles sans compte seront rejetés.
5. **Catégorie comptable de vente** : « Vente France » par défaut (`CategorieComptaVente`) ; elle doit exister dans
   Paramètres société > Comptabilité > Catégories comptables.
6. **Pays** : CT_Pays doit correspondre à un intitulé de la table des pays Sage (contrôle sans tenir compte des majuscules).
7. **LI_No et CT_No** : non exposés par les Objets Métiers, ils sont lus en SQL (lecture seule) et renvoyés dans le fichier retour. Renseigner la connexion SQL dans Paramètres > Connexion SQL, puis **Tester la connexion SQL**.
   LI_Commentaire est importé ; N_Expedition et N_Condition prennent la valeur par défaut de Sage.
8. **Unité de vente et nature d'article** : valeurs par défaut de Sage (héritées de la famille).
9. **Documents de vente** : créer les informations libres de document « Donneur Ordre 1 », « Donneur Ordre 2 »,
   « Email Donneur Ordre » ; importer le fichier `… + BL TEST 27-11-2026.xlsx` sur une copie de la base de test :
   18 BL « À facturer » attendus, 3 rejets ; relancer : 18 « Déjà importé ». Vérifier dans les remarques si les dates
   de période ont été écrites.
10. **Export des factures** : transformer deux BL en une facture, la comptabiliser, puis **Générer l'export** :
   la facture doit sortir avec son DO_Ref, son DO_EStatut et ses totaux (mêmes colonnes que l'import).
