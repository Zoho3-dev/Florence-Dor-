/*
 * ---------------------------------------------------------------------------
 * Fichier : Demo/ClasseurFictif.cs
 * Rôle : Classeur fictif (celui que l'ERP dépose) des captures du guide.
 * Responsabilité : Écrire, avec ClosedXML, un classeur aux onglets et aux en-têtes exacts du moteur, rempli de données
 *   manifestement inventées, avec ou sans erreurs volontaires.
 * Utilité : Montrer de vrais rejets du moteur (simulation) sans aucune donnée réelle : le dépôt est public.
 * Interactions : DonneesDemo ; TraitementClasseur.Imports et DocumentVenteImport du Core (noms et ordre des colonnes).
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Linq;
using ClosedXML.Excel;
using FlorenceDore.Connecteur.Config;
using FlorenceDore.Connecteur.Import;

namespace FlorenceDore.Connecteur.Outils.CapturesGuide
{
    /// <summary>Contenu du classeur fictif.</summary>
    internal enum VarianteClasseur
    {
        /// <summary>Premier envoi : référentiels et trois bons de livraison ; un e-mail de contact trop long.</summary>
        PremierEnvoi,
        /// <summary>Envoi suivant : e-mail corrigé, un bon de livraison et une facture de plus.</summary>
        Correction,
        /// <summary>Envoi suivant avec des erreurs volontaires, dont un en-tête faux dans l'onglet des lieux.</summary>
        AvecErreurs,
        /// <summary>
        /// Après l'envoi corrigé, pour une démonstration courte : un code postal, un e-mail et un prix faux, deux nouveaux
        /// bons de livraison (l'un valide, l'autre au contact d'un autre client) et des lignes sans entête.
        /// </summary>
        QuelquesErreurs
    }

    /// <summary>
    /// Données inventées : noms d'entreprises manifestement fictifs, e-mails en @example.com, téléphones dans les plages
    /// réservées à la fiction par l'ARCEP (01 99 00 xx xx, 06 39 98 xx xx). Les colonnes viennent du moteur lui-même :
    /// le classeur reste conforme si le dictionnaire évolue.
    /// </summary>
    internal static class ClasseurFictif
    {
        /// <summary>Pièces du premier envoi, puis pièces ajoutées par l'envoi suivant.</summary>
        public static readonly string[] PiecesPremierEnvoi = { "BLDEMO0001", "BLDEMO0002", "BLDEMO0003" };
        public static readonly string[] PiecesEnvoiSuivant = { "BLDEMO0004", "FADEMO0001" };

        /// <summary>Colonne renommée dans la variante avec erreurs : l'onglet des lieux est rejeté pour en-têtes non conformes.</summary>
        public const string ColonneFausse = "LI_CodePostale";

        public static void Ecrire(string chemin, Parametres p, VarianteClasseur variante)
        {
            DateTime aujourdhui = DateTime.Today;
            using (var classeur = new XLWorkbook())
            {
                foreach (IImportOnglet import in TraitementClasseur.Imports(p))
                {
                    List<string> colonnes = import.Champs.Select(c => c.Nom).ToList();
                    List<string> entetes = colonnes.ToList();
                    if (variante == VarianteClasseur.AvecErreurs && import.NomOnglet == Onglets.LieuxLivraison)
                        entetes[entetes.IndexOf("LI_CodePostal")] = ColonneFausse;
                    Remplir(classeur.AddWorksheet(import.NomOnglet), entetes, colonnes, Lignes(import.NomOnglet, variante));
                }

                List<string> colonnesEntete = DocumentVenteImport.ChampsEntete.Select(c => c.Nom).ToList();
                List<string> colonnesLignes = DocumentVenteImport.ChampsLignes.Select(c => c.Nom).ToList();
                Remplir(classeur.AddWorksheet(Onglets.DocumentsVente), colonnesEntete, colonnesEntete, Entetes(variante, aujourdhui));
                Remplir(classeur.AddWorksheet(Onglets.LignesVente), colonnesLignes, colonnesLignes, LignesDocuments(variante));
                classeur.SaveAs(chemin);
            }
        }

        // ─── Référentiels ───────────────────────────────────────────────────────

        private static List<Dictionary<string, object>> Lignes(string onglet, VarianteClasseur variante)
        {
            bool erreurs = variante == VarianteClasseur.AvecErreurs;
            // Erreurs communes aux deux variantes avec erreurs (code postal, prix) ; l'e-mail long vaut pour tout envoi non corrigé.
            bool erreursSimples = erreurs || variante == VarianteClasseur.QuelquesErreurs;
            switch (onglet)
            {
                case Onglets.FamillesClients:
                    return new List<Dictionary<string, object>>
                    {
                        L("FA_CodeFamille", "ENTREPRISE", "FA_Type", 0, "FA_Intitule", "Entreprises"),
                        L("FA_CodeFamille", "HOTELLERIE", "FA_Type", 0, "FA_Intitule", "Hôtels et restaurants"),
                        L("FA_CodeFamille", "PUBLIC", "FA_Type", 0, "FA_Intitule", "Collectivités et établissements publics")
                    };

                case Onglets.Clients:
                    return new List<Dictionary<string, object>>
                    {
                        Client("CDEMO0001", "SALONS FICTIFS SARL", "SALONS FICTIFS", "12 rue de l'Exemple", "10000", "FICTIVILLE", "ENTREPRISE", "01", "contact.salons@example.com", null),
                        Client("CDEMO0002", "MAISON EXEMPLE RÉCEPTIONS", "MAISON EXEMPLE", "3 avenue des Essais", "20000", "DÉMOVILLE", "ENTREPRISE", "02", "accueil.maison@example.com", null),
                        Client("CDEMO0003", "HÔTEL DU PONT IMAGINAIRE", "PONT IMAGINAIRE", "8 quai du Songe", "30000", "FICTIVILLE", "HOTELLERIE", "03", "reception.hotel@example.com", null),
                        Client("CDEMO0004", "ATELIER DÉMO ÉVÉNEMENTS", "ATELIER DÉMO", "5 impasse du Test", "40000", "MAQUETTEVILLE", "ENTREPRISE", "04", "bonjour.atelier@example.com", "CDEMO0001"),
                        Client("CDEMO0005", "CAFÉ TEST ET CIE", "CAFÉ TEST", "21 place de l'Essai", erreursSimples ? "5000012345" : "50000", "DÉMOVILLE", "HOTELLERIE", "05", "cafe.test@example.com", null),
                        Client("CDEMO0006", erreurs ? "" : "MAIRIE DE NULLE-PART", "NULLE-PART", "1 place de la Mairie", "60000", "NULLE-PART", "PUBLIC", "06", "evenements.mairie@example.com", null)
                    };

                case Onglets.Contacts:
                    string emailLong = "claude.fictif.service.reservations.evenements.professionnels@example.com";
                    return new List<Dictionary<string, object>>
                    {
                        Contact("CDEMO0001", "EXEMPLE", "Camille", 1, "Responsable des achats", "01", "camille.exemple@example.com", 1),
                        Contact("CDEMO0001", "ESSAI", "Dominique", 2, "Comptable", "02", "dominique.essai@example.com", 2),
                        Contact("CDEMO0002", "MODÈLE", "Alex", 1, "Gérant", "03", "alex.modele@example.com", 1),
                        // Service et type de contact 1 ou 2 seulement : une base de démonstration peut n'en avoir que deux.
                        Contact("CDEMO0003", "FICTIF", "Claude", 1, "Chargé des réservations", "04",
                            variante == VarianteClasseur.Correction ? "claude.fictif@example.com" : emailLong, 1),
                        Contact("CDEMO0004", "DÉMO", "Sacha", 1, "Directrice", "05", "sacha.demo@example.com", 1),
                        Contact("CDEMO0005", "TEST", "Morgan", erreurs ? 9 : 2, "Assistant de gestion", "06", "morgan.test@example.com", 2)
                    };

                case Onglets.LieuxLivraison:
                    return new List<Dictionary<string, object>>
                    {
                        Lieu("CDEMO0001", "Siège social", "12 rue de l'Exemple", "10000", "FICTIVILLE", 1, "01"),
                        Lieu("CDEMO0001", "Entrepôt Nord", "40 chemin du Brouillon", "10000", "FICTIVILLE", 0, "02"),
                        Lieu("CDEMO0002", "Siège social", "3 avenue des Essais", "20000", "DÉMOVILLE", 1, "03"),
                        Lieu("CDEMO0003", "Siège social", "8 quai du Songe", "30000", "FICTIVILLE", 1, "04"),
                        Lieu("CDEMO0004", "Siège social", "5 impasse du Test", "40000", "MAQUETTEVILLE", 1, "05"),
                        Lieu("CDEMO0006", "Salle des fêtes", "2 rue de la Fête", "60000", "NULLE-PART", 0, "06")
                    };

                case Onglets.FamillesArticles:
                    return new List<Dictionary<string, object>>
                    {
                        L("FA_CodeFamille", "PLATEAUX", "FA_Type", 0, "FA_Intitule", "Plateaux repas", "FA_SuiviStock", 0),
                        L("FA_CodeFamille", "BUFFETS", "FA_Type", 0, "FA_Intitule", "Buffets et cocktails", "FA_SuiviStock", 0),
                        L("FA_CodeFamille", "BOISSONS", "FA_Type", 0, "FA_Intitule", "Boissons", "FA_SuiviStock", 0)
                    };

                case Onglets.Articles:
                    return new List<Dictionary<string, object>>
                    {
                        Article("DEMO-PLAT-12", "Plateau démo 12 pièces", "PLATEAUX", 24.50m, "Demo tray, 12 pieces", "V20", 20m),
                        Article("DEMO-PLAT-24", "Plateau démo 24 pièces", "PLATEAUX", 46.00m, "Demo tray, 24 pieces", "V20", 20m),
                        Article("DEMO-BUF-CLASS", "Buffet exemple classique (par personne)", "BUFFETS", 18.90m, "Sample buffet, classic", "V20", 20m),
                        Article("DEMO-BUF-PREST", erreurs
                                ? "Buffet exemple prestige avec assortiment de pièces salées et sucrées, par personne"
                                : "Buffet exemple prestige (par personne)", "BUFFETS", 27.50m, "Sample buffet, prestige", "V20", 20m),
                        Article("DEMO-COCK-10", "Cocktail fictif 10 pièces", "BUFFETS", 15.00m, "Fictional cocktail, 10 pieces", "V20", 20m),
                        // Tous les articles à 20 % (V20) : seule correspondance de code taxe sûre sur une base de démonstration.
                        Article("DEMO-JUS-1L", "Jus de fruits démo 1 L", "BOISSONS", 4.20m, "Demo fruit juice, 1 L", "V20", 20m),
                        Article("DEMO-EAU-50", "Eau minérale exemple 50 cl", "BOISSONS", erreursSimples ? (object)"un euro dix" : 1.10m, "Sample mineral water, 50 cl", "V20", 20m)
                    };

                default:
                    throw new EchecOutil("Onglet du moteur non prévu par le classeur fictif : " + onglet + ". Complétez ClasseurFictif.");
            }
        }

        private static Dictionary<string, object> Client(string num, string intitule, string classement, string adresse, string cp, string ville,
                                                         string famille, string rang, string email, string payeur)
        {
            return L("CT_Num", num, "CT_Intitule", intitule, "CT_Type", 0, "CG_NumPrinc", "41100000", "CT_Classement", classement,
                     "CT_Contact", "Service achats", "CT_Adresse", adresse, "CT_CodePostal", cp, "CT_Ville", ville, "CT_Pays", "France",
                     "CT_InformationLibre01", "CLI-0001" + rang, "CT_Telephone", "01 99 00 10 " + rang, "CT_EMail", email,
                     "CT_NumPayeur", payeur, "FA_CodeFamille", famille, "N_CatTarif", 1);
        }

        private static Dictionary<string, object> Contact(string num, string nom, string prenom, int service, string fonction, string rang,
                                                          string email, int typeContact)
        {
            return L("CT_Num", num, "CT_Nom", nom, "CT_Prenom", prenom, "N_Service", service, "CT_Fonction", fonction,
                     "CT_Telephone", "01 99 00 20 " + rang, "CT_TelPortable", "06 39 98 20 " + rang, "CT_EMail", email,
                     "CT_Civilite", 0, "N_Contact", typeContact);
        }

        private static Dictionary<string, object> Lieu(string num, string intitule, string adresse, string cp, string ville, int principal, string rang)
        {
            return L("CT_Num", num, "LI_Intitule", intitule, "LI_Adresse", adresse, "LI_CodePostal", cp, "LI_Ville", ville,
                     "LI_Pays", "France", "LI_Contact", "Accueil livraisons", "LI_Principal", principal,
                     "LI_Telephone", "01 99 00 30 " + rang, "LI_EMail", "livraisons" + rang + "@example.com",
                     "LI_Commentaire", "Livraison par l'entrée de service");
        }

        private static Dictionary<string, object> Article(string reference, string designation, string famille, object prix,
                                                          string langue1, string codeTaxe, decimal taux)
        {
            return L("AR_Ref", reference, "AR_Design", designation, "FA_CodeFamille", famille, "AR_UniteVen", 1, "AR_PrixVen", prix,
                     "AR_PrixTTC", 0, "AR_SuiviStock", 0, "AR_Langue1", langue1, "AR_Nature", 2, "AR_CodeTaxe", codeTaxe,
                     "AR_TauxTaxe", taux);
        }

        // ─── Documents de vente ─────────────────────────────────────────────────

        private sealed class DocFictif
        {
            public string Piece, Tiers, Contact, Email, Evenement;
            public int Type, Jours;
            public (string Ref, decimal Qte, decimal Prix)[] Lignes;
        }

        private static List<DocFictif> Documents(VarianteClasseur variante)
        {
            // Démonstration courte : seulement deux nouveaux bons (les précédents sont déjà dans Sage).
            if (variante == VarianteClasseur.QuelquesErreurs)
                return new List<DocFictif>
                {
                    new DocFictif { Piece = "BLDEMO0005", Type = 3, Tiers = "CDEMO0001", Jours = 1, Contact = "EXEMPLE Camille", Email = "camille.exemple@example.com",
                        Evenement = "Salon exemple, jour 2", Lignes = new[] { ("DEMO-PLAT-24", 10m, 46.00m), ("DEMO-JUS-1L", 10m, 4.20m) } },
                    // Erreur volontaire, vue en import réel seulement : « ESSAI Dominique » est un contact de CDEMO0001.
                    new DocFictif { Piece = "BLDEMO0006", Type = 3, Tiers = "CDEMO0002", Jours = 1, Contact = "ESSAI Dominique", Email = "dominique.essai@example.com",
                        Evenement = "Cocktail d'essai", Lignes = new[] { ("DEMO-BUF-CLASS", 30m, 18.90m) } }
                };

            var docs = new List<DocFictif>
            {
                new DocFictif { Piece = "BLDEMO0001", Type = 3, Tiers = "CDEMO0001", Jours = 12, Contact = "EXEMPLE Camille", Email = "camille.exemple@example.com",
                    Evenement = "Salon exemple 2026", Lignes = new[] { ("DEMO-PLAT-12", 20m, 24.50m), ("DEMO-JUS-1L", 10m, 4.20m) } },
                new DocFictif { Piece = "BLDEMO0002", Type = 3, Tiers = "CDEMO0002", Jours = 11, Contact = "MODÈLE Alex", Email = "alex.modele@example.com",
                    Evenement = "Réception d'essai", Lignes = new[] { ("DEMO-BUF-CLASS", 40m, 18.90m), ("DEMO-EAU-50", 40m, 1.10m) } },
                new DocFictif { Piece = "BLDEMO0003", Type = 3, Tiers = "CDEMO0003", Jours = 10, Contact = "FICTIF Claude", Email = "claude.fictif@example.com",
                    Evenement = "Séminaire fictif", Lignes = new[] { ("DEMO-COCK-10", 15m, 15.00m), ("DEMO-PLAT-24", 6m, 46.00m), ("DEMO-JUS-1L", 12m, 4.20m) } }
            };
            if (variante == VarianteClasseur.PremierEnvoi) return docs;

            docs.Add(new DocFictif { Piece = "BLDEMO0004", Type = 3, Tiers = "CDEMO0004", Jours = 3, Contact = "DÉMO Sacha", Email = "sacha.demo@example.com",
                Evenement = "Atelier démonstration", Lignes = new[] { ("DEMO-BUF-PREST", 25m, 27.50m), ("DEMO-EAU-50", 25m, 1.10m) } });
            docs.Add(new DocFictif { Piece = "FADEMO0001", Type = 6, Tiers = "CDEMO0005", Jours = 3, Contact = "TEST Morgan", Email = "morgan.test@example.com",
                Evenement = "Petit-déjeuner exemple", Lignes = new[] { ("DEMO-PLAT-12", 4m, 24.50m), ("DEMO-JUS-1L", 6m, 4.20m) } });
            return docs;
        }

        private static List<Dictionary<string, object>> Entetes(VarianteClasseur variante, DateTime aujourdhui)
        {
            var lignes = new List<Dictionary<string, object>>();
            foreach (DocFictif d in Documents(variante))
            {
                DateTime date = aujourdhui.AddDays(-d.Jours);
                lignes.Add(L("DO_Domaine", 0, "DO_Type", d.Type, "DO_Piece", d.Piece, "DO_Date", date, "DO_Ref", "DEVIS-" + d.Piece.Substring(2),
                             "DO_Tiers", d.Tiers, "DO_Devise", 0, "DO_Coord01", "PO-" + d.Piece.Substring(2), "DO_Coord02", "CC-DEMO-01",
                             "DO_Coord03", d.Evenement, "DO_InformationLibre01", d.Contact, "DO_InformationLibre03", d.Email,
                             "DO_Statut", 2, "DO_Contact", d.Contact, "DO_DateLivrRealisee", date));
            }
            // Erreur volontaire : la même pièce deux fois dans les entêtes.
            if (variante == VarianteClasseur.AvecErreurs)
                lignes.Add(new Dictionary<string, object>(lignes[1]) { ["DO_Ref"] = "DEVIS-DOUBLON" });
            return lignes;
        }

        private static List<Dictionary<string, object>> LignesDocuments(VarianteClasseur variante)
        {
            var lignes = new List<Dictionary<string, object>>();
            foreach (DocFictif d in Documents(variante))
                foreach (var (reference, qte, prix) in d.Lignes)
                    lignes.Add(LigneDoc(d.Type, d.Tiers, d.Piece, reference, qte, prix));
            // Erreur volontaire : une ligne dont la pièce n'a pas d'entête.
            if (variante == VarianteClasseur.AvecErreurs || variante == VarianteClasseur.QuelquesErreurs)
                lignes.Add(LigneDoc(3, "CDEMO0002", "BLDEMO0009", "DEMO-PLAT-24", 2m, 46.00m));
            return lignes;
        }

        private static Dictionary<string, object> LigneDoc(int type, string tiers, string piece, string reference, decimal qte, decimal prix)
        {
            return L("DO_Domaine", 0, "DO_Type", type, "CT_Num", tiers, "DO_Piece", piece, "AR_Ref", reference,
                     "DL_Design", Designation(reference), "DL_Qte", qte, "DL_Remise01REM_Valeur", 0m, "DL_Remise01REM_Type", 0,
                     "DL_PrixUnitaire", prix, "DL_Taxe1", 20m,
                     "DL_TypeTaux1", 0, "DL_TypeTaxe1", 0);
        }

        private static string Designation(string reference)
        {
            switch (reference)
            {
                case "DEMO-PLAT-12": return "Plateau démo 12 pièces";
                case "DEMO-PLAT-24": return "Plateau démo 24 pièces";
                case "DEMO-BUF-CLASS": return "Buffet exemple classique (par personne)";
                case "DEMO-BUF-PREST": return "Buffet exemple prestige (par personne)";
                case "DEMO-COCK-10": return "Cocktail fictif 10 pièces";
                case "DEMO-JUS-1L": return "Jus de fruits démo 1 L";
                default: return "Eau minérale exemple 50 cl";
            }
        }

        // ─── Écriture ───────────────────────────────────────────────────────────

        /// <summary>Dictionnaire colonne → valeur à partir de paires (nom, valeur) ; une valeur nulle laisse la cellule vide.</summary>
        private static Dictionary<string, object> L(params object[] paires)
        {
            var ligne = new Dictionary<string, object>();
            for (int i = 0; i < paires.Length; i += 2)
                ligne[(string)paires[i]] = paires[i + 1];
            return ligne;
        }

        private static void Remplir(IXLWorksheet onglet, List<string> entetes, List<string> colonnes, List<Dictionary<string, object>> lignes)
        {
            foreach (var (nom, colonne) in lignes.SelectMany(l => l.Keys).Distinct().Select(k => (k, colonnes.IndexOf(k))))
                if (colonne < 0)
                    throw new EchecOutil("Colonne inconnue du moteur dans le classeur fictif : " + nom + " (onglet " + onglet.Name + ").");

            for (int c = 0; c < entetes.Count; c++)
                onglet.Cell(1, c + 1).Value = entetes[c];

            int numero = 2;
            foreach (Dictionary<string, object> ligne in lignes)
            {
                foreach (KeyValuePair<string, object> valeur in ligne)
                {
                    if (valeur.Value == null) continue;
                    IXLCell cellule = onglet.Cell(numero, colonnes.IndexOf(valeur.Key) + 1);
                    switch (valeur.Value)
                    {
                        case DateTime date:
                            cellule.Value = date;
                            cellule.Style.DateFormat.Format = "dd/MM/yyyy";
                            break;
                        case int entier:
                            cellule.Value = entier;
                            break;
                        case decimal nombre:
                            cellule.Value = (double)nombre;
                            break;
                        default:
                            cellule.Value = Convert.ToString(valeur.Value);
                            break;
                    }
                }
                numero++;
            }
            onglet.Row(1).Style.Font.Bold = true;
            onglet.Columns().AdjustToContents();
        }
    }
}
