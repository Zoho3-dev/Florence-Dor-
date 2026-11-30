using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using ClosedXML.Excel;
using FlorenceDore.Connecteur.Excel;
using FlorenceDore.Connecteur.Sage;
using Objets100cLib;

namespace FlorenceDore.Connecteur.Import
{
    /// <summary>
    /// Palier 2 — documents de vente Flowork (onglets F_DOCENTETE et F_DOC_LIGNES VENTES, dictionnaire du 26/11/2026)
    /// importés en bons de livraison de vente (DO_Type = 3) au statut « À facturer » (DO_Statut = 2) :
    /// Flowork ne peut pas garantir une numérotation de facture continue, l'utilisatrice transforme les BL en
    /// factures dans Sage, qui numérote. Un document = une entête + toutes ses lignes, créé d'un bloc (processus
    /// IPMDocument transactionnel) ou rejeté en entier.
    /// </summary>
    /// <summary>Document déjà présent dans Sage (anti-doublon) : signalé « déjà importé », pas en erreur.</summary>
    public sealed class DocumentDejaImporteException : InvalidOperationException
    {
        public DocumentDejaImporteException(string message) : base(message) { }
    }

    public static class DocumentVenteImport
    {
        public const string Libelle = "Documents de vente";

        /// <summary>Colonnes de l'onglet F_DOCENTETE, dans l'ordre du dictionnaire (32).</summary>
        public static readonly ChampSpec[] ChampsEntete =
        {
            ChampSpec.Entier("DO_Domaine", true, 0),
            ChampSpec.Entier("DO_Type", true, 3),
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
            // Longueur SQL réelle (25) tant qu'Altaïs n'a pas tranché entre 25 et 69 (question F4 de Flowork).
            ChampSpec.Texte("DO_InformationLibre01", 25),
            ChampSpec.Texte("DO_InformationLibre02", 25),
            ChampSpec.Texte("DO_InformationLibre03", 25),
            ChampSpec.Texte("DO_InformationLibre04", 25),
            ChampSpec.Entier("DO_Statut", false, 2),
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
            ChampSpec.Entier("DO_Type", true, 3),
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

        /// <summary>Contrôles propres aux entêtes, en plus du format (dates de période, préfixe).</summary>
        public static List<string> ControlerEntete(LigneExcel entete)
        {
            var erreurs = new List<string>();
            DateTime? debut = Date(entete, "DO_DebutPeriod");
            DateTime? fin = Date(entete, "DO_FinPeriod");
            if (entete.Entier("DO_Period") == 2 && (debut == null || fin == null))
                erreurs.Add("DO_Period = 2 : DO_DebutPeriod et DO_FinPeriod obligatoires");
            if (debut != null && fin != null && fin < debut)
                erreurs.Add("DO_FinPeriod antérieure à DO_DebutPeriod");
            return erreurs;
        }

        /// <summary>Contrôles propres aux lignes, en plus du format (quantité, remise, taxe 20 %).</summary>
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
            if (taxe.HasValue && Math.Abs(taxe.Value - 20) > 0.0001)
                erreurs.Add("DL_Taxe1 : seule la TVA à 20 % est traitée");
            return erreurs;
        }

        /// <summary>Date d'une cellule (format lu par <see cref="LigneExcel"/>), null si vide ou illisible.</summary>
        public static DateTime? Date(LigneExcel ligne, string champ)
        {
            string texte = ligne.Texte(champ);
            DateTime date;
            return texte != null && DateTime.TryParse(texte, CultureInfo.GetCultureInfo("fr-FR"), DateTimeStyles.None, out date)
                ? date : (DateTime?)null;
        }

        /// <summary>Résultat d'un bon de livraison créé, relu dans Sage pour le fichier retour.</summary>
        public sealed class BonCree
        {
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
        /// Crée le bon de livraison dans Sage, d'un bloc : tous les contrôles d'existence d'abord, puis le processus
        /// IPMDocument (entête et lignes) qui n'écrit rien si une ligne est refusée. Lève une exception explicite sinon.
        /// </summary>
        public static BonCree Creer(LigneExcel entete, IList<LigneExcel> lignes, SageConnexion sage, ContexteSql sql, string[] infosLibres)
        {
            string piece = entete.Texte("DO_Piece");
            string tiers = entete.Texte("DO_Tiers");
            var compta = sage.Compta;
            var gescom = sage.Gescom;

            // 1. Anti-doublon : BL encore présent, ou numéro déjà connu de Sage (document de vente, BL déjà facturé).
            if (gescom.FactoryDocumentVente.ExistPiece(DocumentType.DocumentTypeVenteLivraison, piece))
                throw new DocumentDejaImporteException("Déjà importé : le bon de livraison " + piece + " existe dans Sage (non modifié).");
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
            IPMDocument process = gescom.CreateProcess_Document(DocumentType.DocumentTypeVenteLivraison);
            var document = (IBODocumentVente3)process.Document;
            document.SetDefaultClient(client);
            document.DO_Piece = piece;
            document.DO_Date = Date(entete, "DO_Date").Value;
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
            DateTime? livraison = Date(entete, "DO_DateLivrRealisee");
            if (livraison.HasValue) document.DO_DateLivrRealisee = livraison.Value;
            if (periodicite != null) document.Periodicite = periodicite;
            document.DO_Statut = DocumentStatutType.DocumentStatutTypeAPrepare; // 2 = « À facturer » pour un BL
            string deviseRetiree = AppliquerDevise(document, entete, tiers, remarques);

            for (int i = 0; i < 3; i++)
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
            if (entete.Texte("DO_InformationLibre04") != null)
                remarques.Add("DO_InformationLibre04 non importée (contenu à préciser)");

            DateTime? debut = Date(entete, "DO_DebutPeriod");
            DateTime? fin = Date(entete, "DO_FinPeriod");
            if (debut.HasValue || fin.HasValue)
            {
                // Champs natifs de la facture électronique, absents de l'interop V12.0 du poste de développement :
                // écrits par IDispatch si les Objets Métiers installés les exposent, jamais en SQL.
                bool ecrits = (!debut.HasValue || EcrireParNom(document, "DO_DebutPeriod", debut.Value))
                              & (!fin.HasValue || EcrireParNom(document, "DO_FinPeriod", fin.Value));
                if (!ecrits) remarques.Add("Dates de période non écrites (non exposées par les Objets Métiers installés)");
            }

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
                    EcrireRemise(ligneDoc, remise.Value, ligne.Entier("DL_Remise01REM_Type") ?? 0);
                ControlerTaxe(ligneDoc, ligne, remarques);
            }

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
            process.Process();

            // 4. Relecture pour le fichier retour (totaux, heure).
            var cree = new BonCree();
            cree.Remarques.AddRange(remarques);
            try
            {
                IBODocumentVente3 bl = gescom.FactoryDocumentVente.ReadPiece(DocumentType.DocumentTypeVenteLivraison, piece);
                cree.TotalHT = bl.DO_TotalHT;
                cree.TotalHTNet = bl.DO_TotalHTNet;
                cree.TotalTTC = bl.DO_TotalTTC;
                cree.NetAPayer = bl.DO_NetAPayer;
                cree.Heure = bl.DO_Heure;
                if (bl.Devise != null)
                    cree.Remarques.Add("ATTENTION : BL enregistré avec une devise (" + bl.Devise.D_Intitule + ") alors que DO_Devise = 0 : à corriger dans Sage.");
            }
            catch (Exception ex)
            {
                cree.Remarques.Add("BL créé, relecture des totaux impossible : " + ex.Message);
            }
            return cree;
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
            foreach (IBOClientLivraison3 lieu in client.FactoryClientLivraison.List)
                if (string.Equals(lieu.LI_Intitule, intitule, StringComparison.OrdinalIgnoreCase))
                    return lieu;
            throw new InvalidOperationException("Lieu de livraison « " + intitule + " » (LI_No " + numero + ") introuvable sur le client " + tiers + ".");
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
            int position = 0;
            foreach (IBPPeriodicite periodicite in gescom.FactoryPeriodicite.List)
                if (++position == indice.Value) return periodicite;
            throw new InvalidOperationException("Périodicité n° " + indice + " inexistante dans Sage (Paramètres société > Périodicités).");
        }

        /// <summary>
        /// TVA à 20 % (taux en %) seule traitée : la taxe calculée par Sage doit correspondre. Le type de taxe (débit,
        /// encaissement…) est celui du code taxe Sage : un DL_TypeTaxe1 différent est signalé, pas rejeté
        /// (ex. code 4 de FLORENCE_DORE = TVA sur encaissements, règle des prestations de services).
        /// </summary>
        private static void ControlerTaxe(IBODocumentVenteLigne3 ligneDoc, LigneExcel ligne, List<string> remarques)
        {
            IBOTaxe3 taxe;
            try { taxe = ligneDoc.Taxe[1]; }
            catch { taxe = null; }
            if (taxe == null)
                throw new InvalidOperationException("Ligne " + ligne.Numero + " : aucune taxe sur l'article " + ligne.Texte("AR_Ref") + " (TVA à 20 % attendue).");
            if (Math.Abs(taxe.TA_Taux - 20) > 0.0001 || taxe.TA_TTaux != TaxeTauxType.TaxeTauxTypePourcent)
                throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                    "Ligne {0} : taxe {1} à {2} au lieu de la TVA à 20 %.", ligne.Numero, taxe.TA_Code, taxe.TA_Taux));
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
                    + " impossible à retirer du BL (DO_Devise = 0 attendu, document en euros) : dans Sage, mettre Devise = « Aucune » sur la fiche client.");
            remarques.Add("Devise « " + intitule + " » de la fiche client " + tiers + " ignorée : BL en euros (DO_Devise = 0). Fiche client à corriger dans Sage.");
            return intitule;
        }

        /// <summary>
        /// Remise 1 de la ligne, écrite par son type et sa valeur (DL_Remise01REM_Type : 0 montant, 1 pourcentage, 2 unité).
        /// Le texte n'est pas fiable : FromString(« 15 ») est lu par Sage comme 15 %, ce qui transformait une remise
        /// en montant en pourcentage (constaté sur le serveur le 30/11/2026). Le texte ne sert qu'à créer l'élément de remise.
        /// Relecture : si Sage ne garde pas le type ou la valeur demandés, le document est rejeté plutôt que créé avec un
        /// montant faux.
        /// </summary>
        private static void EcrireRemise(IBODocumentVenteLigne3 ligneDoc, double valeur, int type)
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
                    "Remise de la ligne {0} non appliquée comme demandé (valeur {1}, type {2}) : Sage a gardé {3}.",
                    ligneDoc.Article != null ? ligneDoc.Article.AR_Ref : "?", valeur, type,
                    relue == null ? "aucune remise" : relue.REM_Valeur + " de type " + (int)relue.REM_Type));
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
