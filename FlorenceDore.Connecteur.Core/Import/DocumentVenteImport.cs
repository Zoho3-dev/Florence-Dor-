using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using FlorenceDore.Connecteur.Excel;
using FlorenceDore.Connecteur.Sage;
using Objets100cLib;

namespace FlorenceDore.Connecteur.Import
{
    /// <summary>Document déjà présent dans Sage (anti-doublon) : signalé « déjà importé », pas en erreur.</summary>
    public sealed class DocumentDejaImporteException : InvalidOperationException
    {
        public DocumentDejaImporteException(string message) : base(message) { }
    }

    /// <summary>
    /// Palier 2 — documents de vente Flowork (onglets F_DOCENTETE et F_DOC_LIGNES VENTES).
    /// Réunion du 01/12/2026 : DO_Type obligatoire, 3 = bon de livraison (cas normal : l'utilisatrice le transforme en
    /// facture dans Sage) ou 6 = facture ; jamais 7 (comptabilisée). DO_Statut = numéro 0, 1 ou 2 (libellés paramétrés
    /// dans Sage), 2 si vide. La TVA des lignes est celle que Sage calcule (catégorie comptable du client + article) :
    /// lignes à 0 % comprises. Un document = une entête + toutes ses lignes, créé d'un bloc (processus IPMDocument
    /// transactionnel) ou rejeté en entier.
    /// </summary>
    public static class DocumentVenteImport
    {
        public const string Libelle = "Documents de vente";

        /// <summary>DO_Type importables : bon de livraison et facture (la facture comptabilisée, 7, n'est qu'exportée).</summary>
        public const int TypeBonLivraison = 3;
        public const int TypeFacture = 6;

        /// <summary>Colonnes de l'onglet F_DOCENTETE, dans l'ordre du dictionnaire (32).</summary>
        public static readonly ChampSpec[] ChampsEntete =
        {
            ChampSpec.Entier("DO_Domaine", true, 0),
            ChampSpec.Entier("DO_Type", true, TypeBonLivraison, TypeFacture),
            ChampSpec.Texte("DO_Piece", 13, obligatoire: true, majuscules: true),
            ChampSpec.Date("DO_Date", obligatoire: true),
            ChampSpec.Texte("DO_Ref", 17),
            ChampSpec.Texte("DO_Tiers", 17, obligatoire: true, majuscules: true),
            ChampSpec.Entier("DO_Period", false, 1, 2),
            ChampSpec.Entier("DO_Devise", false, 0),
            ChampSpec.Entier("LI_No"),
            ChampSpec.Texte("CT_NumPayeur", 17, majuscules: true),
            ChampSpec.Texte("DO_Coord01", 25),
            ChampSpec.Texte("DO_Coord02", 25),
            ChampSpec.Texte("DO_Coord03", 25),
            ChampSpec.Texte("DO_Coord04", 25),
            ChampSpec.Date("DO_DebutPeriod"),
            ChampSpec.Date("DO_FinPeriod"),
            // 69 caractères (réunion du 01/12/2026) : les informations libres de document Sage sont créées à 69.
            // DO_Coord01 à 04 restent à 25 (champs repris par la facture électronique) : plus long = rejet, jamais tronqué.
            ChampSpec.Texte("DO_InformationLibre01", 69),
            ChampSpec.Texte("DO_InformationLibre02", 69),
            ChampSpec.Texte("DO_InformationLibre03", 69),
            ChampSpec.Texte("DO_InformationLibre04", 69),
            ChampSpec.Entier("DO_Statut", false, 0, 1, 2),
            ChampSpec.Retour("DO_Heure"),
            ChampSpec.Texte("DO_Contact", 35),
            ChampSpec.Date("DO_DateLivrRealisee"),
            ChampSpec.Retour("DO_PieceOrig"),
            ChampSpec.Retour("DO_EStatut"),
            ChampSpec.Retour("DO_TotalHT"),
            ChampSpec.Retour("DO_DocType"),
            ChampSpec.Retour("DO_TotalHTNet"),
            ChampSpec.Retour("DO_TotalTTC"),
            ChampSpec.Retour("DO_NetAPayer"),
            ChampSpec.Retour("DO_MontantRegle")
        };

        /// <summary>Colonnes de l'onglet F_DOC_LIGNES VENTES, dans l'ordre du dictionnaire (13).</summary>
        public static readonly ChampSpec[] ChampsLignes =
        {
            ChampSpec.Entier("DO_Domaine", true, 0),
            ChampSpec.Entier("DO_Type", true, TypeBonLivraison, TypeFacture),
            ChampSpec.Texte("CT_Num", 17, obligatoire: true, majuscules: true),
            ChampSpec.Texte("DO_Piece", 13, obligatoire: true, majuscules: true),
            ChampSpec.Texte("AR_Ref", 18, obligatoire: true, majuscules: true),
            ChampSpec.Texte("DL_Design", 69),
            ChampSpec.Decimal("DL_Qte", obligatoire: true),
            ChampSpec.Decimal("DL_Remise01REM_Valeur"),
            ChampSpec.Entier("DL_Remise01REM_Type", false, 0, 1, 2),
            ChampSpec.Decimal("DL_PrixUnitaire"),
            ChampSpec.Decimal("DL_Taxe1"),
            ChampSpec.Entier("DL_TypeTaux1", false, 0),
            // Indicatif : le type réel (débit, encaissement…) est celui du code taxe Sage de l'article.
            ChampSpec.Entier("DL_TypeTaxe1", false, 0, 1, 2, 3, 4, 5, 6)
        };

        /// <summary>Contrôles propres aux entêtes, en plus du format : dates de début et de fin de période.</summary>
        public static List<string> ControlerEntete(LigneExcel entete)
        {
            var erreurs = new List<string>();
            DateTime? debut = entete.Date("DO_DebutPeriod");
            DateTime? fin = entete.Date("DO_FinPeriod");
            if (entete.Entier("DO_Period") == 2 && (debut == null || fin == null))
                erreurs.Add("DO_Period = 2 : DO_DebutPeriod et DO_FinPeriod obligatoires");
            if (debut != null && fin != null && fin < debut)
                erreurs.Add("DO_FinPeriod antérieure à DO_DebutPeriod");
            return erreurs;
        }

        /// <summary>
        /// Contrôles propres aux lignes, en plus du format (quantité, remise, taux de taxe). Tous les taux sont acceptés
        /// depuis le 01/12/2026 (lignes à 0 % pour l'export et l'intracommunautaire) : la TVA réelle est celle que Sage
        /// calcule, comparée à DL_Taxe1 à la création (<see cref="ControlerTaxe"/>).
        /// </summary>
        public static List<string> ControlerLigne(LigneExcel ligne)
        {
            var erreurs = new List<string>();
            double? qte = ligne.Decimal("DL_Qte");
            if (qte.HasValue && qte.Value == 0) erreurs.Add("DL_Qte : quantité nulle");
            double? remise = ligne.Decimal("DL_Remise01REM_Valeur");
            if (remise.HasValue && remise.Value < 0) erreurs.Add("DL_Remise01REM_Valeur : remise négative");
            if (ligne.Entier("DL_Remise01REM_Type") == 1 && remise.HasValue && remise.Value > 100)
                erreurs.Add("DL_Remise01REM_Valeur : remise supérieure à 100 %");
            double? taxe = ligne.Decimal("DL_Taxe1");
            if (taxe.HasValue && (taxe.Value < 0 || taxe.Value > 100))
                erreurs.Add("DL_Taxe1 : taux de taxe impossible (" + taxe.Value.ToString(CultureInfo.InvariantCulture) + " %)");
            return erreurs;
        }

        /// <summary>Résultat d'un document créé (BL ou facture), relu dans Sage pour le fichier retour.</summary>
        public sealed class BonCree
        {
            /// <summary>Ce qui a été créé, pour la remarque du fichier retour (ex. « BL créé au statut À facturer »).</summary>
            public string Description { get; set; }
            public double? TotalHT { get; set; }
            public double? TotalHTNet { get; set; }
            public double? TotalTTC { get; set; }
            public double? NetAPayer { get; set; }
            public DateTime? Heure { get; set; }
            /// <summary>Informations non bloquantes (ex. dates de période non écrites).</summary>
            public List<string> Remarques { get; private set; }

            public BonCree() { Remarques = new List<string>(); }
        }

        /// <summary>Données de Sage lues en SQL (lecture seule) ; null quand la lecture n'est pas disponible.</summary>
        public sealed class ContexteSql
        {
            public HashSet<string> PiecesConnues { get; set; }
            public Dictionary<string, string> IntitulesLieux { get; set; }
        }

        /// <summary>
        /// Crée le document (BL si DO_Type = 3, facture si DO_Type = 6) dans Sage, d'un bloc : tous les contrôles
        /// d'existence d'abord, puis le processus IPMDocument (entête et lignes) qui n'écrit rien si une ligne est refusée.
        /// Lève une exception explicite sinon.
        /// </summary>
        public static BonCree Creer(LigneExcel entete, IList<LigneExcel> lignes, SageConnexion sage, ContexteSql sql, string[] infosLibres)
        {
            string piece = entete.Texte("DO_Piece");
            string tiers = entete.Texte("DO_Tiers");
            var compta = sage.Compta;
            var gescom = sage.Gescom;
            bool facture = (entete.Entier("DO_Type") ?? TypeBonLivraison) == TypeFacture;
            DocumentType typeSage = facture ? DocumentType.DocumentTypeVenteFacture : DocumentType.DocumentTypeVenteLivraison;
            string libelle = facture ? "la facture" : "le bon de livraison";

            // 1. Anti-doublon : document encore présent, ou numéro déjà connu de Sage (document de vente, BL déjà facturé).
            if (gescom.FactoryDocumentVente.ExistPiece(typeSage, piece))
                throw new DocumentDejaImporteException("Déjà importé : " + libelle + " " + piece + " existe dans Sage (non modifié).");
            if (sql != null && sql.PiecesConnues != null && sql.PiecesConnues.Contains(piece))
                throw new DocumentDejaImporteException("Déjà importé : le numéro " + piece + " est déjà utilisé dans Sage (document de vente ou BL déjà facturé ; non modifié).");

            // 2. Existence de tout ce que le document référence, avant toute écriture.
            if (!compta.FactoryClient.ExistNumero(tiers))
                throw new InvalidOperationException("Client " + tiers + " inexistant dans Sage.");
            IBOClient3 client = compta.FactoryClient.ReadNumero(tiers);

            IBOClient3 payeur = null;
            string numPayeur = entete.Texte("CT_NumPayeur");
            if (numPayeur != null && !string.Equals(numPayeur, tiers, StringComparison.OrdinalIgnoreCase))
            {
                if (!compta.FactoryClient.ExistNumero(numPayeur))
                    throw new InvalidOperationException("Compte payeur " + numPayeur + " inexistant dans Sage.");
                payeur = compta.FactoryClient.ReadNumero(numPayeur);
            }

            var remarques = new List<string>();
            IBOClientLivraison3 lieu = Lieu(client, tiers, entete.Entier("LI_No"), sql, remarques);
            string contact = Contact(client, entete.Texte("DO_Contact"));
            IBPPeriodicite periodicite = Periodicite(gescom, entete.Entier("DO_Period"));

            var articles = new List<IBOArticle3>();
            foreach (LigneExcel ligne in lignes)
            {
                string reference = ligne.Texte("AR_Ref");
                if (!gescom.FactoryArticle.ExistReference(reference))
                    throw new InvalidOperationException("Ligne " + ligne.Numero + " : article " + reference + " inexistant dans Sage.");
                articles.Add(gescom.FactoryArticle.ReadReference(reference));
            }

            // 3. Création d'un bloc par le processus de création de document (transactionnel).
            IPMDocument process = gescom.CreateProcess_Document(typeSage);
            var document = (IBODocumentVente3)process.Document;
            // Statut du fichier (0 saisi, 1 confirmé, 2 à facturer / à comptabiliser) ; vide → 2, comme avant.
            int statut = entete.Entier("DO_Statut") ?? 2;
            RemplirEntete(document, entete, piece, client, payeur, lieu, contact, periodicite, statut);
            string deviseRetiree = AppliquerDevise(document, entete, tiers, remarques);
            EcrireInfosLibresEtPeriode(document, entete, infosLibres, remarques);
            AjouterLignes(process, lignes, articles, remarques);
            VerifierAcceptation(process, tiers, deviseRetiree);
            process.Process();

            // 4. Relecture pour le fichier retour (totaux, heure).
            return RelireDocument(gescom, typeSage, piece, facture, statut, remarques);
        }

        /// <summary>Entête du document : client (valeurs par défaut), numéro, date, référence, coordonnées, payeur, lieu, contact, livraison, périodicité, statut.</summary>
        private static void RemplirEntete(IBODocumentVente3 document, LigneExcel entete, string piece, IBOClient3 client, IBOClient3 payeur,
            IBOClientLivraison3 lieu, string contact, IBPPeriodicite periodicite, int statut)
        {
            document.SetDefaultClient(client);
            document.DO_Piece = piece;
            document.DO_Date = entete.Date("DO_Date").Value;
            string referenceExterne = entete.Texte("DO_Ref");
            if (referenceExterne != null) document.DO_Ref = referenceExterne;
            for (short i = 1; i <= 4; i++)
            {
                string coord = entete.Texte("DO_Coord0" + i);
                if (coord != null) document.DO_Coord[i] = coord;
            }
            if (payeur != null) document.TiersPayeur = (IBOTiersPart3)payeur;
            if (lieu != null) document.LieuLivraison = lieu;
            if (contact != null) document.DO_Contact = contact;
            DateTime? livraison = entete.Date("DO_DateLivrRealisee");
            if (livraison.HasValue) document.DO_DateLivrRealisee = livraison.Value;
            if (periodicite != null) document.Periodicite = periodicite;
            document.DO_Statut = (DocumentStatutType)statut;
        }

        /// <summary>Informations libres de document (DO_InformationLibre01 à 04) puis dates de période, écrites si renseignées.</summary>
        private static void EcrireInfosLibresEtPeriode(IBODocumentVente3 document, LigneExcel entete, string[] infosLibres, List<string> remarques)
        {
            // Quatre informations libres de document (DO_InformationLibre01 à 04), noms Sage pris dans les paramètres.
            for (int i = 0; i < 4 && i < infosLibres.Length; i++)
            {
                string valeur = entete.Texte("DO_InformationLibre0" + (i + 1));
                if (valeur == null) continue;
                try
                {
                    document.InfoLibre[infosLibres[i]] = valeur;
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException("Information libre de document « " + infosLibres[i]
                        + " » introuvable dans Sage (Paramètres société > Gestion commerciale > Informations libres) : " + ex.Message, ex);
                }
            }

            DateTime? debut = entete.Date("DO_DebutPeriod");
            DateTime? fin = entete.Date("DO_FinPeriod");
            if (debut.HasValue || fin.HasValue)
            {
                // Champs natifs de la facture électronique, absents de l'interop V12.0 du poste de développement :
                // écrits par IDispatch si les Objets Métiers installés les exposent, jamais en SQL.
                bool ecrits = (!debut.HasValue || EcrireParNom(document, "DO_DebutPeriod", debut.Value))
                              & (!fin.HasValue || EcrireParNom(document, "DO_FinPeriod", fin.Value));
                if (!ecrits) remarques.Add("Dates de période non écrites (non exposées par les Objets Métiers installés)");
            }
        }

        /// <summary>Ajoute les lignes au processus dans l'ordre du fichier (article, quantité, désignation, prix, remise) et contrôle leur TVA.</summary>
        private static void AjouterLignes(IPMDocument process, IList<LigneExcel> lignes, List<IBOArticle3> articles, List<string> remarques)
        {
            for (int i = 0; i < lignes.Count; i++)
            {
                LigneExcel ligne = lignes[i];
                var ligneDoc = (IBODocumentVenteLigne3)process.AddArticle(articles[i], ligne.Decimal("DL_Qte").Value);
                string design = ligne.Texte("DL_Design");
                if (design != null) ligneDoc.DL_Design = design;
                double? prix = ligne.Decimal("DL_PrixUnitaire");
                if (prix.HasValue) ligneDoc.DL_PrixUnitaire = prix.Value;
                double? remise = ligne.Decimal("DL_Remise01REM_Valeur");
                if (remise.HasValue && remise.Value > 0)
                    EcrireRemise(ligneDoc, ligne.Numero, remise.Value, ligne.Entier("DL_Remise01REM_Type") ?? 0);
                ControlerTaxe(ligneDoc, ligne, remarques);
            }
        }

        /// <summary>Vérifie que Sage accepte le document (CanProcess), sinon lève une exception qui reprend ses erreurs.</summary>
        private static void VerifierAcceptation(IPMDocument process, string tiers, string deviseRetiree)
        {
            if (!process.CanProcess)
            {
                var erreurs = new List<string>();
                foreach (IFailInfo erreur in process.Errors)
                    erreurs.Add(erreur.Text);
                string message = "Sage refuse le document : " + string.Join(" ; ", erreurs.Where(e => !string.IsNullOrWhiteSpace(e)));
                if (deviseRetiree != null)
                    message += " — La fiche client " + tiers + " porte la devise « " + deviseRetiree + " » : dans Sage, mettre "
                        + "Devise = « Aucune » sur la fiche client, puis relancer l'import.";
                throw new InvalidOperationException(message);
            }
        }

        /// <summary>Résultat pour le fichier retour : description et remarques, puis totaux et heure relus dans Sage.</summary>
        private static BonCree RelireDocument(BSCIALApplication100c gescom, DocumentType typeSage, string piece, bool facture, int statut, List<string> remarques)
        {
            var cree = new BonCree();
            cree.Description = (facture ? "Facture créée" : "BL créé") + " au statut « " + LibelleStatut(facture, statut) + " »";
            cree.Remarques.AddRange(remarques);
            try
            {
                IBODocumentVente3 doc = gescom.FactoryDocumentVente.ReadPiece(typeSage, piece);
                cree.TotalHT = doc.DO_TotalHT;
                cree.TotalHTNet = doc.DO_TotalHTNet;
                cree.TotalTTC = doc.DO_TotalTTC;
                cree.NetAPayer = doc.DO_NetAPayer;
                cree.Heure = doc.DO_Heure;
                if (doc.Devise != null)
                    cree.Remarques.Add("ATTENTION : document enregistré avec une devise (" + doc.Devise.D_Intitule + ") alors que DO_Devise = 0 : à corriger dans Sage.");
            }
            catch (Exception ex)
            {
                cree.Remarques.Add("Document créé, relecture des totaux impossible : " + ex.Message);
            }
            return cree;
        }

        /// <summary>Libellé Sage du statut : 0 Saisi, 1 Confirmé, 2 À facturer (BL) ou À comptabiliser (facture).</summary>
        public static string LibelleStatut(bool facture, int statut)
        {
            switch (statut)
            {
                case 0: return facture ? "Saisie" : "Saisi";
                case 1: return facture ? "Confirmée" : "Confirmé";
                default: return facture ? "À comptabiliser" : "À facturer";
            }
        }

        /// <summary>
        /// Lieu de livraison : LI_No renseigné → lieu de ce client portant ce numéro (intitulé lu en SQL, LI_No n'étant
        /// pas exposé par les Objets Métiers) ; vide → lieu principal du client.
        /// </summary>
        private static IBOClientLivraison3 Lieu(IBOClient3 client, string tiers, int? numero, ContexteSql sql, List<string> remarques)
        {
            if (!numero.HasValue)
            {
                try { return client.LivraisonPrincipal; }
                catch
                {
                    remarques.Add("Client sans lieu de livraison principal : lieu par défaut de Sage");
                    return null;
                }
            }

            if (sql == null || sql.IntitulesLieux == null)
                throw new InvalidOperationException("LI_No " + numero + " renseigné, mais la lecture SQL de Sage n'est pas disponible pour retrouver le lieu.");
            string intitule;
            if (!sql.IntitulesLieux.TryGetValue(SageSql.Cle(tiers, numero.Value.ToString(CultureInfo.InvariantCulture)), out intitule))
                throw new InvalidOperationException("Lieu de livraison LI_No " + numero + " inexistant pour le client " + tiers + ".");
            return LieuLivraisonImport.Trouver(client, intitule)
                ?? throw new InvalidOperationException("Lieu de livraison « " + intitule + " » (LI_No " + numero + ") introuvable sur le client " + tiers + ".");
        }

        /// <summary>Contact du document : doit être un contact du client (nom, ou « nom prénom »).</summary>
        private static string Contact(IBOClient3 client, string contact)
        {
            if (contact == null) return null;
            foreach (IBOTiersContact3 c in client.FactoryTiersContact.List)
            {
                string nom = (c.Nom ?? string.Empty).Trim();
                string complet = (nom + " " + (c.Prenom ?? string.Empty).Trim()).Trim();
                if (string.Equals(contact.Trim(), nom, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(contact.Trim(), complet, StringComparison.OrdinalIgnoreCase))
                    return contact.Trim();
            }
            throw new InvalidOperationException("Contact « " + contact + " » inexistant parmi les contacts du client.");
        }

        /// <summary>Périodicité d'indice DO_Period (1 = première de la liste Sage), null si non renseignée.</summary>
        private static IBPPeriodicite Periodicite(BSCIALApplication100c gescom, int? indice)
        {
            if (!indice.HasValue) return null;
            return SageConnexion.ElementDeRang<IBPPeriodicite>(gescom.FactoryPeriodicite.List, indice.Value)
                ?? throw new InvalidOperationException("Périodicité n° " + indice + " inexistante dans Sage (Paramètres société > Périodicités).");
        }

        /// <summary>
        /// TVA déterminée par Sage (catégorie comptable du client × paramétrage comptable de l'article ou de sa famille) :
        /// 20 %, 0 % (export, intracommunautaire, exonération) ou tout autre taux paramétré ; le connecteur n'impose aucun
        /// taux (réunion du 01/12/2026). DL_Taxe1 renseigné → il doit correspondre au taux appliqué par Sage (aucune taxe
        /// = 0 %), sinon le document est rejeté avec une explication. Le type de taxe (débit, encaissement…) est celui du
        /// code taxe Sage : un DL_TypeTaxe1 différent est signalé, pas rejeté (ex. code 4 de FLORENCE_DORE = TVA sur
        /// encaissements, règle des prestations de services).
        /// </summary>
        private static void ControlerTaxe(IBODocumentVenteLigne3 ligneDoc, LigneExcel ligne, List<string> remarques)
        {
            // Taxe illisible : comptée comme « aucune taxe » (comportement d'origine), mais dite telle dans les messages.
            // Ce que les Objets Métiers renvoient pour une ligne sans taxe (null ou exception) reste à observer sur le serveur.
            IBOTaxe3 taxe;
            string lectureImpossible = null;
            try { taxe = ligneDoc.Taxe[1]; }
            catch (Exception ex) { taxe = null; lectureImpossible = ex.Message.Trim(); }
            double? attendu = ligne.Decimal("DL_Taxe1");
            string article = ligne.Texte("AR_Ref");

            if (taxe != null && taxe.TA_TTaux != TaxeTauxType.TaxeTauxTypePourcent)
            {
                if (attendu.HasValue)
                    throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                        "Ligne {0} : la taxe {1} appliquée par Sage à l'article {2} n'est pas un pourcentage : DL_Taxe1 = {3} % ne peut pas être contrôlé.",
                        ligne.Numero, taxe.TA_Code, article, attendu.Value));
                return;
            }

            double tauxSage = taxe == null ? 0 : taxe.TA_Taux;
            string appliquee = taxe != null
                ? string.Format(CultureInfo.InvariantCulture, "la taxe {0} à {1} %", taxe.TA_Code, tauxSage)
                : lectureImpossible == null ? "aucune taxe (0 %)" : "une taxe illisible (" + lectureImpossible + ")";
            if (attendu.HasValue && Math.Abs(tauxSage - attendu.Value) > 0.0001)
                throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                    "Ligne {0} : TVA à {1} % attendue (DL_Taxe1), mais Sage applique {2} à l'article {3} pour ce client. "
                    + "Vérifier la catégorie comptable du client et le paramétrage comptable de l'article (ou de sa famille) dans Sage.",
                    ligne.Numero, attendu.Value, appliquee, article));
            if (taxe == null)
            {
                string sansTaxe = lectureImpossible == null
                    ? "Article " + article + " sans TVA pour ce client (0 %, selon Sage)"
                    : "Article " + article + " : TVA de Sage illisible (" + lectureImpossible + "), comptée à 0 %";
                if (!remarques.Contains(sansTaxe)) remarques.Add(sansTaxe);
                return;
            }

            int? type = ligne.Entier("DL_TypeTaxe1");
            string remarque = "TVA " + taxe.TA_Code + " de Sage de type " + (int)taxe.TA_Type + " (DL_TypeTaxe1 = " + type + " ignoré)";
            if (type.HasValue && (int)taxe.TA_Type != type.Value && !remarques.Contains(remarque))
                remarques.Add(remarque);
        }

        /// <summary>
        /// Devise du BL : le fichier n'accepte que DO_Devise = 0 (euro, monnaie de tenue), le BL est donc créé sans devise.
        /// Sans cette écriture, le BL gardait la devise recopiée de la fiche client par SetDefaultClient : franc français
        /// (devise n° 1) sur d'anciennes fiches de FLORENCE_DORE (CELINE, LVMH, Crédit Agricole ; constaté le 30/11/2026).
        /// Appelée après le client et le payeur (qui recopient leurs valeurs par défaut) et avant les lignes (prix calculés
        /// selon la devise). Le cours recopié avec la devise (6,55957 pour le franc) est remis à 0 : un document sans devise
        /// mais avec un cours est refusé par Sage (« Erreur de cohérence … Entête de document », constaté le 30/11/2026).
        /// Si Sage garde une devise malgré tout, le document est rejeté.
        /// Retourne l'intitulé de la devise retirée (pour expliquer un éventuel refus de Sage), null si rien n'a été retiré.
        /// </summary>
        private static string AppliquerDevise(IBODocumentVente3 document, LigneExcel entete, string tiers, List<string> remarques)
        {
            if ((entete.Entier("DO_Devise") ?? 0) != 0) return null;   // impossible aujourd'hui (seul 0 est accepté)
            IBPDevise2 deviseFiche = document.Devise;
            if (deviseFiche == null) return null;

            string intitule;
            try { intitule = deviseFiche.D_Intitule; }
            catch { intitule = "?"; }
            document.Devise = null;
            if (document.DO_Cours != 0) document.DO_Cours = 0;
            if (document.Devise != null)
                throw new InvalidOperationException("Devise « " + intitule + " » de la fiche client " + tiers
                    + " impossible à retirer du document (DO_Devise = 0 attendu, document en euros) : dans Sage, mettre Devise = « Aucune » sur la fiche client.");
            remarques.Add("Devise « " + intitule + " » de la fiche client " + tiers + " ignorée : document en euros (DO_Devise = 0). Fiche client à corriger dans Sage.");
            return intitule;
        }

        /// <summary>
        /// Remise 1 de la ligne, écrite par son type et sa valeur (DL_Remise01REM_Type : 0 montant, 1 pourcentage, 2 unité).
        /// Le texte n'est pas fiable : FromString(« 15 ») est lu par Sage comme 15 %, ce qui transformait une remise
        /// en montant en pourcentage (constaté sur le serveur le 30/11/2026). Le texte ne sert qu'à créer l'élément de remise.
        /// Relecture : si Sage ne garde pas le type ou la valeur demandés, le document est rejeté plutôt que créé avec un
        /// montant faux.
        /// </summary>
        private static void EcrireRemise(IBODocumentVenteLigne3 ligneDoc, int numeroLigne, double valeur, int type)
        {
            RemiseType attendu = type == 1 ? RemiseType.RemiseTypePourcent
                : type == 2 ? RemiseType.RemiseTypeUnite
                : RemiseType.RemiseTypeMontant;

            IRemise2 remises = ligneDoc.Remise;
            remises.FromString(valeur.ToString("0.####", CultureInfo.CurrentCulture) + "%");
            IRemiseElem2 element = remises.Remise[1];
            element.REM_Type = attendu;
            element.REM_Valeur = valeur;
            remises.Remise[1] = element;
            ligneDoc.Remise = remises;

            IRemiseElem2 relue = ligneDoc.Remise.Remise[1];
            if (relue == null || relue.REM_Type != attendu || Math.Abs(relue.REM_Valeur - valeur) > 0.000001)
                throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                    "Ligne {0} : remise non appliquée comme demandé (valeur {1}, type {2}) : Sage a gardé {3}.",
                    numeroLigne, valeur, type,
                    relue == null ? "aucune remise" : string.Format(CultureInfo.InvariantCulture, "{0} de type {1}", relue.REM_Valeur, (int)relue.REM_Type)));
        }

        /// <summary>Écrit une propriété par son nom (IDispatch) ; false si les Objets Métiers installés ne l'exposent pas.</summary>
        private static bool EcrireParNom(object objetCom, string propriete, object valeur)
        {
            try
            {
                objetCom.GetType().InvokeMember(propriete, BindingFlags.SetProperty, null, objetCom, new[] { valeur }, CultureInfo.InvariantCulture);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
