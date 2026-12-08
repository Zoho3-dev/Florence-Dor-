/*
 * ---------------------------------------------------------------------------
 * Fichier : Demo/DonneesDemo.cs
 * Rôle : Historique de démonstration des captures du guide.
 * Responsabilité : Faire tourner le moteur en simulation sur les classeurs fictifs, puis écrire avec l'API du Core les
 *   entrées d'historique qu'un import réel aurait produites (créations, mises à jour, déjà importé, export des factures).
 * Utilité : Montrer dans les captures les états d'un import réel sans jamais écrire dans Sage.
 * Interactions : ClasseurFictif, EnvironnementDemo ; TraitementClasseur, HistoriqueStore, ExportFactures du Core.
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using FlorenceDore.Connecteur.Commun;
using FlorenceDore.Connecteur.Config;
using FlorenceDore.Connecteur.Export;
using FlorenceDore.Connecteur.Historique;
using FlorenceDore.Connecteur.Import;

namespace FlorenceDore.Connecteur.Outils.CapturesGuide
{
    /// <summary>Identifiants des entrées d'historique utilisées par les captures.</summary>
    internal sealed class HistoriqueDemo
    {
        /// <summary>Import complet manuel, premier envoi (créations, une ligne rejetée).</summary>
        public string ImportComplet;
        /// <summary>Documents de vente, import manuel (un bon et une facture créés, les autres déjà importés).</summary>
        public string Documents;
        /// <summary>Import complet automatique, envoi suivant (mises à jour, documents déjà importés).</summary>
        public string Automatique;
        /// <summary>Simulation de l'import complet sur le classeur avec erreurs.</summary>
        public string Simulation;
        /// <summary>Import manuel de l'onglet des lieux seul (carte « Lieux de livraison ») : en-têtes rejetés.</summary>
        public string ImportLieux;
        /// <summary>Export des factures automatique.</summary>
        public string ExportFactures;
    }

    /// <summary>
    /// Les entrées « réelles » sont tirées d'une vraie simulation du moteur (mêmes lignes, mêmes valeurs, mêmes rejets),
    /// puis passées au statut qu'un import réel donne, avec les remarques exactes du code : « BL créé au statut « … » »,
    /// « Déjà importé : … », avertissements de lecture SQL non configurée. Elles ne sont écrites que dans l'historique
    /// de démonstration.
    /// </summary>
    internal static class DonneesDemo
    {
        /// <summary>Classeur de démonstration : préfixe du client des captures (FLORENCE_DORE par défaut).</summary>
        private static string NomClasseur(Parametres p) => p.Noms.Prefixe + "_IMPORT_SAGE.xlsx";

        public static HistoriqueDemo Generer(Parametres p)
        {
            if (!string.Equals(p.NomFichier, NomClasseur(p), StringComparison.OrdinalIgnoreCase))
                throw new EchecOutil("Nom du classeur de démonstration inattendu : " + p.NomFichier);

            // Classeurs fictifs : un par envoi, et celui qui attend dans le dossier d'entrée.
            string envoi1 = Classeur("envoi1", p, VarianteClasseur.PremierEnvoi);
            string envoi2 = Classeur("envoi2", p, VarianteClasseur.Correction);
            string erreurs = Classeur("erreurs", p, VarianteClasseur.AvecErreurs);
            ClasseurFictif.Ecrire(p.CheminFichierEntree, p, VarianteClasseur.Correction);

            // Simulations de travail : historique et journaux à part, jamais affichés.
            Parametres travail = p.Copie();
            travail.DossierHistorique = Path.Combine(EnvironnementDemo.DossierTravail, "Historique");
            travail.DossierLogs = Path.Combine(EnvironnementDemo.DossierTravail, "Logs");

            var store = new HistoriqueStore(p.DossierHistorique);
            DateTime aujourdhui = DateTime.Today;
            var ids = new HistoriqueDemo();

            // Il y a 3 jours : premier import complet, manuel.
            EntreeHistorique premier = Simuler(travail, envoi1, null);
            ids.ImportComplet = EnregistrerReel(premier, p, store, ModeTraitement.Manuel, aujourdhui.AddDays(-3).AddHours(10).AddMinutes(12),
                ClasseurFictif.PiecesPremierEnvoi, PremierImport, envoi1);

            // Il y a 2 jours : documents de vente seuls, manuel (carte « Documents de vente »).
            EntreeHistorique docs = Simuler(travail, envoi2, new[] { Onglets.DocumentsVente, Onglets.LignesVente });
            ids.Documents = EnregistrerReel(docs, p, store, ModeTraitement.Manuel, aujourdhui.AddDays(-2).AddHours(14).AddMinutes(40),
                ClasseurFictif.PiecesEnvoiSuivant, (o, l) => false, null);

            // Hier : export des factures puis import complet, automatiques (Planificateur de tâches).
            ids.ExportFactures = EnregistrerExport(p, store, aujourdhui.AddDays(-1).AddHours(18));
            EntreeHistorique auto = Simuler(travail, envoi2, null);
            ids.Automatique = EnregistrerReel(auto, p, store, ModeTraitement.Auto, aujourdhui.AddDays(-1).AddHours(18).AddMinutes(15),
                new string[0], (o, l) => false, envoi2);

            // Maintenant : une vraie simulation de l'import complet, enregistrée par le moteur lui-même dans l'historique
            // de démonstration (la console seule peut en lancer une, toujours sur tous les onglets).
            ids.Simulation = Simuler(p, erreurs, null).Id;

            // Juste après : import manuel de la carte « Lieux de livraison », rejeté pour un en-tête faux. Un onglet
            // rejeté n'envoie rien à Sage : l'entrée réelle est celle de la simulation, en mode manuel.
            EntreeHistorique lieux = Simuler(travail, erreurs, new[] { Onglets.LieuxLivraison });
            ids.ImportLieux = EnregistrerReel(lieux, p, store, ModeTraitement.Manuel, DateTime.Now,
                new string[0], (o, l) => false, null);

            Directory.Delete(EnvironnementDemo.DossierTravail, true);
            return ids;
        }

        private static string Classeur(string sousDossier, Parametres p, VarianteClasseur variante)
        {
            string dossier = Path.Combine(EnvironnementDemo.DossierTravail, sousDossier);
            Directory.CreateDirectory(dossier);
            string chemin = Path.Combine(dossier, NomClasseur(p));
            ClasseurFictif.Ecrire(chemin, p, variante);
            return chemin;
        }

        /// <summary>Simulation du moteur : rien n'est ouvert ni écrit dans Sage (aucune connexion en simulation).</summary>
        private static EntreeHistorique Simuler(Parametres p, string fichier, IList<string> onglets)
        {
            var options = new OptionsTraitement { Simulation = true, Onglets = onglets };
            EntreeHistorique entree = new TraitementClasseur(p, new Journal(p.DossierLogs)).Executer(fichier, options, null);
            if (entree.Mode != ModeTraitement.Simulation || entree.Statut == StatutTraitement.Erreur)
                throw new EchecOutil("La simulation du classeur fictif a échoué : " + entree.Message);
            return entree;
        }

        /// <summary>Premier import : familles et lieux principaux déjà présents dans Sage (mis à jour), le reste créé.</summary>
        private static bool PremierImport(string onglet, LigneTraitee ligne)
        {
            if (onglet == Onglets.FamillesClients || onglet == Onglets.FamillesArticles) return false;
            // Le lieu principal est créé par Sage avec le client : l'import le met à jour (README, clés de rapprochement).
            if (onglet == Onglets.LieuxLivraison && Valeur(ligne, "LI_Principal") == "1") return false;
            return true;
        }

        /// <summary>
        /// Écrit l'entrée qu'un import réel aurait produite à partir d'une simulation : statut des lignes valides
        /// (créée, mise à jour, document créé ou déjà importé), compteurs, avertissements du mode réel, fichier retour
        /// déposé et archivé, classeur archivé dans « Traités » pour un import complet.
        /// </summary>
        private static string EnregistrerReel(EntreeHistorique simulation, Parametres p, HistoriqueStore store, string mode, DateTime debut,
                                              IEnumerable<string> piecesCreees, Func<string, LigneTraitee, bool> cree, string classeurRecu)
        {
            var nouvelles = new HashSet<string>(piecesCreees, StringComparer.OrdinalIgnoreCase);
            string horodatage = debut.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            var entree = new EntreeHistorique
            {
                Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                Debut = debut,
                Fin = debut.AddSeconds(40 + simulation.Onglets.Sum(o => o.Lignes.Count) * 2),
                Flux = FluxTraitement.Import,
                Mode = mode,
                Libelle = simulation.Libelle,
                Fichier = simulation.Fichier,
                Base = p.NomBase,
                Production = p.Production,
                Onglets = simulation.Onglets
            };

            foreach (ResultatOnglet onglet in entree.Onglets)
            {
                bool document = onglet.Onglet == Onglets.DocumentsVente || onglet.Onglet == Onglets.LignesVente;
                foreach (LigneTraitee ligne in onglet.Lignes.Where(l => l.Statut == StatutLigne.Valide))
                {
                    if (!document)
                    {
                        ligne.Statut = cree(onglet.Onglet, ligne) ? StatutLigne.Cree : StatutLigne.MisAJour;
                        ligne.Remarque = string.Empty;
                        continue;
                    }
                    string piece = Valeur(ligne, "DO_Piece");
                    bool facture = Entier(ligne, "DO_Type") == DocumentVenteImport.TypeFacture;
                    if (nouvelles.Contains(piece))
                    {
                        // Remarque de TraitementClasseur.ValiderDocument (entête) ; vide sur les lignes d'articles.
                        ligne.Statut = StatutLigne.Cree;
                        ligne.Remarque = onglet.Onglet == Onglets.DocumentsVente
                            ? (facture ? "Facture créée" : "BL créé") + " au statut « "
                              + DocumentVenteImport.LibelleStatut(facture, Entier(ligne, "DO_Statut")) + " »"
                            : string.Empty;
                    }
                    else
                    {
                        // Message de DocumentVenteImport.Creer (document encore présent dans Sage).
                        ligne.Statut = StatutLigne.DejaImporte;
                        ligne.Remarque = "Déjà importé : " + (facture ? "la facture" : "le bon de livraison") + " " + piece + " existe dans Sage (non modifié).";
                    }
                }
                Recompter(onglet);
                AvertissementsReels(onglet);
            }

            bool rejet = entree.Onglets.Any(o => o.Rejets > 0 || o.Statut == StatutOnglet.Rejete);
            entree.Statut = rejet ? StatutTraitement.AvecRejets : StatutTraitement.Succes;

            // Fichier retour : archivé dans l'historique et déposé dans le dossier d'export (TraitementClasseur.EnregistrerRetour).
            string nom = Path.GetFileNameWithoutExtension(entree.Fichier) + "_RETOUR_" + horodatage + ".xlsx";
            entree.FichierRetour = store.CheminArchiveRetour(nom);
            File.Copy(simulation.FichierRetour, entree.FichierRetour, true);
            entree.FichierRetourSortie = Path.Combine(p.DossierSortie, nom);
            File.Copy(entree.FichierRetour, entree.FichierRetourSortie, true);

            // Import complet : le classeur reçu est archivé dans « Traités », renommé avec la date et l'heure.
            if (classeurRecu != null)
                File.Copy(classeurRecu, Path.Combine(p.DossierTraite, Path.GetFileNameWithoutExtension(entree.Fichier) + "_" + horodatage + ".xlsx"), true);

            entree.FichierJournal = JournalDemo(p, entree);
            store.Enregistrer(entree);
            return entree.Id;
        }

        /// <summary>Compteurs de l'onglet recalculés d'après le statut de ses lignes (même règle que le moteur).</summary>
        private static void Recompter(ResultatOnglet onglet)
        {
            if (onglet.Statut == StatutOnglet.Rejete || onglet.Statut == StatutOnglet.Absent) return;
            onglet.Creations = onglet.Lignes.Count(l => l.Statut == StatutLigne.Cree);
            onglet.MisesAJour = onglet.Lignes.Count(l => l.Statut == StatutLigne.MisAJour);
            onglet.Ok = onglet.Creations + onglet.MisesAJour;
            onglet.DejaImportes = onglet.Lignes.Count(l => l.Statut == StatutLigne.DejaImporte);
            onglet.Rejets = onglet.Lignes.Count(l => l.Statut == StatutLigne.Rejet);
        }

        /// <summary>
        /// Avertissements que le moteur donne en import réel quand la lecture SQL n'est pas configurée (cas de la
        /// démonstration) : à la place de celui de la simulation pour les documents, et pour LI_No / CT_No.
        /// </summary>
        private static void AvertissementsReels(ResultatOnglet onglet)
        {
            if (onglet.Onglet == Onglets.DocumentsVente && onglet.Statut != StatutOnglet.Rejete)
                onglet.Message = "Lecture SQL de Sage non configurée : anti-doublon limité aux documents encore présents (même type), LI_No non résolus.";
            else if (onglet.Onglet == Onglets.LignesVente)
                onglet.Message = null;

            string numero = onglet.Onglet == Onglets.LieuxLivraison ? "LI_No" : onglet.Onglet == Onglets.Contacts ? "CT_No" : null;
            if (numero != null && onglet.Ok > 0)
                onglet.Message = numero + " non renvoyé : lecture SQL de Sage non configurée.";
        }

        /// <summary>
        /// Export des factures (types 6 et 7, avoirs compris) tel que ExportFactures l'enregistre : mêmes résultats
        /// (RemplirResultats), même fichier (Ecrire), même message et même état du dernier export.
        /// </summary>
        private static string EnregistrerExport(Parametres p, HistoriqueStore store, DateTime debut)
        {
            DateTime au = debut.Date;
            DateTime du = au.AddDays(-p.JoursExportFacturesEffectif);
            var entetes = new List<Dictionary<string, object>>
            {
                Facture(7, "FADEMO0000", "CDEMO0002", au.AddDays(-20), "DEVIS-DEMO0000", 0, 812.00m, 812.00m),
                Facture(7, "AVDEMO0001", "CDEMO0001", au.AddDays(-15), "DEVIS-DEMO0001", 2, -49.00m, 0m),
                Facture(6, "FADEMO0001", "CDEMO0005", au.AddDays(-3), "DEVIS-DEMO0001F", 0, 123.20m, 0m)
            };
            var lignes = new List<Dictionary<string, object>>
            {
                LigneFacture(7, "FADEMO0000", "CDEMO0002", "DEMO-BUF-CLASS", 40m, 18.90m, 20m),
                LigneFacture(7, "FADEMO0000", "CDEMO0002", "DEMO-EAU-50", 40m, 1.10m, 10m),
                LigneFacture(7, "AVDEMO0001", "CDEMO0001", "DEMO-PLAT-12", -2m, 24.50m, 20m),
                LigneFacture(6, "FADEMO0001", "CDEMO0005", "DEMO-PLAT-12", 4m, 24.50m, 20m),
                LigneFacture(6, "FADEMO0001", "CDEMO0005", "DEMO-JUS-1L", 6m, 4.20m, 10m)
            };

            string nom = p.Noms.Prefixe + "_EXPORT_FACTURES_" + debut.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".xlsx";
            var entree = new EntreeHistorique
            {
                Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                Debut = debut,
                Fin = debut.AddSeconds(6),
                Flux = FluxTraitement.Export,
                Mode = ModeTraitement.Auto,
                Libelle = ExportFactures.Libelle,
                Fichier = nom,
                FichierRetour = store.CheminArchiveRetour(nom),
                FichierRetourSortie = Path.Combine(p.DossierSortie, nom),
                Base = p.NomBase,
                Production = p.Production
            };
            Statique(typeof(ExportFactures), "Ecrire", entree.FichierRetour, entetes, lignes);
            File.Copy(entree.FichierRetour, entree.FichierRetourSortie, true);

            var resEntetes = new ResultatOnglet { Onglet = Onglets.DocumentsVente, Libelle = "Factures (entêtes)", Statut = StatutOnglet.Succes };
            var resLignes = new ResultatOnglet { Onglet = Onglets.LignesVente, Libelle = "Factures (lignes)", Statut = StatutOnglet.Succes };
            entree.Onglets.Add(resEntetes);
            entree.Onglets.Add(resLignes);
            int comptabilisees = (int)Statique(typeof(ExportFactures), "RemplirResultats", resEntetes, resLignes, entetes, lignes.Count);
            entree.Message = string.Format("{0} facture(s) {1} envoyée(s) : {2} comptabilisée(s) (7), {3} non comptabilisée(s) (6) ; {4} ligne(s).",
                entetes.Count, ExportFactures.LibellePeriode(du, au), comptabilisees, entetes.Count - comptabilisees, lignes.Count);
            entree.Statut = StatutTraitement.Succes;
            entree.FichierJournal = JournalDemo(p, entree);

            Json.Ecrire(p.FichierEtatExportFactures, new EtatExportFactures { DernierExport = debut });
            store.Enregistrer(entree);
            return entree.Id;
        }

        private static Dictionary<string, object> Facture(int type, string piece, string tiers, DateTime date, string reference, int provenance,
                                                          decimal totalHt, decimal regle)
        {
            var facture = DocumentVenteImport.ChampsEntete.ToDictionary(c => c.Nom, c => (object)null);
            facture["DO_Domaine"] = 0;
            facture["DO_Type"] = type;
            facture["DO_Piece"] = piece;
            facture["DO_Date"] = date;
            facture["DO_Ref"] = reference;
            facture["DO_Tiers"] = tiers;
            facture["DO_Statut"] = 2;
            facture["DO_TotalHT"] = totalHt;
            facture["DO_TotalHTNet"] = totalHt;
            facture["DO_TotalTTC"] = Math.Round(totalHt * 1.2m, 2);
            facture["DO_NetAPayer"] = Math.Round(totalHt * 1.2m, 2);
            facture["DO_MontantRegle"] = regle;
            facture["DO_Provenance"] = provenance;
            facture[ExportFactures.ColonneEcheance] = regle == 0m && totalHt > 0 ? date.AddDays(30) : (object)null;
            return facture;
        }

        private static Dictionary<string, object> LigneFacture(int type, string piece, string tiers, string reference, decimal qte, decimal prix, decimal taux)
        {
            var ligne = DocumentVenteImport.ChampsLignes.ToDictionary(c => c.Nom, c => (object)null);
            ligne["DO_Domaine"] = 0;
            ligne["DO_Type"] = type;
            ligne["CT_Num"] = tiers;
            ligne["DO_Piece"] = piece;
            ligne["AR_Ref"] = reference;
            ligne["DL_Qte"] = qte;
            ligne["DL_PrixUnitaire"] = prix;
            ligne["DL_Taxe1"] = taux;
            return ligne;
        }

        /// <summary>Journal de l'entrée de démonstration (fichier texte du dossier des journaux, jamais affiché par l'interface).</summary>
        private static string JournalDemo(Parametres p, EntreeHistorique entree)
        {
            string fichier = Path.Combine(p.DossierLogs, "journal_" + entree.Debut.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture) + ".txt");
            File.WriteAllText(fichier, "Entrée d'historique de démonstration (outil CapturesGuide) : rien n'a été écrit dans Sage." + Environment.NewLine);
            return fichier;
        }

        private static string Valeur(LigneTraitee ligne, string champ)
        {
            string valeur;
            return ligne.Valeurs != null && ligne.Valeurs.TryGetValue(champ, out valeur) ? (valeur ?? string.Empty).Trim() : string.Empty;
        }

        /// <summary>Valeur entière d'une colonne, quel que soit le format de lecture de la cellule (« 6 » ou « 6,0 »).</summary>
        private static int Entier(LigneTraitee ligne, string champ)
        {
            string texte = Valeur(ligne, champ).Replace(',', '.');
            decimal nombre;
            if (!decimal.TryParse(texte, NumberStyles.Number, CultureInfo.InvariantCulture, out nombre))
                throw new EchecOutil("Valeur entière attendue pour " + champ + " : « " + texte + " ».");
            return (int)nombre;
        }

        /// <summary>Appel d'une méthode statique non publique du Core ; échec clair si elle a changé.</summary>
        private static object Statique(Type type, string nom, params object[] arguments)
        {
            MethodInfo methode = type.GetMethod(nom, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (methode == null || methode.GetParameters().Length != arguments.Length)
                throw new EchecOutil("Méthode introuvable ou modifiée dans le Core : " + type.Name + "." + nom);
            try
            {
                return methode.Invoke(null, arguments);
            }
            catch (TargetInvocationException ex)
            {
                throw new EchecOutil(type.Name + "." + nom + " a échoué : " + ex.InnerException?.Message, ex.InnerException);
            }
        }
    }
}
