Guide d'utilisation du connecteur {Client} : version 1.0 de l'application, guide mis à jour le 08/12/2026.

# 1. Présentation

> **En bref**
> Le connecteur importe dans Sage 100c le classeur Excel envoyé par {ERP}. Il renvoie ensuite à {ERP} un fichier qui dit, ligne par ligne, ce qui a été importé ou rejeté. Il exporte aussi les factures de Sage vers {ERP}.

## 1.1 À quoi sert le connecteur

{ERP} est le logiciel de gestion {de Client}. Le connecteur fait le lien entre {ERP} et Sage 100c V12, en trois temps :

1. {ERP} dépose un classeur Excel dans le **Dossier d'entrée** du serveur Sage.
2. Le connecteur importe ce classeur dans Sage : clients, contacts, lieux de livraison, familles, articles et documents de vente.
3. Il dépose un fichier retour dans le **Dossier d'export**. {ERP} y lit le résultat de chaque ligne.

Le connecteur exporte aussi les factures de Sage vers {ERP}, dans le même dossier.

## 1.2 Ce qui est automatique

Vous lancez l'import et l'export. Le connecteur fait le reste :

- il traite les onglets dans un ordre fixe : familles clients, comptes clients, contacts, lieux de livraison, familles articles, articles, puis documents de vente ;
- il met à jour une fiche qui existe déjà dans Sage et crée les autres ;
- il ne modifie jamais un document de vente déjà présent dans Sage ;
- il ne coupe jamais une valeur trop longue : il rejette la ligne ;
- il écrit le fichier retour, range le classeur reçu dans le **Dossier « Traités »** et garde une trace dans l'historique.

Une ligne rejetée n'arrête pas l'import : les autres lignes sont traitées normalement.

> **Bon à savoir**
> L'administrateur peut aussi programmer un import automatique, sans écran. Ses traitements portent la mention « automatique » dans l'historique.

# 2. L'écran

> **En bref**
> La barre latérale, à gauche, change de vue. L'en-tête présente la vue affichée. Le pied de page indique l'état du connecteur.

![Tableau de bord, fenêtre entière](images/02-ecran-fenetre.png)

1. Barre latérale : changer de vue
2. Version de l'application
3. Titre et description de la vue affichée
4. Aide sur cette page : ouvre le chapitre du guide
5. Imports disponibles : une carte par import
6. Exécutions récentes : historique des traitements
7. Pied de page : état du connecteur

## 2.1 Les vues de la barre latérale

- **Imports** : le **Tableau de bord**, avec les cartes d'import et la liste **Exécutions récentes** des imports.
- **Exports** : l'export des factures et la liste des fichiers renvoyés à {ERP}.
- **Paramètres** : la connexion à Sage, les dossiers d'échange, les règles d'import et le thème d'affichage.
- **Guide** : ce guide.

Pendant un import ou un export, la navigation est désactivée jusqu'à la fin du traitement.

## 2.2 L'en-tête et le pied de page

Le lien **Aide sur cette page**, à droite de l'en-tête, ouvre le chapitre du guide qui décrit la vue affichée.

Le pied de page affiche « Prêt — Connecteur {ERP} → Sage V12 » au repos. Pendant un import, il montre l'avancement. Après l'import, il donne le résultat, par exemple « Import terminé — 48 réussi(s), 4 en erreur ». Ce résultat s'affiche une fois le détail de l'exécution fermé.

## 2.3 Utiliser ce guide

- Cliquez sur un chapitre dans le sommaire, à gauche, puis sur une section.
- Tapez un mot dans la zone « Rechercher dans le guide… » : le sommaire ne garde que les sections qui le contiennent.
- Cliquez sur une image pour l'afficher en taille réelle.
- Cliquez sur **Version imprimable** pour ouvrir le guide dans votre navigateur, puis l'imprimer ou l'enregistrer en PDF.

# 3. Lancer un import

> **En bref**
> Dans la vue **Imports**, cliquez sur **Lancer l'import** dans la carte **Import complet**, puis choisissez le fichier {ERP}. Le détail de l'exécution s'ouvre à la fin du traitement.

## 3.1 Avant de lancer

Un import ne peut être ni interrompu ni annulé. Vérifiez trois points avant de le lancer :

1. La base : dans **Paramètres**, carte **Environnement**, la ligne Base Sage indique la base dans laquelle l'import va écrire. Tant que la recette (la période d'essais) n'est pas validée, ce doit être la base de test.
2. Sage : les Paramètres société ne doivent pas être ouverts sur le serveur, car ils peuvent bloquer l'import.
3. Le classeur : fermez-le s'il est ouvert dans Excel, et ne l'ouvrez pas pendant l'import. Pour le consulter, ouvrez-en une copie.

## 3.2 Lancer l'import

![Cartes d'import](images/03-imports-cartes.png)

1. Import complet : tous les onglets, dans l'ordre imposé
2. Ce que fait l'import
3. Fichier attendu (onglet lu, pour les autres cartes)
4. Dernier lancement : en vert s'il a réussi, en rouge sinon
5. Lancer l'import
6. Carte d'un seul onglet (ici Familles clients)

La carte **Import complet** traite tout le classeur : c'est l'import habituel. Les autres cartes n'importent qu'un onglet.

Pour lancer l'import :

1. Dans la barre latérale, cliquez sur **Imports**.
2. Dans la carte **Import complet**, cliquez sur **Lancer l'import**.
3. La fenêtre de choix du fichier s'ouvre sur le dossier d'entrée. Le fichier attendu est déjà sélectionné s'il s'y trouve.
4. Cliquez sur Ouvrir. L'import démarre aussitôt, et le pied de page montre l'avancement.
5. À la fin, le détail de l'exécution s'ouvre tout seul. Lisez-le, puis fermez-le (voir [Lire le détail](#4-1-lire-le-detail)).
6. Ouvrez le fichier retour pour lire les remarques des lignes importées (voir [Les fichiers renvoyés à {ERP}](#5-2-les-fichiers-renvoyes-a-erp)).

> **Bon à savoir**
> - Si vous annulez la fenêtre de choix du fichier, rien n'est lancé.
> - Après un import, le bouton de la carte devient **Relancer l'import**. Il fonctionne de la même façon.

## 3.3 Ce que l'on obtient

- Dans Sage : les fiches créées ou mises à jour, et les documents de vente créés.
- Le fichier retour, déposé dans le **Dossier d'export** pour {ERP} : le classeur reçu, avec deux colonnes ajoutées à chaque onglet. STATUT vaut OK, REJET ou DEJA IMPORTE. REMARQUE donne le motif d'un rejet, ou un point à vérifier.
- Le classeur reçu : après un **Import complet**, il est renommé avec la date et l'heure, puis rangé dans le **Dossier « Traités »**. Il reste en place si l'import s'est arrêté sur une erreur.
- L'historique : une nouvelle ligne dans **Exécutions récentes**, avec le détail de chaque ligne traitée.
- Le journal : un fichier texte par traitement, dans le **Dossier des journaux**.

# 4. Lire le résultat et corriger un rejet

> **En bref**
> Le détail de l'exécution donne le statut de chaque ligne. Une ligne rejetée porte un message qui dit quoi corriger, et où : dans {ERP}, dans Sage ou dans les Paramètres. Corrigez, puis relancez l'import.

## 4.1 Lire le détail

Le détail s'ouvre à la fin de chaque import. Pour revoir un traitement passé, cliquez sur sa ligne dans **Exécutions récentes**.

![Détail d'une exécution](images/04-detail-vue-ensemble.png)

1. Type d'import, fichier et date de l'exécution
2. Compteurs par statut : un clic filtre la liste
3. Rechercher dans les lignes
4. Nombre de lignes affichées
5. Toutes les erreurs du traitement
6. Choisir les colonnes
7. Exporter les lignes retenues (CSV)
8. Statut de la ligne
9. Raison d'un rejet
10. Pages : lignes affichées, page choisie, flèches
11. Fermer le détail (ou touche Échap)

Les tuiles **Lignes**, **Créées**, **Mises à jour** et **Erreurs** comptent les lignes. Cliquez sur la tuile **Erreurs** pour ne voir que les lignes rejetées. Cliquez sur **Lignes** pour tout réafficher.

La colonne **Statut** affiche un badge par ligne :

- **Créée** : la fiche ou le document a été créé dans Sage ;
- **MAJ** : la fiche existait et a été mise à jour ;
- **Erreur** : la ligne a été rejetée, et la colonne **Raison** donne le motif ;
- **Déjà importé** : le document existait déjà dans Sage et n'a pas été modifié. Ce n'est pas une erreur.

Le bouton **Erreurs**, au-dessus du tableau, liste tous les messages du traitement. Il n'apparaît que s'il y a au moins une erreur ou un avertissement.

Dans **Exécutions récentes**, un traitement est **Réussi** s'il n'a aucun rejet, et **En erreur** sinon.

## 4.2 Comprendre un message

Cliquez sur une ligne en erreur : une fenêtre affiche le message complet.

![Erreur d'une ligne](images/04-detail-erreur-ligne.png)

1. Numéro de la ligne dans l'onglet du fichier
2. Raison du rejet
3. Fermer

Sur cette capture, le code postal compte 10 caractères, et Sage en accepte 9.

Le numéro est celui de la ligne Excel dans l'onglet ; la ligne 1 porte les titres des colonnes. Le message commence souvent par le nom de la colonne en cause, par exemple CT_Num. Il dit aussi où corriger :

- dans {ERP}, pour une donnée du fichier : faites-la corriger, puis renvoyer le fichier ;
- dans Sage, pour un élément absent de Sage, comme un compte ou un pays ;
- dans les Paramètres, quand il cite un réglage de la vue **Paramètres**.

## 4.3 Les rejets les plus fréquents

- « … obligatoire » : une colonne obligatoire est vide. Faites compléter la valeur dans {ERP}.
- « … caractères pour … maximum dans Sage » : la valeur est trop longue. Faites-la raccourcir dans {ERP}.
- « Client … inexistant dans Sage. » : le client d'un contact, d'un lieu ou d'un document n'existe pas. En général, sa ligne a été rejetée dans l'onglet des comptes clients : corrigez-la d'abord.
- « Pays « … » absent de la table des pays Sage. » : faites écrire le pays comme dans la table des pays de Sage, ou ajoutez-le dans Sage.
- « Code taxe … inexistant dans Sage » : dans **Paramètres**, champ **Correspondance codes taxe**, indiquez le code Sage correspondant, par exemple V20=4.
- « En-têtes non conformes au dictionnaire. Attendu : … » : les colonnes d'un onglet ont changé, et tout l'onglet est rejeté. Faites rétablir dans {ERP} les colonnes attendues.

## 4.4 Relancer après correction

1. Faites corriger chaque rejet à l'endroit indiqué.
2. Pour une correction dans {ERP}, attendez le fichier corrigé dans le **Dossier d'entrée**.
3. Relancez l'**Import complet**. Pour une correction dans Sage ou dans les Paramètres, choisissez le même fichier dans le **Dossier « Traités »** : c'est le plus récent.
4. Vérifiez que les lignes corrigées portent **Créée** ou **MAJ**.

Le chemin du **Dossier « Traités »** figure dans la carte **Dossiers d'échange** des Paramètres : collez-le dans la barre d'adresse de la fenêtre de choix.

Les fiches déjà importées sont mises à jour, sans doublon. Les documents déjà créés sont signalés **Déjà importé**, si la connexion SQL fonctionne.

> **Attention**
> - Faites toujours corriger les données dans {ERP}. Une valeur corrigée seulement dans Sage serait remplacée au prochain import.
> - Pour une fiche qui existe déjà, une cellule vide efface la valeur dans Sage.
> - Un document de vente déjà importé n'est jamais modifié : corrigez-le à la main dans Sage.

# 5. Exporter les factures

> **En bref**
> La vue **Exports** envoie à {ERP} les factures de Sage d'une période. Elle liste aussi tous les fichiers renvoyés à {ERP}.

## 5.1 Générer l'export

La carte **Factures et factures comptabilisées** exporte les factures de vente de Sage, avoirs compris, avec leur statut de facture électronique.

![Carte Factures et factures comptabilisées](images/05-exports-factures.png)

1. Ouvrir le dossier d'export
2. Début de la période (Du)
3. Fin de la période (au)
4. Date du dernier export
5. Période proposée par défaut
6. Générer l'export

Pour exporter les factures :

1. Dans la barre latérale, cliquez sur **Exports**.
2. Vérifiez la **Période exportée**. Par défaut, elle couvre les 90 derniers jours.
3. Pour changer une date, cliquez sur **Du** ou **au** : un calendrier s'ouvre.
4. Cliquez sur **Générer l'export**.
5. Lisez le message de résultat. Il donne le nombre de factures exportées et le chemin du fichier déposé dans le **Dossier d'export**.

> **Bon à savoir**
> Toutes les factures de la période sont renvoyées à chaque export, avec leur état à jour. Relancer un export est sans risque.

## 5.2 Les fichiers renvoyés à {ERP}

La liste **Exécutions récentes** de la vue **Exports** montre les fichiers déposés pour {ERP} : les retours des imports et les exports des factures.

![Fichiers renvoyés à {ERP}](images/05-exports-fichiers-retour.png)

1. Fichier retour d'un import
2. Fichier de l'export des factures (manuel ou automatique)
3. Redéposer le fichier dans le dossier d'export
4. Supprimer de l'historique
5. Ouvrir le fichier dans Excel

- Pour ouvrir un fichier, cliquez sur l'icône de la colonne **EXCEL**. La copie archivée s'ouvre, même si {ERP} a déjà récupéré le fichier.
- Pour redéposer un fichier, par exemple si {ERP} doit le relire, cliquez sur l'icône de la colonne **DÉPOSER**, puis sur Oui.

# 6. Paramètres

> **En bref**
> Les paramètres se règlent une fois, en général par l'administrateur. Testez les connexions, puis cliquez sur **Enregistrer les paramètres**.

## 6.1 Ce que l'on règle

La vue **Paramètres** présente une carte par sujet :

- **Environnement** : le résumé de la configuration, dont la base Sage utilisée, en lecture seule ;
- **Connexion Sage** : les bases Sage, l'utilisateur et son mot de passe ;
- **Connexion SQL (lecture seule)** : la lecture de la base de données de Sage, nécessaire à l'export des factures et aux numéros des lieux et des contacts ;
- **Dossiers d'échange** : les dossiers partagés avec {ERP} ;
- **Règles d'import et d'export** : le nom du fichier {ERP}, le compte de vente par défaut, les codes taxe et la période d'export ;
- **Client et ERP** : les noms affichés et l'information libre de l'identifiant client ;
- **Thème d'affichage** : **Clair**, **Sombre** ou **Système**, appliqué tout de suite.

Les paramètres valent pour tous les utilisateurs du poste.

## 6.2 Tester la connexion

![Carte Connexion Sage](images/06-parametres-connexion-sage.png)

1. Base comptable (.mae)
2. Base commerciale (.gcm)
3. Utilisateur Sage
4. Mot de passe (chiffré sur ce poste)
5. Tester la connexion

Pour vérifier les connexions :

1. Dans la carte **Connexion Sage**, cliquez sur **Tester la connexion**. Le résultat s'affiche à droite du bouton : « Connexion réussie à la base … », ou « Échec de la connexion : … » suivi de la raison donnée par Sage.
2. Dans la carte **Connexion SQL (lecture seule)**, cliquez sur **Tester la connexion SQL**. Le résultat doit commencer par « Connexion réussie ».

Le test utilise les valeurs saisies à l'écran, même non enregistrées. Le mot de passe n'est jamais réaffiché : sans y toucher, le mot de passe enregistré est gardé.

## 6.3 Enregistrer les paramètres

1. Cliquez sur **Enregistrer les paramètres**.
2. Lisez le pied de page. « Paramètres enregistrés » confirme l'enregistrement. « Paramètres enregistrés — à compléter : … » liste les paramètres obligatoires encore vides.

# 7. En cas de problème et assistance Altaïs

> **En bref**
> Voici les situations les plus courantes et ce qu'il faut faire. Si le problème persiste, contactez l'assistance Altaïs.

## 7.1 Situations courantes

### Le fichier n'est pas proposé à l'import

Au clic sur **Lancer l'import**, aucun fichier n'est sélectionné :

- le fichier a peut-être déjà été importé : un **Import complet** l'a rangé dans le **Dossier « Traités »** ;
- son nom diffère du **Nom du fichier {ERP}** des Paramètres : choisissez-le vous-même ;
- {ERP} ne l'a pas encore déposé : voyez avec la personne qui gère {ERP}.

### La base Sage est utilisée en exclusif

Le détail affiche « Sage refuse l'ouverture de la base : elle est utilisée en exclusif ». Rien n'a été importé. Fermez Sage et les Paramètres société sur le serveur, puis relancez l'import.

### Des paramètres sont à compléter

Le message « Paramètres à compléter avant de lancer un import : » liste les paramètres vides, puis la vue **Paramètres** s'ouvre. Complétez les champs, cliquez sur **Enregistrer les paramètres**, puis relancez l'import.

### Les numéros des lieux ou des contacts manquent

Dans le fichier retour, les colonnes LI_No et CT_No restent vides quand la connexion SQL ne fonctionne pas. Les lignes sont quand même importées. Faites vérifier la carte **Connexion SQL (lecture seule)** avec **Tester la connexion SQL**. Relancez ensuite l'import avec la carte **Lieux de livraison** ou **Contacts**.

### L'export des factures ne produit aucun fichier

- « Aucune facture du … au … dans Sage » : aucune facture n'est datée de la période. Vérifiez les dates **Du** et **au**.
- « Lecture SQL de Sage non configurée » : faites configurer la carte **Connexion SQL (lecture seule)**.

### La fenêtre refuse de se fermer

Le message « Un traitement est en cours dans Sage. » s'affiche pendant un import ou un export. Attendez la fin du traitement, fermez le détail ou la fenêtre du résultat, puis l'application.

## 7.2 Assistance Altaïs

La carte en bas de la vue **Paramètres** donne les coordonnées de l'assistance.

![Assistance Altaïs](images/07-assistance-altais.png)

1. Centre d'aide Altaïs
2. Téléphone de l'assistance

Selon la question :

- pour un fichier {ERP} absent ou à corriger, voyez avec la personne qui gère {ERP} ;
- pour le paramétrage, les droits sur les dossiers ou l'import automatique, voyez avec l'administrateur du serveur Sage ;
- pour un message incompris ou un fonctionnement anormal, contactez Altaïs : centre d'aide help.altais.fr, téléphone 02 38 72 50 50.

Avant d'appeler, notez :

- la version de l'application, dans **Paramètres**, carte **Environnement** ;
- le message exact affiché ;
- la date et l'heure du traitement, visibles dans **Exécutions récentes**.
