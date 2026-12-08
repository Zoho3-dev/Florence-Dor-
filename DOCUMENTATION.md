# Documentation technique – Connecteur Florence Doré (Flowork → Sage 100c)

Version : palier 1 (référentiels) + palier 2 (bons de livraison et factures, export des factures) + interface WinForms (socle Plastem Import) · 27/11/2026, corrections du 02/12/2026, mise à jour du 08/12/2026 (guide d'utilisation intégré, noms du client et de l'ERP en paramètres) · Altaïs

Référence fonctionnelle : dictionnaire de données Altaïs du 16/11/2026 corrigé le 26/11/2026 puis le 01/12/2026, réponses écrites d'Altaïs à Flowork, comptes rendus des réunions du 25/11/2026 et du 01/12/2026.

> **Corrections suite à la réunion du 01/12/2026 (développées le 02/12/2026, à recetter sur FLORENCE_DORE du serveur V12c de test)**
>
> - **Clients** : CT_InformationLibre02 à 04 importées si renseignées (intitulés Sage en paramètres) ; champs de facture électronique CT_FEAssujetti, CT_FEAutreIdentifType, CT_FEEntiteType, CT_FEEmission importés tels quels (CT_FEDateSynchro est en lecture seule dans les Objets Métiers : c'est Sage qui la date) ; nouvelle colonne facultative **N_CatTarif** (1 France, 2 CEE, 3 Export) écrite dans la **catégorie comptable** du client, celle qui détermine la TVA (§ 5.3). Logique de mise à jour inchangée.
> - **Documents de vente** : DO_Type **3 (bon de livraison) ou 6 (facture)**, jamais 7 ; DO_Statut 0, 1 ou 2 repris du fichier (vide = 2) ; DO_InformationLibre01 à **04** importées (69 caractères) ; TVA **déterminée par Sage** (20 %, 0 % ou autre taux paramétré) et contrôlée contre DL_Taxe1 quand il est renseigné ; remises 0 montant / 1 pourcentage / 2 unitaire inchangées ; un document déjà présent n'est jamais réimporté (statut DEJA IMPORTE + remarque) (§ 5.6).
> - **Longueurs** : une valeur trop longue n'est **jamais tronquée** ; elle n'est pas importée et le motif dit quoi raccourcir (§ 7). Aucune information libre ajoutée pour contourner une limite.
> - **Export** : factures **6 et 7** datées des **90 derniers jours** (paramètre `JoursExportFactures`), **toutes renvoyées à chaque export**, qu'elles aient déjà été envoyées ou non (§ 6.1).
> - **Interface** : mention « Altaïs – Tout pour la gestion » dans l'en-tête (tableau de bord, Exports, Paramètres) ; carte Automatisation retirée des Paramètres (la tâche planifiée et sa fréquence seront définies dans une étape ultérieure ; la console est inchangée) ; nouveaux paramètres : infos libres clients 2 à 4, info libre document 4, période d'export des factures. Fonctionnement manuel conservé.

---

## 1. Objectif et périmètre

Flowork (l'ERP de Florence Doré) dépose un classeur Excel sur le serveur Sage.
Le connecteur importe ce classeur dans Sage 100c v12 via les **Objets Métiers**, puis renvoie à Flowork un fichier retour indiquant, ligne par ligne, ce qui a été importé ou rejeté.

| Palier | Contenu | État |
| --- | --- | --- |
| 1 | Familles d'articles, articles, clients, contacts, lieux de livraison | **Livré (ce document)** |
| 1 bis | Familles clients | **Livré** : import dans F_FAMILLE (type Détail) ; rattachement des clients par la colonne FA_CodeFamille → statistique client « Famille client » |
| 2 | Documents de vente (entêtes + lignes) importés en bon de livraison (DO_Type 3) ou en facture (DO_Type 6) | **Développé** (§ 5.6), simulé ; création réelle à recetter sur la base de test |
| 2 | Export des factures (6) et factures comptabilisées (7) des 90 derniers jours vers Flowork | **Développé** (§ 6.1) ; à recetter |
| 3 | Interface graphique : cartes d'import / export, historique, paramètres | **Livrée** en WinForms .NET 10, à l'identique de Plastem Import ; toutes les cartes sont actives |

Toutes les écritures passent par les Objets Métiers. La base SQL de Sage n'est que **lue** (connexion en lecture seule, facultative) pour ce que les Objets Métiers n'exposent pas : LI_No des lieux de livraison et CT_No des contacts (documentation Objets Métiers V12.20, p. 237), numéros de pièce déjà connus (anti-doublon des BL), statut de facture électronique et échéances des factures exportées.

---

## 2. Vue d'ensemble

```mermaid
flowchart LR
    F[Flowork] -->|dépose le classeur| E[Dossier Entree]
    E --> C[Connecteur]
    C -->|Objets Métiers| S[(Sage 100c)]
    C -->|classeur + STATUT / REMARQUE| R[Dossier Sortie]
    C -->|fichier reçu horodaté| T[Dossier Traite]
    C --> L[Dossier Logs]
    C -->|traitement + copie du retour| H[Dossier Historique]
    R -->|récupère le retour| F
```

Deux programmes utilisent le même moteur (`FlorenceDore.Connecteur.Core`) et le même fichier de paramètres :

- **FlorenceDore.Connecteur.exe** (console) : lancé par le Planificateur de tâches Windows, sans écran ;
- **FlorenceDore.Connecteur.App.exe** (interface) : import complet ou d'un seul onglet, historique et détail des lignes, fichiers retour, paramètres.

Le moyen d'acheminement des fichiers entre Flowork et le serveur Sage (partage réseau, VPN, synchro…) n'est pas géré par Altaïs.

---

## 3. Déroulé d'un traitement

1. **Lecture de la configuration** (`parametres.json`, voir § 8). Si un paramètre obligatoire manque, arrêt avec le code 2.
2. **Recherche du fichier** `DossierEntree\NomFichier`. S'il est absent, le programme s'arrête normalement (code 0) : rien à traiter.
3. **Ouverture de Sage** : base comptable et base commerciale, une seule fois pour tout le traitement (pas en simulation).
4. **Traitement des onglets, dans cet ordre imposé** :
   1. `F_FAMILLE_CLIENTS`
   2. `F_COMPTETCLIENTS` (un client doit exister avant ses contacts et ses lieux)
   3. `F_CONTACT CLIENT`
   4. `Client Lieu Livraison`
   5. `F_FAMILLE_ARTICLES` (une famille doit exister avant ses articles)
   6. `F_ARTICLE`
   7. `F_DOCENTETE` + `F_DOC_LIGNES VENTES` (documents de vente, traités ensemble : ils référencent clients, lieux, contacts et articles ; voir § 5.6)
5. **Pour chaque onglet** :
   - un onglet absent du classeur est ignoré (noté dans le journal) ;
   - contrôle des en-têtes : ils doivent être **exactement** ceux du dictionnaire, dans le même ordre. Sinon l'onglet entier est rejeté. Seule exception : une colonne ajoutée après le dictionnaire et marquée facultative (FA_CodeFamille des clients) peut manquer en fin d'onglet ;
   - pour chaque ligne : contrôle de format, puis création ou mise à jour dans Sage ;
   - écriture du résultat dans les colonnes STATUT et REMARQUE ;
   - seconde passe pour les lignes mises de côté (voir § 4.5).
6. **Fermeture de Sage** (toujours, même en cas d'erreur).
7. **Fichier retour** enregistré dans `DossierHistorique\Retours`, et copié dans `DossierSortie` pour Flowork (pas en simulation : Flowork ne doit pas recevoir le résultat d'une simulation).
8. **Archivage** : le fichier reçu est renommé avec la date et l'heure et déplacé dans `DossierTraite` — seulement après un import réel complet (ni en simulation, ni pour un onglet importé seul depuis l'interface).
9. **Historique** : le traitement est enregistré dans `DossierHistorique` : un résumé `aaaaMMjj_HHmmss_id.json` (mode, durée, résultat par onglet avec créations / mises à jour / rejets, contrôle des en-têtes) et le détail des lignes `aaaaMMjj_HHmmss_id.lignes.json` (statut, valeurs renseignées, remarque ; écrit sans indentation, lu seulement à l'ouverture du détail). L'interface l'affiche dans « Exécutions récentes ».
10. **Journal** : début, fin et nombre de lignes OK / rejetées par onglet.

Si deux traitements ont lieu dans la même seconde, les noms de fichiers reçoivent un suffixe `_2`, `_3`… (aucun écrasement).

Si l'historique ne peut pas être enregistré (disque plein, droits), le traitement n'est pas en erreur pour autant : le message du résultat et le journal indiquent « historique non enregistré : … » (import et export des factures).
Les fichiers JSON (paramètres, historique) sont écrits dans un fichier temporaire puis remplacés d'un coup : un arrêt brutal ne laisse jamais un fichier à moitié écrit.

---

## 4. Règles générales

### 4.1 Création ou mise à jour

Chaque onglet a une clé. Si la clé existe déjà dans Sage, la fiche est **mise à jour** ; sinon elle est **créée**.

| Onglet | Clé |
| --- | --- |
| F_FAMILLE_ARTICLES | FA_CodeFamille |
| F_ARTICLE | AR_Ref (même code dans Flowork et Sage) |
| F_COMPTETCLIENTS | CT_Num |
| F_CONTACT CLIENT | CT_Num + CT_Nom + CT_Prenom |
| Client Lieu Livraison | CT_Num + LI_Intitule |

Schéma commun à tous les imports (méthode `Importer()`) :

```csharp
bool existe = fabrique.ExistReference(cle);
var fiche = existe ? fabrique.ReadReference(cle) : fabrique.Create();
// … affectation des champs …
if (existe) fiche.Write();                              // mise à jour
else { fiche.SetDefault(); fiche.WriteDefault(); }      // création avec les valeurs par défaut Sage
```

En cas d'erreur pendant l'écriture, la fiche est relue (`Read()`) pour annuler les modifications non enregistrées, et la ligne est rejetée. C'est aussi le cas de la ligne du paramétrage comptable d'un article et du client dont Sage refuse le lieu principal (§ 4.6).

### 4.2 On écrase

Décision du 25/11 : si Flowork renvoie une fiche qui existe déjà, **on écrase**, sans juger si la donnée est plus récente.
Une **cellule vide efface** la valeur existante dans Sage. Exceptions : l'ID Flowork (CT_InformationLibre01), le prix de vente et la civilité ne sont écrits que s'ils sont renseignés.

### 4.3 Contrôles avant écriture

Faits par `ControleLigne`, à partir de la définition des colonnes (`ChampSpec`) :

- champ obligatoire renseigné ;
- longueur maximale respectée (**aucune valeur n'est tronquée** : la ligne est rejetée) ;
- type : entier, nombre décimal (« NaN » et « Infinity » refusés), date ;
- valeurs autorisées (ex. CT_Type = 0, LI_Principal = 0 ou 1).

Les champs « chaîne alphanumérique majuscules » du dictionnaire (codes, références, numéros de compte) sont **mis en majuscules** à la lecture.

### 4.4 Valeurs par défaut

| Champ | Règle |
| --- | --- |
| CT_Type | Implicite : on crée toujours un client |
| CT_NumPayeur | Vide ou égal à CT_Num : le client est son propre payeur |
| AR_UniteVen, AR_Nature | Valeurs par défaut Sage (héritées de la famille) |
| AR_SuiviStock, FA_SuiviStock | Aucun, posé à la création uniquement |
| AR_CompteComptableVente | Vide → `CompteVenteDefaut` (paramètres) |
| N_Expedition, N_Condition | Valeurs par défaut Sage |
| LI_No | Attribué par Sage |

### 4.5 Seconde passe (compte payeur)

Un client dont le CT_NumPayeur désigne un autre client qui n'existe pas encore est **mis de côté**.
À la fin de l'onglet, il est retenté une fois : le payeur a pu être créé plus bas dans le fichier.
S'il est toujours absent, la ligne est rejetée (« Compte payeur … inexistant dans Sage »).

### 4.6 Lieu de livraison principal

À la création d'un client, **Sage crée automatiquement un lieu de livraison principal** à partir de l'adresse de la fiche (comportement de `WriteDefault()`).
Pour ne pas créer de doublon, une ligne de l'onglet lieux avec LI_Principal = 1 :

1. cherche un lieu du client portant le même LI_Intitule ;
2. sinon reprend le lieu principal **créé par Sage avec le client**, reconnu à son intitulé (celui du client), et le met à jour. Un autre lieu principal (déjà importé, peut-être utilisé par des documents) n'est jamais renommé ni réécrit (07/12/2026) ;
3. sinon crée le lieu.

Le lieu est ensuite déclaré comme lieu principal du client. Si Sage refuse cette désignation, le lieu reste enregistré, le client est relu, et la ligne est rejetée avec « Lieu enregistré, mais désignation comme lieu principal refusée par Sage (…) ».

### 4.7 Une erreur n'arrête pas l'import

Chaque ligne est traitée isolément. Une erreur (format ou refus de Sage) rejette **la ligne**, avec le message dans la colonne REMARQUE, et le traitement continue.
Les lignes qui dépendent d'une ligne rejetée sont rejetées à leur tour (ex. contacts d'un client non créé : « Client … inexistant dans Sage »).

---

## 5. Correspondance des champs par onglet

Légende : **Écrit** = envoyé à Sage · **Défaut** = valeur par défaut Sage · **Non importé** = contrôlé mais pas écrit.

### 5.0 F_FAMILLE_CLIENTS → `IBOFamille3` (Gescom.FactoryFamille, type Détail)

| Colonne | Format | Propriété Objets Métiers | Traitement |
| --- | --- | --- | --- |
| FA_CodeFamille | texte 10, obligatoire, majuscules | FA_CodeFamille | Clé ; écrit à la création |
| FA_Type | 0 | FA_Type | FamilleTypeDetail, à la création |
| FA_Intitule | texte 69, obligatoire | FA_Intitule | Écrit |

Les familles clients sont rangées dans la même table que les familles d'articles (F_FAMILLE), comme le prévoit le dictionnaire ; le suivi de stock n'est pas envoyé (valeur par défaut Sage). Un code présent dans les deux onglets désigne la même fiche Sage : c'est le cas de **INTERCO** dans les fichiers reçus le 20/09/2026. Chaque code est aussi ajouté à la liste de la statistique client « Famille client » (intitulé fixé dans le code, `Config/IntitulesSage.cs`), si elle existe dans Sage. Le client est rattaché à sa famille par la colonne facultative FA_CodeFamille de l'onglet clients (§ 5.3).

Si la statistique « Famille client » est absente de Sage, les familles sont tout de même créées, mais l'onglet porte un avertissement (journal, interface, remarque « ATTENTION : … » sur chaque ligne du fichier retour ; les lignes restent OK) : un « OK » ne doit pas masquer que les familles ne pourront être attribuées à aucun client (cas constaté sur la base de test le 30/11/2026).

### 5.1 F_FAMILLE_ARTICLES → `IBOFamille3` (Gescom.FactoryFamille, type Détail)

| Colonne | Format | Propriété Objets Métiers | Traitement |
| --- | --- | --- | --- |
| FA_CodeFamille | texte 10, obligatoire, majuscules | FA_CodeFamille | Clé ; écrit à la création |
| FA_Type | 0 | FA_Type | FamilleTypeDetail, à la création |
| FA_Intitule | texte 69, obligatoire | FA_Intitule | Écrit |
| FA_SuiviStock | 0 | FA_SuiviStock | SuiviStockTypeAucun, à la création |

### 5.2 F_ARTICLE → `IBOArticle3` (Gescom.FactoryArticle)

| Colonne | Format | Propriété Objets Métiers | Traitement |
| --- | --- | --- | --- |
| AR_Ref | texte 18, obligatoire, majuscules | AR_Ref | Clé ; écrit à la création |
| AR_Design | texte 69, obligatoire | AR_Design | Écrit |
| FA_CodeFamille | texte 10, obligatoire, majuscules | Famille | La famille doit exister |
| AR_UniteVen | 1 | — | Défaut |
| AR_PrixVen | décimal | AR_PrixVen | Écrit si renseigné |
| AR_PrixTTC | 0 ou 1 | AR_PrixTTC | 1 = prix TTC |
| AR_SuiviStock | 0 | AR_SuiviStock | Aucun, à la création ; jamais modifié ensuite |
| AR_Langue1, AR_Langue2 | texte 69 | AR_Langue1, AR_Langue2 | Écrit |
| AR_Nature | 2 | — | Défaut |
| AR_CodeTaxe | texte 5, majuscules | Paramétrage comptable vente : Taxe(1) | Le code doit exister dans Sage |
| AR_TauxTaxe | décimal | — | Non importé (le taux est porté par le code taxe) |
| AR_CompteComptableVente | texte 13 | Paramétrage comptable vente : CompteG | Le compte doit exister ; vide → défaut |

Le compte et le code taxe sont écrits sur la ligne **« Vente France »** du paramétrage comptable de vente de l'article (paramètre `CategorieComptaVente`, « Vente France » par défaut). La ligne est créée si l'article ne l'a pas ; les autres lignes (Vente CEE, Vente Export…) ne sont jamais modifiées.
Le compte de vente, le code taxe et la catégorie sont contrôlés **avant** d'écrire l'article (depuis le 07/12/2026) : si l'un manque dans Sage, la ligne est rejetée et rien n'est écrit (« Compte de vente … inexistant dans Sage. », « Code taxe … inexistant dans Sage… », « Catégorie comptable de vente « … » inexistante dans Sage… »).
Si Sage refuse ensuite l'écriture du paramétrage, l'article reste enregistré et la ligne est rejetée avec « Article enregistré, mais paramétrage comptable en erreur : … ».

> Écart avec le dictionnaire du 16/11 : AR_CodeTaxe y est déclaré numérique, alors qu'un code taxe Sage est un texte (« V20 »). Le connecteur le traite comme un texte.

### 5.3 F_COMPTETCLIENTS → `IBOClient3` (Compta.FactoryClient)

| Colonne | Format | Propriété Objets Métiers | Traitement |
| --- | --- | --- | --- |
| CT_Num | texte 17, obligatoire, majuscules | CT_Num | Clé ; refusé s'il appartient à un autre type de tiers |
| CT_Intitule | texte 69, obligatoire | CT_Intitule | Écrit |
| CT_Type | 0 | — | Implicite (client) |
| CG_NumPrinc | texte 13, obligatoire, majuscules | CompteGPrinc | Le compte collectif doit exister |
| CT_Classement | texte 17 | CT_Classement | Écrit |
| CT_Contact | texte 35 | CT_Contact | Écrit |
| CT_Adresse | texte 35 | Adresse.Adresse | Écrit |
| CT_Complement | texte 35 | Adresse.Complement | Écrit |
| CT_CodePostal | texte 9 | Adresse.CodePostal | Écrit |
| CT_Ville | texte 35 | Adresse.Ville | Écrit |
| CT_CodeRegion | texte 25 | Adresse.CodeRegion | Écrit |
| CT_Pays | texte 35 | Adresse.Pays | Doit correspondre à un intitulé de la table des pays Sage (majuscules indifférentes) |
| CT_Identifiant | texte 25 | CT_Identifiant | Écrit (n° TVA intracommunautaire) |
| CT_Siret | texte 14 | CT_Siret | Écrit |
| CT_InformationLibre01 | texte 21 | InfoLibre[« ID FLOWORK »] | ID Flowork ; jamais effacé si vide |
| CT_InformationLibre02 à 04 | texte 21 | InfoLibre[« Information Libre 02 » à « 04 »] | Écrites si renseignées (vide = valeur Sage conservée). Information libre refusée ou absente de Sage : client importé, remarque sur la ligne |
| CT_Telephone | texte 21 | Telecom.Telephone | Écrit |
| CT_EMail | texte 69 | Telecom.EMail | Écrit |
| CT_DateMAJ | date | — | Non importé ; dans le retour = date du traitement |
| CT_FEAssujetti, CT_FEAutreIdentifType, CT_FEEntiteType, CT_FEEmission | entiers | CT_FEAssujetti, CT_FEAutreIdentifType, CT_FEEntiteType, CT_FEEmission | Écrits tels quels s'ils sont renseignés (réunion du 01/12/2026 ; Florence Doré les fiabilise avec Sage Data Clean Control). Refus de Sage : client importé, remarque sur la ligne |
| CT_FEDateSynchro | date | — | Non écrit : propriété en lecture seule dans les Objets Métiers, c'est Sage qui la date |
| CT_NumPayeur | texte 17, majuscules | TiersPayeur | Si différent de CT_Num : le payeur doit exister (seconde passe) |
| FA_CodeFamille | texte 10, majuscules, **facultative** (ajout du 26/11/2026, dernière colonne) | CT_Stat(n) — statistique client « Famille client » | La famille doit exister (onglet F_FAMILLE_CLIENTS) et la statistique être créée dans Sage (Paramètres société > Tiers > Statistiques) ; vide = statistique effacée ; colonne absente = fiche inchangée |
| N_CatTarif | 1, 2 ou 3, **facultative** (ajout du 01/12/2026, dernière colonne), obligatoire si la colonne est présente | CategorieCompta | 1 France, 2 CEE, 3 Export = rang de la **catégorie comptable de vente** dans Sage, celle qui détermine la TVA des documents (nommée « catégorie tarifaire » dans le dictionnaire). Catégorie absente de Sage : client rejeté |

L'ID Flowork, la catégorie comptable, les infos libres 02 à 04 et les champs de facture électronique sont écrits **après** la création du client, comme l'ID Flowork dans le Synchroniseur Altaïs.

### 5.4 F_CONTACT CLIENT → `IBOTiersContact3` (client.FactoryTiersContact)

| Colonne | Format | Propriété Objets Métiers | Traitement |
| --- | --- | --- | --- |
| CT_Num | texte 17, obligatoire, majuscules | (client parent) | Le client doit exister |
| CT_Nom | texte 35, obligatoire | Nom | Clé |
| CT_Prenom | texte 35 | Prenom | Clé |
| N_Service | 1 à 3, obligatoire | ServiceContact | Rang dans la liste des services contact Sage |
| CT_Fonction | texte 35 | Fonction | Écrit |
| CT_Telephone | texte 21 | Telecom.Telephone | Écrit |
| CT_TelPortable | texte 21 | Telecom.Portable | Écrit |
| CT_EMail | texte 69 | Telecom.EMail | Écrit |
| CT_Civilite | 0 à 2 | Civilite | 0 M., 1 Mme, 2 Mlle ; écrit si renseigné |
| N_Contact | 1 à 3, obligatoire | TypeContact | Rang dans la liste des types de contact Sage |
| CT_No | entier | — | Non importé ; dans le retour = numéro Sage du contact, lu en SQL |

La recherche d'un contact existant compare nom et prénom sans tenir compte des majuscules.

### 5.5 Client Lieu Livraison → `IBOClientLivraison3` (client.FactoryClientLivraison)

| Colonne | Format | Propriété Objets Métiers | Traitement |
| --- | --- | --- | --- |
| LI_No | entier | — | Non importé ; dans le retour = numéro Sage du lieu, lu en SQL (à reprendre par Flowork dans F_DOCENTETE) |
| CT_Num | texte 17, obligatoire, majuscules | (client parent) | Le client doit exister |
| LI_Intitule | texte 69, obligatoire | LI_Intitule | Clé |
| LI_Adresse … LI_Pays | textes | Adresse.* | Écrits |
| LI_Contact | texte 35 | LI_Contact | Écrit |
| N_Expedition, N_Condition | entiers | — | Défaut Sage |
| LI_Principal | 0 ou 1 | client.LivraisonPrincipal | 1 = lieu principal (voir § 4.6) |
| LI_Telephone, LI_Telecopie, LI_EMail | textes | Telecom.* | Écrits |
| LI_Commentaire | texte 69 | LI_Commentaire | Écrit (vide = commentaire effacé). Noté à tort « non exposé par les Objets Métiers » jusqu'au 01/12/2026 : la propriété existe sur IBOClientLivraison3 |

### 5.6 F_DOCENTETE + F_DOC_LIGNES VENTES → bon de livraison ou facture `IBODocumentVente3` (processus `IPMDocument`)

Règles (dictionnaire corrigé le 26/11/2026 puis le 01/12/2026, réponses Altaïs à Flowork, réunion du 01/12/2026) :

- **DO_Type = 3** → **bon de livraison** (`DocumentTypeVenteLivraison`) ; **DO_Type = 6** → **facture** (`DocumentTypeVenteFacture`). **Jamais 7** (facture comptabilisée : c'est Sage qui comptabilise). Le statut vient de **DO_Statut** : 0 Saisi, 1 Confirmé, 2 À facturer (BL) / À comptabiliser (facture) ; vide = 2.
- **Un document = une entête + toutes ses lignes** (même DO_Piece), créé d'un bloc par `Gescom.CreateProcess_Document(type)` : si Sage refuse une ligne, rien n'est écrit. Sinon le document entier est **rejeté** : son entête et toutes ses lignes portent le motif.
- **DO_Piece** = numéro Flowork, conservé dans Sage. **Anti-doublon** : statut `DEJA IMPORTE` (avertissement, pas un rejet ; badge orange « Déjà importé » dans l'interface, hors compteur Erreurs) si le document existe déjà au même type (`FactoryDocumentVente.ExistPiece`) ou si le numéro est déjà connu de Sage en SQL (tout document de vente, ou `DL_PieceBL` d'une facture : BL déjà transformé). Un document existant n'est **jamais réimporté ni modifié** : une correction se fait à la main dans Sage.
- Contrôles avant écriture : format (32 + 13 colonnes du dictionnaire ; valeur trop longue = rejet, jamais tronquée), puis regroupement (entête en double, entête sans ligne, ligne sans entête, CT_Num ou DO_Type de la ligne différent de l'entête), puis existence dans Sage (client, payeur, articles, lieu, contact, périodicité). Une information facultative absente ne bloque pas le document.

| Colonne (F_DOCENTETE) | Traitement |
| --- | --- |
| DO_Domaine / DO_Type / DO_Statut | 0 / 3 ou 6 / 0, 1, 2 ou vide (= 2) |
| DO_Piece, DO_Date, DO_Tiers | Obligatoires ; DO_Piece et DO_Tiers en majuscules |
| DO_Ref | `DO_Ref` (n° de devis / dossier) |
| DO_Period | Périodicité d'indice 1 ou 2 de la liste Sage (`Periodicite`) ; 2 exige DO_DebutPeriod et DO_FinPeriod |
| DO_Devise | 0 seulement : le BL est créé **sans devise** (euro). La devise recopiée de la fiche client est retirée (anciennes fiches en franc français, devise n° 1 de FLORENCE_DORE, constaté le 30/11/2026 sur CELINE, LVMH, Crédit Agricole), avec la remarque « Devise … de la fiche client ignorée … Fiche client à corriger dans Sage ». Le cours (DO_Cours, 6,55957 pour le franc) est remis à 0 avec la devise : sans cela Sage refuse le document (« Erreur de cohérence … Entête de document », v10 du 30/11/2026). Si Sage refuse encore, le message demande de mettre Devise = « Aucune » sur la fiche client |
| LI_No | Vide → lieu principal du client ; renseigné → lieu de ce client (intitulé lu en SQL, LI_No n'étant pas exposé) |
| CT_NumPayeur | `TiersPayeur` s'il diffère du client ; doit exister |
| DO_Coord01…04 | `DO_Coord(1…4)` : PO, centre de coût, événement, réservé. 25 caractères maximum dans Sage : une valeur plus longue n'est pas tronquée, le document est rejeté avec le motif « DO_Coord0n : N caractères pour 25 maximum dans Sage (valeur non tronquée, à raccourcir dans Flowork) » (un document importé ne pouvant plus être complété par un réimport) |
| DO_DebutPeriod / DO_FinPeriod | **Non exposés par les Objets Métiers V12 installés** : écrits par nom (IDispatch) si la version installée les expose, sinon remarque « Dates de période non écrites » (jamais d'écriture SQL ; point à trancher par Altaïs, voir § 11.3) |
| DO_InformationLibre01…04 | Informations libres de document dont les intitulés sont paramétrés (« Donneur Ordre 1 », « Donneur Ordre 2 », « Email Donneur Ordre », « DO Info libre 04 ») ; 69 caractères (réunion du 01/12/2026) |
| DO_Contact | Doit être un contact du client (nom, ou « nom prénom ») |
| DO_DateLivrRealisee | `DO_DateLivrRealisee` |
| DO_Heure, DO_PieceOrig, DO_EStatut, DO_TotalHT, DO_DocType, DO_TotalHTNet, DO_TotalTTC, DO_NetAPayer, DO_MontantRegle | **Colonnes de retour** : ignorées à l'aller ; DO_Heure et les totaux sont remplis dans le fichier retour |

| Colonne (F_DOC_LIGNES VENTES) | Traitement |
| --- | --- |
| DO_Domaine / DO_Type / CT_Num / DO_Piece | Identiques à l'entête |
| AR_Ref | Article existant ; ligne ajoutée par `AddArticle(article, DL_Qte)` |
| DL_Design / DL_PrixUnitaire | Écrits s'ils sont renseignés (sinon valeurs de l'article) |
| DL_Qte | Obligatoire, non nulle |
| DL_Remise01REM_Valeur / _Type | Remise 1 de la ligne écrite par ses champs `REM_Type` (0 montant, 1 pourcentage, 2 unité) et `REM_Valeur`, puis relue : si Sage ne garde pas le type ou la valeur, le document est rejeté. Le texte (`FromString`) n'est plus utilisé seul : « 15 » y est lu comme 15 % (remise en montant transformée en pourcentage, constaté le 30/11/2026 sur FC06900326) |
| DL_Taxe1 / DL_TypeTaux1 / DL_TypeTaxe1 | La TVA est **déterminée par Sage** (catégorie comptable du client × paramétrage comptable de l'article ou de sa famille) : 20 %, 0 % (export, intracommunautaire) ou tout autre taux paramétré ; le connecteur n'impose aucun taux. DL_Taxe1 renseigné doit correspondre au taux appliqué par Sage (aucune taxe = 0 %), sinon le document est rejeté avec le motif « TVA à X % attendue (DL_Taxe1), mais Sage applique … : vérifier la catégorie comptable du client et le paramétrage comptable de l'article ». Article sans TVA : remarque « sans TVA pour ce client (0 %, selon Sage) ». DL_TypeTaxe1 différent du type de la taxe Sage : remarque, pas de rejet |

Fichier retour : `LI_No` réellement porté par le document (lu en SQL), `DO_Heure`, `DO_TotalHT`, `DO_TotalHTNet`, `DO_TotalTTC`, `DO_NetAPayer` ; REMARQUE « BL créé au statut « À facturer » » ou « Facture créée au statut « À comptabiliser » » (selon DO_Type et DO_Statut), suivie des éventuelles remarques.

---

## 6. Fichier retour

- Emplacement : `DossierSortie\<nom du fichier>_RETOUR_<aaaaMMjj_HHmmss>.xlsx` (copie conservée dans `DossierHistorique\Retours`).
- Simulation : `<nom du fichier>_SIMULATION_<aaaaMMjj_HHmmss>.xlsx`, **uniquement** dans `DossierHistorique\Retours` (rien dans Sortie).
- Depuis l'interface, vue **Exports** : l'icône dossier de la carte « Factures et factures comptabilisées » ouvre le dossier d'export ; la liste « Exécutions récentes » permet d'ouvrir chaque retour (icône Excel) ou de le supprimer de l'historique.
- Contenu : **le classeur reçu, inchangé**, avec deux colonnes ajoutées à la fin de chaque onglet traité :
  - **STATUT** : `OK`, `REJET` ou, pour les documents de vente seulement, `DEJA IMPORTE` (document déjà présent dans Sage : ni créé ni modifié ; ce n'est pas une erreur, il ne compte pas dans les rejets et ne rend pas le traitement « avec rejets ») ;
  - **REMARQUE** : vide si OK, sinon la ou les raisons du rejet (pour `DEJA IMPORTE` : « Déjà importé : … »).
- Onglet clients : CT_DateMAJ est rempli avec la date et l'heure du traitement pour les lignes OK.
- Onglets lieux de livraison et contacts : LI_No et CT_No sont remplis avec les numéros attribués par Sage pour les lignes OK, lus en SQL après l'import de l'onglet (une requête par onglet, rapprochement CT_Num + LI_Intitule, ou CT_Num + CT_Nom + CT_Prenom).
- Onglet rejeté en entier (en-têtes non conformes) : la cellule d'en-tête STATUT contient « REJET : en-têtes non conformes… » suivi de la liste attendue.
- En simulation, les lignes valides portent `OK` / « Simulation : ligne valide ».

Flowork rapproche ses clients grâce à CT_InformationLibre01 (ID Flowork) et ses articles grâce à AR_Ref.

### 6.1 Export des factures (6) et factures comptabilisées (7)

- **Quoi** : factures de vente **DO_Type 6** (facture) et **DO_Type 7** (facture comptabilisée), avoirs compris (DO_Provenance 1 ou 2), lues en **SQL lecture seule** (les Objets Métiers n'exposent pas DO_EStatut pour les ventes).
- **Période** : toutes les factures dont la **date (DO_Date) est dans les 90 derniers jours** (paramètre `JoursExportFactures`, modifiable dans les Paramètres), **renvoyées en entier à chaque export**, qu'elles aient déjà été envoyées ou non (réunion du 01/12/2026) : Flowork reçoit toujours l'état à jour (statut de facture électronique, montant réglé, passage de 6 à 7). Dans la vue Exports, la période est un intervalle **Du / Au** (date de facture, bornes incluses), pré-rempli avec les 90 derniers jours ; on peut le modifier pour un export manuel ponctuel (l'export automatique utilise toujours les 90 derniers jours).
- **Fichier** : `DossierSortie\<PRÉFIXE>_EXPORT_FACTURES_<aaaaMMjj_HHmmss>.xlsx`, préfixe tiré du nom du client (`FLORENCE_DORE` par défaut, § 8) (copie dans `DossierHistorique\Retours`), même structure que l'aller : onglet `F_DOCENTETE` (32 colonnes, DO_Piece = n° de facture Sage, DO_EStatut, totaux, montant réglé…) et onglet `F_DOC_LIGNES VENTES` (13 colonnes). **Exactement les colonnes de l'import, sans colonne ajoutée** (décision du 01/12/2026 : `DO_DateEcheance` et `DL_PieceBL`, ajoutées au départ, ont été retirées ; le lien entre la facture Sage et le document Flowork se fait par `DO_Ref`). La colonne DO_Type porte 6 ou 7. L'échéance (plus proche échéance non réglée, F_DOCREGL) reste lue pour le détail de l'historique. Une colonne absente de la base (selon la version de Sage) est exportée vide.
- **Formats** : une date vide de Sage (stockée au 01/01/1753, affichée 31/12/1752) est exportée **vide** (ex. DO_DebutPeriod / DO_FinPeriod) ; DO_Heure, stockée « 000HHMMSS » par Sage, est exportée « HH:mm:ss », comme dans le fichier retour de l'import (corrigé après le premier export réel du 30/11/2026, facture FA202611004).
- **Plus d'incrémental** (jusqu'au 01/12/2026, une facture n'était renvoyée que si sa signature changeait) : `DossierHistorique\Etat\export_factures.json` ne garde plus que l'heure du dernier export (non effacé par « Vider l'historique »).
- **Quand** : bouton **Générer l'export** (vue Exports), ou `FlorenceDore.Connecteur.exe --export-factures`. La console garde sa logique d'export automatique (`ExportToutesLesHeures` / `ExportHeure`), mais l'automatisation n'est plus réglée dans l'interface : la tâche planifiée et sa fréquence seront définies dans une étape ultérieure.
- Aucune facture sur la période : aucun fichier, l'historique note « Aucune facture du … à aujourd'hui (90 derniers jours) dans Sage ».
- Historique : chaque facture envoyée est listée avec la remarque « Facture (6) » ou « Facture comptabilisée (7) » (« — avoir » le cas échéant).

---

## 7. Messages de rejet

| Message | Cause | Action |
| --- | --- | --- |
| `<champ> obligatoire` | Cellule obligatoire vide | Compléter dans Flowork |
| `<champ> : N caractères pour M maximum dans Sage (valeur non tronquée, à raccourcir dans Flowork)` | Valeur trop longue : jamais tronquée, la ligne (ou le document entier) n'est pas importée | Raccourcir dans Flowork, puis renvoyer |
| `<champ> : nombre entier attendu` / `nombre attendu` / `date attendue` | Format incorrect | Corriger la valeur |
| `<champ> : valeur X non autorisée (…)` | Valeur hors liste du dictionnaire | Corriger la valeur |
| `Famille X inexistante dans Sage.` | Article dont la famille n'existe pas | Envoyer la famille, ou corriger le code |
| `Compte de vente X inexistant dans Sage.` / `Code taxe X inexistant dans Sage…` / `Catégorie comptable de vente « … » inexistante dans Sage…` | Contrôlés avant l'écriture de l'article : rien n'est écrit | Créer le compte, la taxe ou la catégorie dans Sage, ou corriger (Paramètres > Règles d'import et d'export pour la correspondance des codes taxe et la catégorie) |
| `Article enregistré, mais paramétrage comptable en erreur : …` | Sage refuse l'écriture du compte ou du code taxe sur l'article | Lire le message de Sage, corriger, puis renvoyer |
| `Famille enregistrée, mais ajout à la statistique client « Famille client » refusé par Sage (…)` | La famille est créée, mais Sage refuse de l'ajouter à la liste de la statistique client | Lire le message de Sage ; ajouter la valeur à la main dans Paramètres société > Tiers > Statistiques si besoin |
| `Ligne n : remise non appliquée comme demandé…` | Sage n'a pas gardé le type ou la valeur de la remise de la ligne n du fichier | Vérifier DL_Remise01REM_Valeur et DL_Remise01REM_Type |
| `Article X : TVA de Sage illisible (…), comptée à 0 %` (remarque) | Les Objets Métiers n'ont pas pu lire la taxe de la ligne | Vérifier la TVA du document dans Sage |
| `Le numéro X est déjà utilisé par un tiers qui n'est pas un client.` | CT_Num pris par un fournisseur, salarié… | Changer de numéro |
| `Compte collectif X inexistant dans Sage.` | CG_NumPrinc inconnu | Créer le compte ou corriger |
| `Pays « X » absent de la table des pays Sage.` | Pays mal orthographié ou « À PRÉCISER » | Utiliser l'intitulé exact de la table des pays Sage |
| `Compte payeur X inexistant dans Sage.` | Payeur absent même après la seconde passe | Envoyer le client payeur |
| `Client X inexistant dans Sage.` | Contact ou lieu d'un client non créé | Corriger le client, puis renvoyer |
| `Lieu enregistré, mais désignation comme lieu principal refusée par Sage (…)` | Le lieu est créé ou mis à jour, mais Sage refuse d'en faire le lieu principal | Lire le message de Sage, corriger, puis renvoyer la ligne |
| `REJET : en-têtes non conformes au dictionnaire…` | Colonne renommée, ajoutée ou déplacée | Revenir au format du dictionnaire |
| `Document X rejeté : …` | Documents de vente : une erreur sur l'entête ou une ligne rejette tout le document | Corriger la ligne citée, renvoyer le document |
| `Déjà importé : …` (STATUT `DEJA IMPORTE`, avertissement) | DO_Piece déjà présent dans Sage (BL, ou BL déjà facturé) | Rien à faire : document ignoré. Ne pas renvoyer ; corriger à la main dans Sage si besoin |
| `Entête absente : …` / `Aucune ligne dans …` | Lignes sans entête, ou entête sans ligne | Envoyer l'entête et ses lignes ensemble |
| `Ligne n : TVA à X % attendue (DL_Taxe1), mais Sage applique …` | Le taux calculé par Sage (catégorie comptable du client × article) diffère de DL_Taxe1 | Revoir la catégorie comptable du client (N_CatTarif) ou le paramétrage comptable de l'article / de sa famille |
| `Catégorie comptable de vente n° X inexistante dans Sage` | N_CatTarif hors des catégories comptables de vente de Sage | Corriger la valeur (1 France, 2 CEE, 3 Export) |
| `DO_Type N différent du type de l'entête` | Une ligne n'a pas le même DO_Type (3 ou 6) que son entête | Aligner l'entête et ses lignes |
| `Information libre de document « … » introuvable dans Sage` | Information libre de document non créée | La créer dans les Paramètres société, ou corriger son intitulé dans les Paramètres |
| `Sage refuse l'ouverture de la base : elle est utilisée en exclusif…` | Sage ou les Paramètres société ouverts sur le serveur | Les fermer, puis relancer |
| `Mot de passe chiffré sur un autre poste (ou modifié à la main)…` | `parametres.json` copié d'un autre poste, ou mot de passe chiffré modifié dans le fichier | Ressaisir le mot de passe dans Paramètres, puis enregistrer |
| `Lecture SQL de Sage impossible (…) : existence des clients et des articles non contrôlée en simulation.` (avertissement, documents de vente) | Connexion SQL impossible pendant une simulation | Vérifier la connexion (Paramètres > **Tester la connexion SQL**) |
| Autre message | Refus de Sage (Objets Métiers) | Lire le message, corriger la donnée |

---

## 8. Configuration (parametres.json)

Les paramètres sont communs à la console et à l'interface, dans un fichier JSON :

- emplacement par défaut : `%ProgramData%\Altais\FlorenceDore\parametres.json` (créé avec les valeurs par défaut au premier lancement) ;
- autre emplacement possible avec la variable d'environnement `FLORENCEDORE_PARAMETRES` (chemin complet du fichier) ;
- modifiable depuis l'interface (vue **Paramètres**), qui propose aussi **Tester la connexion** ;
- un fichier enregistré avec BOM UTF-8 (Bloc-notes) est accepté.

| Clé | Obligatoire | Exemple | Rôle |
| --- | --- | --- | --- |
| SageFichierMae | Oui | `C:\Sage\FLORENCE_DORE_TEST.mae` | Base comptable |
| SageFichierGcm | Oui | `C:\Sage\FLORENCE_DORE_TEST.gcm` | Base commerciale |
| SageUtilisateur | Oui | `<Administrateur>` | Utilisateur Sage |
| SageMotDePasseChiffre | Non | | Mot de passe Sage, **chiffré** (Windows DPAPI, propre au poste) : le saisir depuis l'interface |
| Production | Oui | `false` | Indicateur enregistré dans l'historique (base de production). Non affiché par l'interface WinForms |
| DossierEntree | Oui | `C:\Echanges\Flowork\Entree` | Dépôt Flowork |
| DossierSortie | Oui | `C:\Echanges\Flowork\Sortie` | Fichiers retour et exports des factures |
| DossierTraite | Oui | `C:\Echanges\Flowork\Traite` | Archives des fichiers importés |
| DossierLogs | Oui | `C:\Echanges\Flowork\Logs` | Journaux |
| DossierHistorique | Oui | `C:\Echanges\Flowork\Historique` | Historique des traitements + copies des fichiers retour |
| NomFichier | Oui | `FLORENCE_DORE_IMPORT_SAGE.xlsx` | Nom fixe du classeur |
| CompteVenteDefaut | Oui | `70710000` | Compte de vente par défaut |
| CategorieComptaVente | Non | `Vente France` | Ligne du paramétrage comptable de vente des articles qui reçoit le compte et le code taxe ; vide = `Vente France` |
| SqlServeur / SqlBase | Non | (vides) | Lecture SQL de Sage (lecture seule) pour LI_No et CT_No. Vides = déduits du fichier .gcm (ligne `ServeurSQL=` et nom du fichier, ex. `RAPX01125\SAGE100` / `FLORENCE_DORE`) ; à saisir seulement si le .gcm ne les donne pas |
| SqlUtilisateur / SqlMotDePasseChiffre | Non | (vide) | Vide = authentification Windows du compte qui lance le connecteur ; sinon compte SQL en lecture seule, mot de passe chiffré (DPAPI) |
| AutomatisationDesactivee | Non | `false` | `true` = la console lancée par le Planificateur ne fait rien. **Plus réglée dans l'interface** depuis le 01/12/2026 (tâche planifiée à définir dans une étape ultérieure) ; modifiable dans le fichier |
| IntervalleImportMinutes | Non | `15` | Fréquence prévue de l'import automatique (information ; plus affichée dans l'interface) |
| ExportAutomatique / ExportToutesLesHeures / ExportHeure | — | `true` / `0` / `18:00` | Export automatique des factures par la console : toutes les N heures si ExportToutesLesHeures > 0, sinon une fois par jour à partir de ExportHeure. Plus réglés dans l'interface |
| JoursExportFactures | Non | `90` | Période d'export des factures en jours (§ 6.1), de 1 à 3650 ; 0, absent ou hors limites = 90. Modifiable dans les Paramètres (valeur hors limites refusée à l'enregistrement) |
| NomClient | Non | `Florence Doré` | Nom du client affiché (fenêtre, barre latérale, messages, guide) ; donne aussi le préfixe des noms de fichiers (`FLORENCE_DORE` : majuscules, sans accents, `_` entre les mots). Vide = Florence Doré |
| NomErp | Non | `Flowork` | Nom de l'ERP, repris tel quel dans toutes les phrases (« fichier Flowork », « renvoyés à Flowork ») : à écrire sans article. Vide = Flowork |
| InfoLibreIdErp | Non | `ID FLOWORK` | Information libre client Sage qui reçoit CT_InformationLibre01 (identifiant du client dans l'ERP) ; vide = ID FLOWORK |

**Client et ERP** (carte du même nom dans les Paramètres, depuis le 08/12/2026) : les trois dernières clés ci-dessus. Les textes de l'interface, des messages du moteur et du guide citent ces noms par des repères remplacés à l'affichage (`Config/Appellations.cs`) : `{Client}`, `{CLIENT}`, `{de Client}` (« d'… » devant une voyelle), `{ERP}`, `{ID ERP}` et `{PREFIXE}`. Dans le code : `Appellations.Texte("Importez le fichier {ERP} …")`, avant tout `string.Format`. Les noms en vigueur sont ceux du dernier `parametres.json` lu ou enregistré ; l'interface se reconstruit à l'enregistrement. Les noms techniques (solution, exécutables, dossier `%ProgramData%\Altais\FlorenceDore`, variable `FLORENCEDORE_PARAMETRES`) ne changent pas.

Le mot de passe est chiffré pour la machine : un fichier copié sur un autre poste demande de ressaisir le mot de passe (message « Mot de passe chiffré sur un autre poste… »).
Dans les Paramètres, les champs de mot de passe ne sont jamais préremplis (le mot de passe n'est pas déchiffré dans l'interface) : « •••••••• (enregistré, inchangé si vide) » signale un mot de passe enregistré. Laissé vide, il est conservé ; une saisie le remplace.

**Fichier illisible** (JSON abîmé ou mal modifié à la main) : l'interface s'ouvre avec les valeurs par défaut et le signale au démarrage. À l'enregistrement, elle demande confirmation et garde une copie de l'ancien fichier (`parametres.json.illisible`). La console s'arrête avec le code 2.
Utiliser la **base de test** tant que la recette n'est pas validée.

---

## 9. Installation et lancement

### 9.1 Prérequis

- Windows avec Sage 100c v12 et les Objets Métiers installés (serveur Sage de Florence Doré).
- Runtime **.NET 10 Desktop, x86** (`windowsdesktop-runtime-10.x-win-x86`).
- Informations libres créées **à l'identique** (intitulés fixés dans le code, `Config/IntitulesSage.cs`, sauf celle de l'identifiant : clé `InfoLibreIdErp`, carte **Client et ERP**) : clients « ID FLOWORK », « Information Libre 02 », « 03 », « 04 » ; documents « Donneur Ordre 1 », « Donneur Ordre 2 », « Email Donneur Ordre », « DO Info libre 04 » ; statistique client « Famille client », sur la base de test et sur la base de production. Ces intitulés ne se règlent plus dans l'interface ni dans `parametres.json` (03/12/2026), sauf « ID FLOWORK » (08/12/2026).
- Dossiers d'échange créés et accessibles en écriture.

### 9.2 Compilation

1. Ouvrir `FlorenceDore.Connecteur.sln` dans Visual Studio 2022 ou plus récent (SDK .NET 10).
2. Référence Objets Métiers : `FlorenceDore.Connecteur.Core\lib\Interop.Objets100cLib.dll`. Pour la régénérer (autre version de Sage) :
   `TlbImp.exe "C:\Program Files (x86)\Common Files\Sage\Objets métiers\objets100c.dll" /out:Interop.Objets100cLib.dll /namespace:Objets100cLib /machine:X86`
   (TlbImp : `C:\Program Files (x86)\Microsoft SDKs\Windows\v10.0A\bin\NETFX 4.8 Tools\`).
3. Compiler en **x86** (les Objets Métiers sont un composant COM 32 bits). Les trois projets ciblent `net10.0-windows` en x86.
4. Projet de démarrage : `FlorenceDore.Connecteur.App` (interface). La console se trouve dans `FlorenceDore.Connecteur\bin\…\net10.0-windows\`.

### 9.3 Lancement

```
FlorenceDore.Connecteur.exe                     import réel, puis export des factures s'il est dû
FlorenceDore.Connecteur.exe --simulation        contrôles + fichier retour, rien n'est écrit dans Sage
FlorenceDore.Connecteur.exe --export-factures   export des factures 6 et 7 des 90 derniers jours, tout de suite
```

`--simulation` et `--export-factures` ne se combinent pas (code 2) : l'export n'a pas de simulation et déposerait un vrai fichier pour Flowork.

| Code de sortie | Signification |
| --- | --- |
| 0 | Traitement terminé, ou aucun fichier à traiter |
| 1 | Erreur bloquante (ex. ouverture de Sage impossible) ou erreur inattendue (« ERREUR : … » sur la sortie d'erreur) : voir le journal |
| 2 | Configuration invalide |

Messages de la console (`FlorenceDore.Connecteur/Program.cs`) :

| Message | Code |
| --- | --- |
| « --simulation et --export-factures ne se combinent pas : l'export dépose toujours un vrai fichier dans le dossier d'export. » (sortie d'erreur) | 2 |
| « Paramètres illisibles (<fichier>) : … » (sortie d'erreur) | 2 |
| « Paramètres à compléter dans <fichier> : … » (sortie d'erreur, liste des paramètres manquants) | 2 |
| « Automatisation désactivée dans les paramètres : aucun import lancé. » (`AutomatisationDesactivee` à `true`, sans `--simulation`) | 0 |
| « Aucun fichier à traiter : <chemin> » (le fichier d'entrée n'est pas dans le dossier d'entrée) ; l'export dû est quand même lancé | 0 |
| Message de l'export des factures (nombre de factures, ou erreur) | 0 ou 1 |
| « ERREUR : … » sans heure devant : erreur imprévue, le plus souvent dossier des journaux impossible à créer ou en lecture seule | 1 |

- Le code 1 couvre aussi un export des factures en échec. Avec `--export-factures`, une lecture SQL non configurée
  donne le code 1 ; sans option, l'export automatique n'est simplement pas lancé (`ExportFactures.EstDu`).
- La console recopie chaque ligne du journal, précédée de l'heure. Une ligne « ERREUR : historique non enregistré : … »
  ne change pas le code de sortie ; un export en échec écrit « ERREUR export des factures : … ».
- **Export automatique** (sans option, hors simulation) : il n'est lancé que si `ExportAutomatique` est vrai,
  l'automatisation active et la lecture SQL configurée. Il est dû toutes les `ExportToutesLesHeures` heures depuis le
  dernier export, ou, si ce paramètre vaut 0, au premier passage de la console après `ExportHeure` (18:00) quand aucun
  export n'a eu lieu depuis cette heure. Tout export réussi, manuel compris, compte : un export lancé de la vue Exports
  après 18:00 tient lieu d'export du jour. Il porte sur les `JoursExportFactures` derniers jours, sans date de fin, et
  apparaît dans l'historique avec la mention « automatique » ; `--export-factures` est enregistré comme un export
  manuel (sans mention) et se lance même si `AutomatisationDesactivee` vaut `true`.

**Automatisation** : dans le Planificateur de tâches Windows, créer une tâche qui lance `FlorenceDore.Connecteur.exe` toutes les `IntervalleImportMinutes` minutes, avec un compte qui a accès à Sage et aux dossiers d'échange, « exécuter même si l'utilisateur n'est pas connecté ». L'interface n'a pas besoin d'être ouverte ; les traitements automatiques apparaissent dans son historique (mention « automatique » sous le nom du fichier). **Réunion du 01/12/2026 : la tâche planifiée n'est pas mise en place pour l'instant** ; sa fréquence et son organisation seront définies dans une étape ultérieure, après validation du fonctionnement manuel. La carte Automatisation a été retirée des Paramètres ; pour suspendre la console, mettre `AutomatisationDesactivee` à `true` dans le fichier de paramètres.

### 9.4 Interface graphique

`FlorenceDore.Connecteur.App.exe` — WinForms .NET 10, structure et composants repris à l'identique de Plastem Import
(sidebar, cartes d'import, exécutions récentes, panneau de détail, thème clair / sombre / système).
Fenêtre 1240 × 840 (minimum 1080 × 720) ; seule la couleur de marque (`Brand`) prend le magenta Altaïs.

| Zone | Contenu |
| --- | --- |
| Sidebar | Pastille « FLORENCE DORÉ — Connecteur Sage V12 », navigation **Imports / Exports / Paramètres / Guide**, version et logo Altaïs en bas |
| En-tête | Titre de la vue suivi de la mention **« Altaïs – Tout pour la gestion »** (toutes les vues), sous-titre ; à droite, lien « Aide sur cette page » (Imports, Exports, Paramètres : ouvre le chapitre du guide de la vue ; désactivé pendant un import) ou bouton « Version imprimable » (vue Guide) |
| Imports | Cartes dans l'ordre imposé : **Import complet**, Familles clients, Comptes clients, Contacts, Lieux de livraison, Familles articles, Articles, Documents de vente (entêtes et lignes : bons de livraison type 3 et factures type 6). **Lancer l'import** ouvre le choix du fichier sur le dossier d'entrée. 2 lignes de 4 cartes, l'import complet sur fond violet clair. Puis « Exécutions récentes » : recherche (à côté de « Vider l'historique »), ouvrir le détail, exporter les lignes en CSV, supprimer, vider l'historique |
| Détail d'exécution | Ouvert automatiquement à la fin d'un import : tuiles Lignes / Créées / Mises à jour / Erreurs (filtres), recherche, choix des colonnes (selon l'onglet ; pour l'import complet : onglet, clé, libellé), pagination (autant de lignes entières par page que la hauteur de la fenêtre en affiche, ex. 18 en plein écran 1080p ; recalculé si la fenêtre change de taille), export CSV, détail d'erreur ; colonnes manquantes / inconnues si les en-têtes sont rejetés. **Double-clic sur une ligne créée ou mise à jour** (hors simulation ; sur une ligne en erreur ou déjà importée, le premier clic ouvre déjà son détail) : l'ouvre dans Sage Gestion commerciale avec `GecoMaes.exe "<base .gcm>" -cmd="…"` — document de vente : `Document.Show(Type=BonLivraisonClient|FactureClient,Piece='…')` (type 3 ou 6) ; client, contact ou lieu de livraison : fiche du client, `Tiers.Show(Tiers='<CT_Num>')` ; article : `Article.Show(Article='<AR_Ref>')`. Familles : pas de double-clic (Sage ne publie aucune commande pour elles). Commandes tirées du manuel Sage « Programmes externes » (fonctions publiées de la Gestion commerciale). Seuls les codes faits de lettres, chiffres et `- _ . /` sont transmis. GecoMaes.exe est cherché dans Program Files\Sage ; Sage demande le mot de passe s'il n'est pas ouvert, le connecteur ne le transmet jamais — `Services/OuvertureSage.cs` |
| Exports | Carte « Factures et factures comptabilisées » (types 6 et 7 ; icône dossier en haut à droite pour ouvrir le dossier d'export ; période exportée Du / Au pré-remplie avec les 90 derniers jours, date du dernier export affichée en information, **Générer l'export**) ; exécutions récentes des fichiers renvoyés (retours d'import et exports de factures) : ouvrir (Excel), supprimer ; pas de colonne d'action, la place va au nom du fichier |
| Guide | Guide d'utilisation court et illustré, en 7 chapitres (`Guide/guide.md` et ses captures, incorporés à l'exécutable), affiché sans navigateur ni paquet : rendu WinForms dessiné à la main, thèmes clair et sombre. À gauche : recherche (accents ignorés, tous les mots demandés, mots trouvés surlignés ; Entrée ouvre le premier résultat, Échap ou la croix efface) et sommaire (chapitres, sections du chapitre ouvert, section lue mise en évidence). À droite : le chapitre (encadrés « En bref », « Bon à savoir », « Attention » ; liens internes ; captures ajustées à la largeur, encadrées, un clic les affiche à 100 % dans une fenêtre que ferme Échap), boutons Chapitre précédent / suivant, bouton flottant « Haut de page ». « Version imprimable » écrit `Guide-<PRÉFIXE>.html` (`Guide-FLORENCE_DORE.html` avec les noms par défaut) (autonome, images incluses, un chapitre par page imprimée) dans le dossier temporaire de Windows et l'ouvre dans le navigateur par défaut, avec un bouton Imprimer. La section lue et la recherche sont conservées en changeant de vue ou de thème. Guide absent ou image manquante : message à la place — `UI/Forms/MainForm.Guide.cs` |
| Paramètres | Environnement (lecture seule) ; Connexion Sage + **Tester la connexion** ; Connexion SQL en lecture seule + **Tester la connexion SQL** ; dossiers d'échange (Parcourir…) ; règles d'import et d'export (nom du fichier de l'ERP, compte de vente par défaut, catégorie comptable de vente, correspondance des codes taxe, période d'export des factures) ; Client et ERP (nom du client, nom de l'ERP, information libre de l'identifiant : § 8) ; **Enregistrer les paramètres** ; thème ; À propos Altaïs |
| Pied de page | Pastille d'état, texte de statut, barre de progression de l'import en cours |

Un seul import à la fois : pendant le traitement, les boutons et la navigation sont désactivés.
Pendant un import ou un export, la fenêtre ne peut pas être fermée (message « Un traitement est en cours dans Sage… ») et l'historique ne peut être ni supprimé ni vidé.
« Vider l'historique » annonce le nombre total d'exécutions supprimées (imports et exports).
Une erreur qui arrête le traitement s'affiche dans un message (« Import impossible : … », « Export des factures impossible : … »). Un export CSV vers un fichier ouvert dans Excel affiche un message au lieu d'échouer. Une erreur inattendue de l'interface est affichée, et l'application reste ouverte.
Le thème choisi est mémorisé dans `ui-theme.txt` à côté de l'exécutable.

### 9.5 Première mise en route conseillée

1. Dans l'interface, ouvrir les Paramètres, renseigner la base de **test**, cliquer sur **Tester la connexion** puis **Enregistrer les paramètres**.
2. Déposer le lot de 100 clients dans le dossier Entree ; en console, lancer `FlorenceDore.Connecteur.exe --simulation` : tous les onglets doivent être à 0 rejet (détail dans « Exécutions récentes »).
3. Dans l'interface, carte **Import complet** > **Lancer l'import** (base de test).
4. Vérifier dans Sage quelques fiches de chaque type (voir § 11).
5. Redéposer le même fichier et relancer : toutes les lignes doivent passer en mise à jour, sans doublon.
6. Mettre en place la tâche planifiée (console), puis vérifier qu'elle apparaît dans l'historique (mention « automatique »).

---

## 10. Organisation du code

```
FlorenceDore.Connecteur.sln
├── FlorenceDore.Connecteur.Core/        moteur (bibliothèque) : aucune dépendance à l'interface
│   ├── Config/Parametres.cs             parametres.json, mot de passe chiffré, valeurs par défaut, contrôle
│   ├── Config/Appellations.cs           noms du client et de l'ERP : repères {Client}, {ERP}… des textes, préfixe des fichiers
│   ├── Sage/SageConnexion.cs            ouverture / fermeture des bases, test de connexion, contrôle des pays, élément de rang N
│   ├── Excel/LigneExcel.cs              lecture d'une ligne (texte, entier, décimal, date) ; formats entier et date partagés avec les contrôles
│   ├── Excel/FichierRetour.cs           colonnes STATUT / REMARQUE, date de mise à jour
│   ├── Import/TraitementClasseur.cs     ordre des onglets, contrôle des en-têtes (aussi pour les documents), lignes, seconde passe, retour, archivage, historique, progression
│   ├── Import/IImportOnglet.cs          contrat commun : NomOnglet, Libelle, ChampsCle, Champs, Importer()
│   ├── Import/Onglets.cs                noms des onglets
│   ├── Import/ChampSpec.cs              définition d'une colonne (type, longueur, obligatoire, valeurs autorisées)
│   ├── Import/ControleLigne.cs          contrôles avant écriture
│   ├── Import/*Import.cs                un import par onglet
│   ├── Import/FamilleDetail.cs          famille Sage de type Détail, commune aux familles clients et articles (création ou intitulé)
│   ├── Import/DocumentVenteImport.cs    documents de vente : colonnes, contrôles, création du BL ou de la facture (IPMDocument)
│   ├── Import/TraitementClasseur.Documents.cs  documents de vente : regroupement par DO_Piece, rejets, retour
│   ├── Export/ExportFactures.cs         export des factures 6 et 7 des 90 derniers jours (SQL lecture seule, tout renvoyé)
│   ├── Sage/SageSql.cs                  lectures SQL (LI_No, CT_No, pièces connues, factures)
│   ├── Historique/                      EntreeHistorique (un traitement), HistoriqueStore (lecture / écriture JSON)
│   ├── Commun/                          Journal, Json, DependanceAbsenteException
│   └── lib/                             Interop.Objets100cLib.dll (à copier)
├── FlorenceDore.Connecteur/             console pour le Planificateur de tâches (Program.cs : --simulation, --export-factures, codes de sortie)
├── Outils/CapturesGuide/                outil de développement, non livré : captures du guide, vérification, contrôles à l'écran
└── FlorenceDore.Connecteur.App/         interface WinForms .NET 10 (UI codée à la main, sans Designer ; socle Plastem Import)
    ├── Program.cs                       Application.Run(new MainForm())
    ├── UI/Forms/MainForm.cs             coque : couleurs, AppView, sidebar, en-tête, pied de page, Navigate()
    ├── UI/Forms/MainForm.Theme.cs       thème clair / sombre / système, ApplyPalette, RebuildUI
    ├── UI/Forms/MainForm.Dashboard.cs   vue Imports : cartes + exécutions récentes + détail
    ├── UI/Forms/MainForm.Import.cs      orchestration d'un import (choix du fichier, moteur sur thread STA, progression, détail)
    ├── UI/Forms/MainForm.Export.cs      vue Exports : fichier de retour, export des factures, historique des fichiers renvoyés
    ├── UI/Forms/MainForm.Settings.cs    vue Paramètres : environnement, connexion, dossiers, règles d'import et d'export, Client et ERP, thème, Altaïs
    ├── UI/Forms/MainForm.Guide.cs       vue Guide : recherche, sommaire, page, « Aide sur cette page », version imprimable
    ├── UI/PageGuide.cs                  rendu d'un chapitre du guide (titres, listes, encadrés, captures, liens), dessiné à la main
    ├── UI/SommaireGuide.cs              sommaire et résultats de la recherche ; UI/FenetreImageGuide.cs : capture à 100 %
    ├── UI/*.cs                          composants Plastem : AppPalette, UiFonts, GraphicsHelper, Card, FlatButton, NavItem,
    │                                    ImportCardFactory, HistoryTable, HistoryRowBuilder, ErrorDetailForm…
    ├── UI/RunDrawer*.cs                 détail d'une exécution, en 4 fichiers partiels : RunDrawer (noyau : champs, fenêtre,
    │                                    filtres), .EnTete (titre, tuiles, recherche, colonnes, CSV), .Tableau (tableau paginé,
    │                                    souris), .Erreurs (fenêtre des erreurs, colonnes invalides)
    ├── Models/                          ImportRecord, ImportRowResult (ImportKind par onglet), ImportError, ColumnValidationResult…,
    │                                    DocumentGuide (guide lu : chapitres, sections, blocs, anomalies)
    ├── Guide/guide.md, Guide/images/    guide d'utilisation et ses captures (ressources incorporées à l'exécutable)
    ├── Services/LecteurGuide.cs         lecture du Markdown restreint du guide, ancres, anomalies avec leur ligne
    ├── Services/GuideImprimable.cs      version imprimable : HTML autonome, images en base64
    ├── Services/ImportHistoryStore.cs   adaptateur : historique du moteur → modèles de l'interface
    ├── Services/ExecuteurSage.cs        exécution du moteur sur un thread STA (Objets Métiers COM)
    └── Fichiers/, UI/Assets/            logo Altaïs, icône, excel.png
```

| Je veux… | Fichier |
| --- | --- |
| Modifier une colonne ou une règle de format | Tableau `Colonnes` du fichier `*Import.cs` concerné |
| Modifier ce qui est écrit dans Sage | Méthode `Importer()` du fichier `*Import.cs` concerné |
| Changer l'ordre des onglets | `TraitementClasseur.Imports()` |
| Changer le format du fichier retour | `FichierRetour.cs` |
| Ajouter un paramètre | `Parametres.cs` (+ champ dans `MainForm.Settings.cs` s'il doit être modifiable à l'écran) |
| Changer une couleur | `UI/AppPalette.cs` (valeurs Plastem ; seule `Brand` est propre à Florence Doré) |
| Ajouter une carte d'import | `MainForm.Dashboard.cs` (`BuildImportsView`) et `Models/ImportKindResolver.cs` (libellé, glyphe) |
| Changer les colonnes du détail d'un onglet | `UI/ImportRowColumns.cs` (`ForDisplay`) |
| Changer l'affichage du détail d'une exécution | `UI/RunDrawer.Tableau.cs` (tableau, pagination), `RunDrawer.EnTete.cs` (tuiles, recherche, export CSV) |
| Modifier un texte du guide d'utilisation | `App/Guide/guide.md`, puis recompiler et lancer `CapturesGuide.exe --verifier` (voir « Guide d'utilisation » ci-dessous) |
| Refaire les captures du guide | `CapturesGuide.exe --captures`, puis recompiler et `--verifier` |
| Changer le chapitre ouvert par « Aide sur cette page » | Constantes `AncreAide…` de `UI/Forms/MainForm.Guide.cs` |

### Ajouter un onglet (paliers suivants)

1. Créer une classe `XxxImport : IImportOnglet` dans `Import/`.
2. Déclarer ses colonnes dans `Colonnes` (dans l'ordre exact du dictionnaire), sa clé dans `ChampsCle` et son `Libelle`.
3. Écrire `Importer()` selon le schéma du § 4.1.
4. L'ajouter dans `TraitementClasseur.Imports()`, **après** les onglets dont il dépend.
5. Dans l'interface : ajouter l'onglet à `ImportKind` / `ImportKindResolver`, ses colonnes dans `ImportRowColumns`, et sa carte (`CreerCarte(...)`) dans `MainForm.Dashboard.cs`.

Un onglet dont les lignes vont ensemble (entête + lignes, comme les documents de vente) ne suit pas `IImportOnglet` : voir `TraitementClasseur.Documents.cs`.

### Guide d'utilisation (vue Guide)

**Fichiers.** Le texte est `FlorenceDore.Connecteur.App/Guide/guide.md` (UTF-8, fins de ligne CRLF) ; les captures sont
`Guide/images/NN-vue-sujet.png` (NN = numéro du chapitre). Les deux sont incorporés à l'exécutable (`EmbeddedResource` du
.csproj) : une modification n'apparaît dans l'application qu'après recompilation. Le préambule donne la version de
l'application et la date de mise à jour du guide : à tenir à jour. Les liens « Aide sur cette page » visent les
ancres `AncreAideImports`, `AncreAideExports` et `AncreAideParametres` de `MainForm.Guide.cs` : renommer l'une de ces
sections oblige à changer la constante (`--verifier` le signale).

**Règles d'écriture.** Vouvoiement ; gras réservé aux libellés de l'interface copiés mot pour mot ; messages entre
« » ; rien d'inventé : tout ce que dit le guide se vérifie dans le code. Chaque chapitre commence par un encadré
« En bref ». Données des exemples et des captures 100 % fictives (le dépôt est public). Le guide reste court
(3 000 mots au plus, 6 à 8 captures, 6 étapes numérotées au plus par liste) et ne parle qu'à l'utilisateur : le catalogue des
messages de rejet (§ 7), le fichier de paramètres (§ 8), la console, la tâche planifiée et l'installation (§ 9)
restent dans ce document.

**Markdown admis** (tout le reste est refusé par `LecteurGuide`, avec la ligne fautive) :

- un paragraphe de préambule avant le premier titre ;
- titres `# 3. Chapitre`, `## 3.2 Section` (numérotation suivie), `### Sous-section`, en texte simple ;
- paragraphes (lignes consécutives réunies, une ligne vide les sépare) ;
- listes `- élément` ou `1. étape` (numéros suivis à partir de 1), sous-puces `- ` en retrait de deux espaces ; une
  phrase sépare deux listes numérotées ;
- encadrés : première ligne `> **En bref**`, `> **Bon à savoir**` ou `> **Attention**`, puis `> texte` ou `> - élément` ;
- images `![légende](images/nom.png)` seules sur leur ligne, suivies de la liste numérotée des légendes des pastilles ;
- dans le texte : `**libellé**` et `[texte](#ancre)` ; ancre = titre en minuscules, sans accents, chaque suite de
  caractères autres que lettres et chiffres remplacée par un tiret (`## 3.5 Règles d'import` → `#3-5-regles-d-import`) ;
- noms du client et de l'ERP écrits en repères (`{Client}`, `{ERP}`…, voir § 8) : remplacés à l'affichage
  et dans la version imprimable ; les ancres se calculent sur le texte écrit, repères compris (`Fichiers renvoyés à {ERP}` → `fichiers-renvoyes-a-erp`) ;
- barre oblique inverse seulement devant une lettre ou un chiffre, dans un chemin (`%ProgramData%\Altais`) ;
- interdits : tableaux, code, italique, HTML, liens externes, tabulations.

**Modifier un texte.** Modifier `guide.md`, recompiler la solution, puis lancer
`Outils\CapturesGuide\bin\Debug\net10.0-windows\CapturesGuide.exe --verifier`. Il doit finir par « Guide vérifié :
aucun écart. ». Si un libellé ou un message change dans le code, le guide doit suivre : le contrôle du gras et
l'inventaire le signalent.

**Refaire les captures** : `CapturesGuide.exe --captures` (ou sans argument), puis recompiler et `--verifier`.
Sans option, les captures montrent les noms de Florence Doré et Flowork ; pour d'autres noms (démonstration) :
`CapturesGuide.exe --captures --client "Altaïs Démo" --erp "ERP métier" --id-erp "ID_ERP_Metier"`
(mêmes options pour `--controler`), puis recompiler ; refaire ensuite les captures sans option pour revenir aux noms du client.
**Depuis le 08/12/2026, les captures du dépôt sont celles de la démonstration** (Altaïs Démo, ERP métier, pour la vidéo
Altaïs) ; celles du client sont sauvegardées hors du dépôt. Avant toute livraison au client, remettre ses captures
(copie de la sauvegarde, ou `--captures` sans option), recompiler et lancer `--verifier`.

- L'outil crée l'environnement de démonstration `C:\Echanges\Captures-Demo` : dossiers d'échange, historique et
  classeurs fictifs, paramètres désignés par la variable `FLORENCEDORE_PARAMETRES` (le fichier réel de
  `%ProgramData%` n'est jamais lu), bases Sage inexistantes, lecture SQL non configurée, aucun mot de passe.
- Il se relance sur un bureau Windows masqué : rien ne s'affiche, souris et clavier restent libres. Le thème clair
  est forcé dans le `ui-theme.txt` de l'outil ; celui de l'application n'est pas touché.
- Il pilote l'interface sans rien lancer (aucun import, export, test de connexion ni ouverture de Sage) et produit
  8 captures (au plus 1240 × 840, 96 ppp) avec pastilles numérotées, dans `Guide/images`.
- Il écrit les légendes attendues dans `Outils/CapturesGuide/reperes.json` (la liste sous chaque image de `guide.md`
  doit les reprendre mot pour mot) et une planche de contrôle `planche.html` à côté de l'outil.
- Les vues photographiées, les pastilles et leurs légendes sont décrites dans `Captures/Scenario.cs` ; une capture
  ajoutée s'y déclare, puis se cite dans le guide avec ses légendes.

**Autres commandes de l'outil** (code de sortie 0 = réussi, 1 = échec avec message, 2 = commande inconnue) :

| Commande | Effet |
| --- | --- |
| `--verifier` | Contrôle `guide.md` : syntaxe admise ; 7 chapitres avec « En bref », version et date ; images présentes, toutes citées, 96 ppp ; légendes identiques à `reperes.json` ; ancres et liens d'aide ; libellés en gras présents mot pour mot dans le code (App et Core) ; inventaire des textes de l'interface, informatif (les textes non décrits par le guide court sont listés en tête de `inventaire.md`, à côté de l'outil, sans faire échouer ; seule une règle de `Verification/Inventaire.cs` qui vise une section absente du guide est une erreur) ; aucune donnée personnelle ; guide incorporé identique au dépôt |
| `--controler` | Vue Guide en thème clair et sombre, à 1080 × 720 et en plein écran : aide contextuelle des trois vues, recherche, Haut de page, agrandissement d'une capture, version imprimable (HTML produit sans ouvrir de navigateur). Copies d'écran dans `%TEMP%\CapturesGuide-controle`, planche `controle.html` à côté de l'outil |
| `--nettoyer` | Supprime `C:\Echanges\Captures-Demo` (seulement s'il a été créé par l'outil) |
| `--lot "dossier"` | Écrit dans un dossier vide le lot de démonstration (vidéo, présentation) : `1 - Premier envoi` (un contact rejeté), `2 - Envoi corrigé` (aucun rejet), `3 - Envoi avec erreurs` (contrôles en direct), `4 - Quelques erreurs` (après l'envoi corrigé : code postal, e-mail et prix faux, un bon au contact d'un autre client, des lignes sans entête), un classeur fictif `<PREFIXE>_IMPORT_SAGE.xlsx` par sous-dossier. Mêmes options de noms que `--captures` ; ni l'environnement de démonstration ni un fichier de paramètres ne sont touchés. À importer dans une base Sage de démonstration, jamais celle d'un client |

---

## 11. Tests réalisés et points à vérifier

### 11.1 Banc de test (hors Sage)

Le moteur (alors en .NET Framework 4.8, C# 7.3) a été exécuté contre une base Sage simulée en mémoire, sur les vrais fichiers Flowork :

| Fichier | Résultat |
| --- | --- |
| Lot de 100 clients | 20 familles, 133 articles, 100 clients, 364 contacts, 100 lieux : 0 rejet ; 1 seul lieu par client ; ID Flowork posé sur les 100 clients |
| Base complète de 768 comptes | 10 clients rejetés (pays « À PRÉCISER ») et, en cascade, leurs 10 contacts et 10 lieux |
| Cas pièges | Payeur créé plus bas, payeur absent, pays inconnu, numéro minuscule, mise à jour, numéro pris par un fournisseur, valeur trop longue, valeur interdite, obligatoire vide, client inconnu, en-têtes faux : tous au bon statut |

Également vérifiés : historique JSON et copie du retour, simulation sans dépôt dans Sortie ni archivage, deux traitements dans la même seconde (suffixes `_2`, `_3`).

Ce banc ne valide pas les appels réels aux Objets Métiers.

Depuis (26/11/2026, poste Windows avec Sage V12 et Objets Métiers) : la solution compile en .NET 10 x86 sans avertissement ; une simulation console sur un classeur de test (5 onglets, en-têtes déplacés sur un onglet, valeurs trop longues, obligatoires vides) donne les bons statuts ; l'interface WinForms a été vérifiée vue par vue (Imports, détail d'exécution, Exports, Paramètres) en thèmes clair et sombre. **Un import réel dans la base de test reste à faire.**

**Palier 2 (27/11/2026)**, fichier `LOT VALIDATION 100 CLIENTS + BL TEST 27-11-2026.xlsx` (20 entêtes, 52 lignes, dont 3 cas d'erreur volontaires) :

| Essai | Résultat |
| --- | --- |
| Simulation, sans lecture SQL | Palier 1 inchangé (729 lignes OK, 0 rejet) ; documents : contrôles de format et de regroupement seulement (avertissement), FW260000021 rejeté « Entête absente » |
| Simulation, lecture SQL sur la base de démonstration locale (clients et articles du fichier comptés comme existants) | **18 documents valides, 3 rejetés** : FW260000019 « Article ART-INCONNU inexistant », FW260000020 « Client 41999999 inexistant », FW260000021 « Entête absente » ; motif sur l'entête et chaque ligne du fichier retour |
| Requêtes d'export sur les factures de la démo (type 6, aucune facture type 7 dans la démo) | 7 factures, 24 lignes, DO_EStatut et échéance lus, fichier Excel produit |
| `--export-factures` deux fois de suite | Pas de doublon : « Aucune facture nouvelle ou modifiée » |
| Interface | Carte Documents de vente active, détail (Partie / N° pièce / Client / Article / Qté), carte Factures, réglages des informations libres |

**Import réel sur FLORENCE_DORE (serveur RAPX01125, 27/11/2026, v8)**, fichier « LOT VALIDATION 100 CLIENTS de flowork recu le 20092026 + DOC ENTETES ET LIGNES 27-11-2026.xlsx » (10 documents tirés des vraies factures) :

- Paramétrage nécessaire, fait sur la base : informations libres Tiers « ID FLOWORK » et Entête de document « Donneur Ordre 1/2 », « Email Donneur Ordre » ; statistique « Famille client » ; paramètres du connecteur `CorrespondanceCodesTaxe = V20=4` (TVA collectée 20 % = code 4), `CompteVenteDefaut = 70400000`, `CategorieComptaVente = Vente France`.
- **7 BL créés** au statut 2 « À facturer », **totaux HT identiques aux factures** (19 887,05 / 7 244 / 1 670 / 176 / 1 336 / 28 144,50 / 3 622), DO_Ref, DO_Coord01 (PO), DO_Coord03 (manifestation) et LI_No renseignés. Le code taxe 4 est de type « TVA sur encaissements » : DL_TypeTaxe1 = 0 du fichier est ignoré (remarque).
- **Dates de période non écrites** : DO_DebutPeriod / DO_FinPeriod restent à 1753-01-01 (date vide Sage). Les Objets Métiers du serveur ne les exposent pas non plus : **point bloquant confirmé** pour la facture électronique, à trancher par Altaïs.
- 3 documents rejetés comme prévu (TVA 0 % export CEE, DO_Coord03 de 30 caractères, e-mail de 34 caractères).
- Clients rejetés : pays étrangers absents de la table des pays de la base, et 7 numéros déjà pris par un tiers non client.

Non testé ici, faute de base Sage ouverte par les Objets Métiers sur ce poste : la création réelle des BL (testée depuis sur le serveur, voir ci-dessus) (processus IPMDocument, statut, remise, contrôle de la taxe) et l'export sur de vraies factures comptabilisées. L'export sur de vraies factures reste à faire sur la base de test.

### 11.2 À vérifier sur la base de test Florence Doré

1. **Services et types de contacts** : le rang 1 / 2 / 3 doit correspondre à Facturation / Comptabilité / Autre dans les paramètres du dossier. Vérifier aussi si la liste des Objets Métiers (`FactoryServiceContact.List[…]`, `FactoryTypeContacts.List[…]` dans `ContactImport`) commence à 0 ou à 1 : les autres listes passent par `SageConnexion.ElementDeRang`, pas encore les contacts.
2. **Code taxe** : si `param.Taxe[1] = …` ne compile pas, écrire `param.set_Taxe(1, …)`.
3. **Compte de vente par défaut** : 707100 doit exister dans le plan comptable (Florence Doré utilise des comptes sur 8 chiffres). Sinon, les articles sans compte seront rejetés.
4. **Catégorie comptable de vente** : la catégorie « Vente France » (ou celle saisie dans `CategorieComptaVente`) doit exister dans Paramètres société > Comptabilité > Catégories comptables.
5. **Table des pays** : les intitulés Sage doivent correspondre aux pays envoyés par Flowork (FRANCE, ITALIE…).
6. **Lieu principal** : après import, chaque client doit avoir un seul lieu principal, à l'adresse envoyée. Si Flowork désigne comme principal un lieu absent de Sage, seul le lieu créé par Sage avec le client (même intitulé que le client) est repris ; un autre lieu principal déjà présent n'est ni renommé ni réécrit.
7. **Article rejeté** : une ligne d'article rejetée pour son compte de vente, son code taxe ou sa catégorie comptable ne doit laisser aucun article créé dans Sage.
8. **Taxe d'une ligne de document** : observer ce que renvoient les Objets Métiers pour une ligne sans taxe (aucune taxe ou erreur). Une taxe illisible est comptée à 0 % avec la remarque « TVA de Sage illisible (…), comptée à 0 % ».
9. **Ouverture dans Sage (double-clic dans le détail d'un import réel)** : vérifier qu'un bon de livraison s'ouvre (`BonLivraisonClient`, type 3, jamais essayé), puis une fiche client depuis une ligne de client, de contact ou de lieu de livraison, et une fiche article depuis une ligne d'article.

### 11.3 Limites connues

- LI_No et CT_No ne sont pas exposés par les Objets Métiers : sans connexion SQL configurée (ou si elle échoue), ils ne sont pas renvoyés ; les lignes restent OK et l'onglet porte un avertissement (journal, détail de l'exécution).
- Les ID Flowork en double (23 dans la base de 768) ne sont pas détectés : chaque client reçoit l'ID envoyé.
- La simulation ne contrôle pas ce qui dépend de Sage (familles, comptes, pays, clients existants) ; pour les documents de vente, elle contrôle clients, articles, lieux et doublons si la lecture SQL est configurée. Un document déjà présent dans Sage sort « déjà importé », sans autre contrôle, comme en réel (07/12/2026).
- **Dates de période des documents (DO_DebutPeriod / DO_FinPeriod)** : présentes dans la base SQL V12 mais **absentes de l'interop Objets Métiers V12.0** du poste de développement (vérifié par réflexion le 27/11/2026, comme DO_EStatut). Le connecteur tente de les écrire par nom ; si les Objets Métiers du serveur ne les exposent pas, le BL est créé sans elles, avec une remarque. C'est l'un des trois champs transmis dans la facture électronique : **décision à prendre par Altaïs** (mise à jour des Objets Métiers, écriture SQL contrôlée, ou saisie manuelle).
- Paramétrage Sage à faire une fois avant les documents : informations libres de document « Donneur Ordre 1 », « Donneur Ordre 2 », « Email Donneur Ordre », « DO Info libre 04 » (69 caractères) ; informations libres client 2 à 4 (intitulés à reporter dans les Paramètres) ; vérifier les périodicités d'indice 1 et 2 et l'ordre des catégories comptables de vente (1 France, 2 CEE, 3 Export).
- Tranchés le 01/12/2026 : infos libres de document à 69 caractères, DO_InformationLibre04 importée, aucune colonne ajoutée à l'export, périmètre de l'export (6 et 7 sur 90 jours, tout renvoyé), BL (3) et factures (6) importés. Restent à confirmer : compte de vente par défaut (70710000 à aligner sur le compte réel de Sage), nom de la colonne N_CatTarif (elle alimente la catégorie comptable : « N_CatCompta » serait plus juste).

---

## 12. Références

- Dictionnaire de données Altaïs du 16/11/2026 (WorkDrive : FLORENCE DORE GROUPE > Connecteur Sage / Flowork > Echange client).
- Compte rendu de la réunion interne du 25/11/2026 (projet Florence Doré).
- Documentation Sage « Description de Sage 100cloud Objets Métiers ».
- Code Altaïs du Synchroniseur Zoho CRM ↔ Sage (`ConnexionSage.cs`, `ServiceSage.cs`), pour les appels Objets Métiers déjà éprouvés.
