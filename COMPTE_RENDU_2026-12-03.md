# Compte rendu du 03/12/2026 : connecteur Florence Doré (Flowork → Sage 100c V12)

## 1. Contexte

- La recette se fait sur la **base de test FLORENCE_DORE** (serveur de test), jamais sur la production.
- Le **lot 7** a été importé **module par module** :
  1. familles clients ;
  2. comptes clients ;
  3. contacts ;
  4. lieux de livraison ;
  5. familles articles ;
  6. articles ;
  7. documents de vente (BL et factures).
- Les contrôles côté Sage ont été faits de deux façons :
  - dans l'interface Sage (fiches, documents, informations libres) ;
  - par des requêtes SQL en **lecture seule** sur la base de test.

## 2. Recette

### Vérifié et validé

- **Les 7 modules du lot 7** sont importés correctement. Les fiches et les documents créés dans Sage correspondent au fichier Flowork.
- Les champs des documents ont été contrôlés un par un, dans Sage et en SQL :
  - domaine et type de document ;
  - client ;
  - devise ;
  - lieu de livraison (LI_No) ;
  - entêtes 1 à 4 ;
  - informations libres de document (Donneur Ordre 1/2, Email Donneur Ordre, info libre 04) ;
  - contact ;
  - date de livraison prévue ;
  - désignation des lignes ;
  - remises (en %, au montant et par unité) ;
  - TVA des lignes.
- **Fichiers retour** : les 8 fichiers retour du lot ont été relus. Les colonnes retour des entêtes sont bien remplies : heure, totaux HT / HT net / TTC, net à payer, LI_No, CT_No.
- **Export des factures** : le fichier produit a été relu. Il contient les factures (type 6) et les factures comptabilisées (type 7) des 90 derniers jours.

### Constats

- **Article L7-ACCUEIL** :
  - il est passé en **prix de vente TTC** à la suite d'une modification manuelle dans Sage ;
  - le BL a donc été créé avec un prix unitaire TTC de 198 au lieu d'un prix HT de 165 ;
  - l'écart s'est retrouvé dans la facture comptabilisée, puis dans l'export ;
  - ce n'est pas une erreur du connecteur.
  - Piste à étudier : faire rejeter par le connecteur un document dont le prix Sage diffère du fichier, ou forcer la saisie en HT.
- **Champs retour remplis seulement par l'export des factures** : DO_PieceOrig, DO_DocType, DO_EStatut et DO_MontantRegle sont vides au retour d'import. C'est normal : ils sont remplis par l'export des factures.
- **Pas de colonne retour au niveau des lignes de documents** : les retours existent seulement au niveau des entêtes.
- **Période d'abonnement** (DO_DebutPeriod / DO_FinPeriod) : non écrite, car les Objets Métiers V12 ne le permettent pas.
- **Date de livraison** : la date « prévue » est renseignée. La date « réalisée » est gérée par Sage.
- **DL_TypeTaux1 / DL_TypeTaxe1** : ces valeurs viennent du code taxe paramétré dans Sage. Elles sont données à titre d'information.
- **Avoirs** : l'export d'un avoir (DO_PieceOrig, n° de facture d'origine) n'a pas encore été testé.

## 3. Évolutions faites aujourd'hui dans le connecteur

### Écran Exports

- **Période exportée** :
  - deux champs de date **Du / Au**, avec un calendrier moderne (nouveau composant DateField) ;
  - les deux bornes sont incluses ;
  - par défaut : les 90 derniers jours.
- **Ligne d'information** : elle rappelle que l'export automatique utilise toujours la période par défaut.
- **Dernier export** : affiché en simple information (date, heure, il y a combien de temps). Ce n'est plus un champ de saisie.
- **Carte « Fichier de retour Flowork »** : supprimée.
- **Icône dossier** dans la carte : elle ouvre directement le dossier d'export récupéré par Flowork.
- **Étiquettes « Contenu »** (DO_Type 6 et 7, DO_EStatut, DO_MontantRegle) : retirées de la carte.
- La mise en page de la carte a été reprise : elle s'adapte à la taille de la fenêtre et les textes sont plus discrets.

### Écran Paramètres

- **Noms Sage fixés dans le code** (fichier `IntitulesSage`), et non plus saisis dans l'écran :
  - informations libres client « ID FLOWORK » et « Information Libre 02 » à « 04 » ;
  - informations libres de document « Donneur Ordre 1 », « Donneur Ordre 2 », « Email Donneur Ordre », « DO Info libre 04 » ;
  - statistique client « Famille client ».
- **Préfixe des pièces Flowork** : supprimé. Il ne déclenchait qu'une alerte et n'était pas utile.
- **Catégorie comptable de vente** :
  - laissée dans les Paramètres et **pré-remplie avec « Vente France »** ;
  - un champ vidé est remis à « Vente France » ;
  - si la catégorie saisie n'existe pas dans Sage, l'article est rejeté avec un message clair.
- Il reste 5 champs dans « Règles d'import et d'export » :
  - nom du fichier Flowork ;
  - compte de vente par défaut ;
  - catégorie comptable de vente ;
  - correspondance des codes taxe ;
  - période d'export des factures.

### Tableau de bord (Imports)

- **Recherche** : déplacée de l'en-tête vers la section « Exécutions récentes », à côté de « Vider l'historique ». Elle a une croix pour effacer et accepte la touche Échap.
- **Cartes d'import** :
  - **2 lignes de 4 cartes**, toutes de la même hauteur ;
  - dans chaque carte : icône et date du dernier import en haut, puis titre et description sur toute la largeur.
- **Carte « Import complet »** : mise en avant avec un **fond violet clair** et une bordure violette.
- **Espacement** ajouté au-dessus d'« Exécutions récentes ».

### Détail d'un import

- **Double-clic sur un document** créé ou mis à jour : ouvre la pièce dans Sage Gestion commerciale.
  - Commande utilisée : `GecoMaes.exe "<base .gcm>" -cmd="Document.Show(Type=…,Piece='…')"`.
  - Le mot de passe Sage n'est jamais passé dans la commande. Sage le demande lui-même si besoin.
  - Désactivé pour les simulations, où rien n'a été écrit dans Sage.
  - Disponible aussi dans le détail de l'import complet.
  - Les lignes « Déjà importé » gardent leur fenêtre d'information au simple clic : le double-clic n'est pas disponible pour elles.
  - Type facture `FactureClient` : **vérifié** sur le serveur.
  - Type BL `BonLivraisonClient` : **à confirmer**.
  - Fonctionne seulement sur un poste où Sage est installé (le serveur en production).

### Autres changements

- **Export des factures** : la période Du / Au est gérée par le moteur d'export. L'export automatique et la console gardent la période par défaut de 90 jours.
- **Documentation** (DOCUMENTATION.md, README.md) : mise à jour pour tous les points ci-dessus.
- **Compilation** : sans erreur ni avertissement. L'application a été relancée et vérifiée par captures d'écran sur le poste de développement.

## 4. Points à valider avec Patricia

- **Codes taxe Flowork autres que V20** (exemple : V0, exonéré) : la liste, et leur correspondance avec les codes Sage. Aujourd'hui, seul `V20=4` est paramétré.
- **Compte de vente par défaut** : 70400000 sur la base de test. Le compte définitif est à confirmer.
- **Nom exact du fichier Flowork** et **fréquence de la tâche planifiée**.
- **Articles en prix TTC** : faut-il les accepter ou forcer le HT ? (cas L7-ACCUEIL)
- **DL_PieceBL** : absent de l'export des factures.
- **Colonnes retour au niveau des lignes de documents** : sont-elles souhaitées ?
- **Dates de période** (abonnement) : les faire passer par des informations libres, puisque les Objets Métiers ne les écrivent pas.
- **Date de livraison** : confirmer que la date « prévue » suffit.
- **Totaux** renvoyés pour les documents « Déjà importé ».
- **Dictionnaire de données** : remarques de copier-coller à corriger (DO_DocType, DO_MontantRegle).
- **Clients CEE / Export** : vérifier que les lignes Vente CEE / Vente Export sont paramétrées sur les familles d'articles dans Sage.

## 5. Actions restantes

### Côté utilisatrice

- Remettre **L7-ACCUEIL en prix HT** dans Sage, puis refaire un BL de test.
- Récupérer les **résultats facture électronique du lot 6**.
- **Tester l'export avec un avoir** (DO_PieceOrig, facture d'origine).
- Identifier l'**origine de la facture TST0312FA03** (à confirmer).
- En **production**, avant la mise en service :
  - créer les informations libres Tiers (ID FLOWORK, Information Libre 02 à 04) ;
  - créer les informations libres Entête de document (Donneur Ordre 1/2, Email Donneur Ordre, DO Info libre 04) ;
  - créer la statistique client « Famille client » ;
  - vérifier que la catégorie comptable « Vente France » existe.
- **Tester le double-clic sur un BL** au serveur, pour confirmer le type `BonLivraisonClient`.

### Côté Altaïs

- Déployer la nouvelle version sur le serveur pour les tests. Les changements d'aujourd'hui sont seulement sur le poste de développement.
- **Créer la tâche planifiée** plus tard, après validation du fonctionnement manuel.
- Ajuster le type BL dans `OuvertureSage.cs` si le test serveur le demande.
- **Rien n'est commité** : les modifications du jour (15 fichiers modifiés, 3 nouveaux) sont à commiter à la demande.
