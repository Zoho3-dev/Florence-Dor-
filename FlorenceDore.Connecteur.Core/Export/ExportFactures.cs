using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using ClosedXML.Excel;
using FlorenceDore.Connecteur.Commun;
using FlorenceDore.Connecteur.Config;
using FlorenceDore.Connecteur.Historique;
using FlorenceDore.Connecteur.Import;
using FlorenceDore.Connecteur.Sage;
using Microsoft.Data.SqlClient;

namespace FlorenceDore.Connecteur.Export
{
    /// <summary>
    /// Heure du dernier export (utilisée par la console pour savoir si l'export automatique est dû). Les signatures
    /// de l'ancien export incrémental ne sont plus lues (réunion du 01/12/2026 : tout est renvoyé à chaque export).
    /// </summary>
    [DataContract]
    public sealed class EtatExportFactures
    {
        [DataMember] public DateTime? DernierExport { get; set; }
    }

    /// <summary>
    /// Export vers Flowork des factures de vente, lues en SQL lecture seule (les Objets Métiers n'exposent pas le
    /// statut de facture électronique DO_EStatut des ventes) :
    /// - DO_Type 6 (facture) et 7 (facture comptabilisée), avoirs compris ;
    /// - toutes les factures datées des N derniers jours (paramètre JoursExportFactures, 90 par défaut), renvoyées à
    ///   chaque export, qu'elles aient déjà été envoyées ou non (réunion du 01/12/2026) : Flowork reçoit toujours
    ///   l'état à jour (statut, règlement, passage de 6 à 7) ; « sans limite de date » = toutes les factures de Sage.
    /// Fichier aux mêmes onglets et aux mêmes colonnes que l'aller (F_DOCENTETE, F_DOC_LIGNES VENTES), sans colonne
    /// ajoutée (DO_DateEcheance et DL_PieceBL retirées ; lien avec Flowork par DO_Ref).
    /// </summary>
    public sealed class ExportFactures
    {
        public const string Libelle = "Export des factures";

        /// <summary>Plus proche échéance non réglée (F_DOCREGL) : lue pour l'historique, non écrite dans le fichier.</summary>
        public const string ColonneEcheance = "DO_DateEcheance";

        private readonly Parametres _p;
        private readonly Journal _journal;
        private readonly HistoriqueStore _historique;

        public ExportFactures(Parametres p, Journal journal)
        {
            _p = p;
            _journal = journal;
            _historique = new HistoriqueStore(p.DossierHistorique);
        }

        /// <summary>Lit l'état de l'export (vide s'il n'existe pas ou s'il est illisible).</summary>
        public static EtatExportFactures LireEtat(Parametres p)
        {
            try
            {
                if (File.Exists(p.FichierEtatExportFactures)) return Json.Lire<EtatExportFactures>(p.FichierEtatExportFactures) ?? new EtatExportFactures();
            }
            catch (Exception)
            {
                // état illisible : on repart de zéro (l'export automatique sera considéré comme dû)
            }
            return new EtatExportFactures();
        }

        /// <summary>
        /// L'export automatique est-il dû ? Toutes les N heures (ExportToutesLesHeures), sinon une fois par jour
        /// à partir de ExportHeure. Jamais si l'export ou l'automatisation sont désactivés.
        /// </summary>
        public static bool EstDu(Parametres p, DateTime maintenant)
        {
            // Sans lecture SQL, l'export échouerait à chaque passage du Planificateur : il n'est pas lancé.
            if (!p.ExportAutomatique || p.AutomatisationDesactivee || !p.SqlConfiguree) return false;
            DateTime? dernier = LireEtat(p).DernierExport;
            if (p.ExportToutesLesHeures > 0)
                return dernier == null || (maintenant - dernier.Value).TotalHours >= p.ExportToutesLesHeures;

            TimeSpan heure;
            if (!TimeSpan.TryParse(p.ExportHeure, CultureInfo.InvariantCulture, out heure))
                heure = TimeSpan.Parse(Parametres.ExportHeureDefaut, CultureInfo.InvariantCulture);
            DateTime echeance = maintenant.Date + heure;
            return maintenant >= echeance && (dernier == null || dernier.Value < echeance);
        }

        /// <param name="automatique">Lancé par le Planificateur de tâches (sinon manuel).</param>
        /// <param name="sansLimiteDeDate">Toutes les factures (6 et 7) de Sage, au lieu des N derniers jours.</param>
        public EntreeHistorique Executer(bool automatique, bool sansLimiteDeDate)
        {
            DateTime? du = sansLimiteDeDate ? (DateTime?)null : DateTime.Today.AddDays(-_p.JoursExportFacturesEffectif);
            return Executer(automatique, du, null);
        }

        /// <summary>Période par défaut de l'export : les N derniers jours (paramètre JoursExportFactures), jusqu'à aujourd'hui.</summary>
        public static DateTime DebutParDefaut(Parametres p)
        {
            return DateTime.Today.AddDays(-p.JoursExportFacturesEffectif);
        }

        /// <param name="automatique">Lancé par le Planificateur de tâches (sinon manuel).</param>
        /// <param name="du">Première date de facture exportée (incluse) ; null = sans limite basse.</param>
        /// <param name="au">Dernière date de facture exportée (incluse) ; null = sans limite haute.</param>
        public EntreeHistorique Executer(bool automatique, DateTime? du, DateTime? au)
        {
            if (du.HasValue) du = du.Value.Date;
            if (au.HasValue) au = au.Value.Date;
            if (du.HasValue && au.HasValue && du.Value > au.Value)
                throw new ArgumentException("La date de début de la période est postérieure à la date de fin.");
            DateTime debut = DateTime.Now;
            EntreeHistorique entree = NouvelleEntree(automatique, debut);

            try
            {
                if (!_p.SqlConfiguree)
                    throw new InvalidOperationException("Lecture SQL de Sage non configurée (Paramètres > Connexion SQL) : l'export des factures lit le statut de facture électronique en SQL.");

                string periode = LibellePeriode(du, au);
                _journal.Ecrire(Libelle + " — factures (6) et factures comptabilisées (7) " + periode + " — base " + _p.NomBase);

                List<Dictionary<string, object>> entetes = LireEntetes(du, au);

                var resEntetes = new ResultatOnglet { Onglet = Onglets.DocumentsVente, Libelle = "Factures (entêtes)", Statut = StatutOnglet.Succes };
                var resLignes = new ResultatOnglet { Onglet = Onglets.LignesVente, Libelle = "Factures (lignes)", Statut = StatutOnglet.Succes };
                entree.Onglets.Add(resEntetes);
                entree.Onglets.Add(resLignes);

                if (entetes.Count == 0)
                {
                    entree.Message = "Aucune facture " + periode + " dans Sage : aucun fichier produit.";
                    _journal.Ecrire(entree.Message);
                }
                else
                {
                    List<Dictionary<string, object>> lignes = LireLignes(du, au, new HashSet<string>(entetes.Select(Cle), StringComparer.OrdinalIgnoreCase));
                    ProduireFichier(entree, debut, entetes, lignes);
                    int comptabilisees = RemplirResultats(resEntetes, resLignes, entetes, lignes.Count);
                    entree.Message = string.Format("{0} facture(s) {1} envoyée(s) : {2} comptabilisée(s) (7), {3} non comptabilisée(s) (6) ; {4} ligne(s).",
                        entetes.Count, periode, comptabilisees, entetes.Count - comptabilisees, lignes.Count);
                    _journal.Ecrire(entree.Message + " Fichier : " + entree.FichierRetourSortie);
                }

                Json.Ecrire(_p.FichierEtatExportFactures, new EtatExportFactures { DernierExport = debut });
                entree.Statut = StatutTraitement.Succes;
            }
            catch (Exception ex)
            {
                entree.Statut = StatutTraitement.Erreur;
                entree.Message = ex.Message;
                _journal.Ecrire("ERREUR export des factures : " + ex.Message);
            }

            entree.Fin = DateTime.Now;
            EnregistrerHistorique(entree);
            return entree;
        }

        /// <summary>Entrée d'historique de l'export, créée au lancement (statut et résultats renseignés ensuite).</summary>
        private EntreeHistorique NouvelleEntree(bool automatique, DateTime debut)
        {
            return new EntreeHistorique
            {
                Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                Debut = debut,
                Flux = FluxTraitement.Export,
                Mode = automatique ? ModeTraitement.Auto : ModeTraitement.Manuel,
                Libelle = Libelle,
                FichierJournal = _journal.Fichier,
                Base = _p.NomBase,
                Production = _p.Production
            };
        }

        /// <summary>Fichier des factures : écrit dans l'archive de l'historique, puis copié dans le dossier Sortie pour Flowork.</summary>
        private void ProduireFichier(EntreeHistorique entree, DateTime debut, List<Dictionary<string, object>> entetes, List<Dictionary<string, object>> lignes)
        {
            string nom = _p.Noms.Prefixe + "_EXPORT_FACTURES_" + debut.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".xlsx";
            entree.Fichier = nom;
            entree.FichierRetour = _historique.CheminArchiveRetour(nom);
            Ecrire(entree.FichierRetour, entetes, lignes);

            Directory.CreateDirectory(_p.DossierSortie);
            entree.FichierRetourSortie = Path.Combine(_p.DossierSortie, nom);
            File.Copy(entree.FichierRetour, entree.FichierRetourSortie, true);
        }

        /// <summary>Résultats pour l'historique : une ligne par facture envoyée, nombre de lignes ; renvoie le nombre de factures comptabilisées (7).</summary>
        private static int RemplirResultats(ResultatOnglet resEntetes, ResultatOnglet resLignes, List<Dictionary<string, object>> entetes, int nbLignes)
        {
            int comptabilisees = 0;
            foreach (Dictionary<string, object> facture in entetes)
            {
                bool comptabilisee = TypeDocument(facture) == TypeFactureComptabilisee;
                if (comptabilisee) comptabilisees++;
                resEntetes.Ok++;
                resEntetes.Creations++;
                resEntetes.Lignes.Add(new LigneTraitee
                {
                    Ligne = resEntetes.Ok + 1,
                    Statut = StatutLigne.Cree,
                    Valeurs = Resume(facture),
                    Remarque = (comptabilisee ? "Facture comptabilisée (7)" : "Facture (6)") + (Avoir(facture) ? " — avoir" : string.Empty)
                });
            }
            resLignes.Ok = nbLignes;
            resLignes.Creations = nbLignes;
            return comptabilisees;
        }

        /// <summary>Enregistre l'entrée dans l'historique ; un échec est ajouté à son message, sans lever d'exception.</summary>
        private void EnregistrerHistorique(EntreeHistorique entree)
        {
            try
            {
                _historique.Enregistrer(entree);
            }
            catch (Exception ex)
            {
                // Comme pour l'import : signalé dans le résultat, sans lever d'exception.
                entree.Message = (string.IsNullOrEmpty(entree.Message) ? "" : entree.Message + " ; ")
                    + "historique non enregistré : " + ex.Message;
                _journal.Ecrire("ERREUR : historique non enregistré : " + ex.Message);
            }
        }

        /// <summary>
        /// Entêtes des factures (6 et 7) datées à partir de <paramref name="depuis"/> (toutes si null), aux colonnes de
        /// l'onglet F_DOCENTETE. Une colonne absente de la base (champs de facture électronique selon la version de
        /// Sage) est renvoyée vide.
        /// </summary>
        private List<Dictionary<string, object>> LireEntetes(DateTime? du, DateTime? au)
        {
            return SageSql.Requete(_p, RequeteEntetes(SageSql.ColonnesTable(_p, "F_DOCENTETE"), SageSql.ColonnesTable(_p, "F_DOCREGL"),
                                                      IntitulesSage.Documents01A04, TypesExportes, du, au),
                                   ParametresDates(du, au));
        }

        /// <summary>Période en clair pour le journal et le message (« du 04/09/2026 au 03/12/2026 »).</summary>
        public static string LibellePeriode(DateTime? du, DateTime? au)
        {
            string f(DateTime d) => d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            if (!du.HasValue && !au.HasValue) return "de toutes dates (sans limite)";
            if (!du.HasValue) return "jusqu'au " + f(au.Value);
            return "du " + f(du.Value) + " au " + f(au ?? DateTime.Today);
        }

        /// <summary>
        /// Filtre SQL de la date de facture (alias <paramref name="alias"/>) : DO_Date ≥ @du et &lt; @au.
        /// Les valeurs sont données par <see cref="ParametresDates"/>.
        /// </summary>
        private static string FiltreDates(string alias, DateTime? du, DateTime? au)
        {
            return (du.HasValue ? " AND " + alias + ".DO_Date >= @du" : string.Empty)
                 + (au.HasValue ? " AND " + alias + ".DO_Date < @au" : string.Empty);
        }

        /// <summary>
        /// Valeurs de @du et @au pour <see cref="FiltreDates"/>. Bornes incluses : @au est le lendemain de la date de fin
        /// (une facture datée du jour de fin à 14 h reste dans la période).
        /// </summary>
        private static SqlParameter[] ParametresDates(DateTime? du, DateTime? au)
        {
            var parametres = new List<SqlParameter>();
            if (du.HasValue) parametres.Add(new SqlParameter("@du", SqlDbType.DateTime) { Value = du.Value.Date });
            if (au.HasValue) parametres.Add(new SqlParameter("@au", SqlDbType.DateTime) { Value = au.Value.Date.AddDays(1) });
            return parametres.ToArray();
        }

        /// <summary>DO_Type des factures exportées : 6 = facture, 7 = facture comptabilisée (avoirs compris).</summary>
        private const int TypeFacture = 6;
        private const int TypeFactureComptabilisee = 7;
        private static readonly int[] TypesExportes = { TypeFacture, TypeFactureComptabilisee };

        /// <summary>Filtre SQL des types de document (« IN (6, 7) »).</summary>
        private static string FiltreTypes(int[] types)
        {
            return "IN (" + string.Join(", ", types.Select(t => t.ToString(CultureInfo.InvariantCulture))) + ")";
        }

        /// <summary>Requête des entêtes des types de document de vente demandés, selon les colonnes présentes dans la base.</summary>
        internal static string RequeteEntetes(HashSet<string> colonnes, HashSet<string> reglements, string[] infosLibres, int[] types, DateTime? du, DateTime? au)
        {
            var select = new List<string>();
            foreach (ChampSpec champ in DocumentVenteImport.ChampsEntete)
            {
                string source = champ.Nom;
                if (champ.Nom.StartsWith("DO_InformationLibre0", StringComparison.Ordinal))
                {
                    int indice = champ.Nom[champ.Nom.Length - 1] - '1';
                    source = indice < infosLibres.Length ? infosLibres[indice] : null;
                }
                select.Add(source != null && colonnes.Contains(source)
                    ? "e.[" + source.Replace("]", "]]") + "] AS [" + champ.Nom + "]"
                    : "NULL AS [" + champ.Nom + "]");
            }
            select.Add(colonnes.Contains("DO_Provenance") ? "e.DO_Provenance AS DO_Provenance" : "NULL AS DO_Provenance");
            select.Add(reglements.Contains("DR_Date")
                ? "(SELECT MIN(r.DR_Date) FROM F_DOCREGL r WHERE r.DO_Domaine = e.DO_Domaine AND r.DO_Type = e.DO_Type AND r.DO_Piece = e.DO_Piece"
                  + (reglements.Contains("DR_Regle") ? " AND r.DR_Regle = 0" : string.Empty) + ") AS [" + ColonneEcheance + "]"
                : "NULL AS [" + ColonneEcheance + "]");

            return "SELECT " + string.Join(", ", select)
                + " FROM F_DOCENTETE e WHERE e.DO_Domaine = 0 AND e.DO_Type " + FiltreTypes(types)
                + FiltreDates("e", du, au)
                + " ORDER BY e.DO_Date, e.DO_Piece";
        }

        /// <summary>Lignes des factures envoyées (clé type|pièce), aux colonnes de l'onglet F_DOC_LIGNES VENTES.</summary>
        private List<Dictionary<string, object>> LireLignes(DateTime? du, DateTime? au, HashSet<string> cles)
        {
            return SageSql.Requete(_p, RequeteLignes(SageSql.ColonnesTable(_p, "F_DOCLIGNE"), TypesExportes, du, au),
                                   ParametresDates(du, au))
                .Where(l => cles.Contains(Cle(l)))
                .ToList();
        }

        /// <summary>
        /// Requête des lignes des types de document de vente demandés, selon les colonnes présentes dans la base ;
        /// limitée aux documents dont l'entête est datée entre <paramref name="du"/> et <paramref name="au"/> (si renseignées).
        /// </summary>
        internal static string RequeteLignes(HashSet<string> colonnes, int[] types, DateTime? du, DateTime? au)
        {
            var select = DocumentVenteImport.ChampsLignes
                .Select(c => colonnes.Contains(c.Nom) ? "l.[" + c.Nom + "] AS [" + c.Nom + "]" : "NULL AS [" + c.Nom + "]")
                .ToList();
            string ordre = colonnes.Contains("DL_Ligne") ? "l.DO_Piece, l.DL_Ligne" : "l.DO_Piece";
            return "SELECT " + string.Join(", ", select)
                + " FROM F_DOCLIGNE l WHERE l.DO_Domaine = 0 AND l.DO_Type " + FiltreTypes(types)
                + (du.HasValue || au.HasValue
                    ? " AND EXISTS (SELECT 1 FROM F_DOCENTETE e WHERE e.DO_Domaine = l.DO_Domaine AND e.DO_Type = l.DO_Type"
                      + " AND e.DO_Piece = l.DO_Piece" + FiltreDates("e", du, au) + ")"
                    : string.Empty)
                + " ORDER BY " + ordre;
        }

        /// <summary>Clé d'un document (entête ou ligne) : « type|pièce » (une pièce 6 et une pièce 7 restent distinctes).</summary>
        private static string Cle(Dictionary<string, object> donnee)
        {
            return TypeDocument(donnee).ToString(CultureInfo.InvariantCulture) + "|" + Texte(donnee["DO_Piece"]);
        }

        private static int TypeDocument(Dictionary<string, object> donnee)
        {
            object type;
            return donnee.TryGetValue("DO_Type", out type) && type != null ? Convert.ToInt32(type, CultureInfo.InvariantCulture) : 0;
        }

        internal static void Ecrire(string fichier, List<Dictionary<string, object>> entetes, List<Dictionary<string, object>> lignes)
        {
            using (var classeur = new XLWorkbook())
            {
                // Exactement les colonnes de l'import (décision du 01/12/2026 : pas de colonne ajoutée ; le lien avec
                // Flowork se fait par DO_Ref). DO_DateEcheance reste lue pour le détail de l'historique.
                Remplir(classeur.AddWorksheet(Onglets.DocumentsVente),
                    DocumentVenteImport.ChampsEntete.Select(c => c.Nom).ToList(), entetes);
                Remplir(classeur.AddWorksheet(Onglets.LignesVente),
                    DocumentVenteImport.ChampsLignes.Select(c => c.Nom).ToList(), lignes);
                classeur.SaveAs(fichier);
            }
        }

        private static void Remplir(IXLWorksheet onglet, List<string> colonnes, List<Dictionary<string, object>> donnees)
        {
            for (int c = 0; c < colonnes.Count; c++)
            {
                IXLCell entete = onglet.Cell(1, c + 1);
                entete.Value = colonnes[c];
                entete.Style.Font.Bold = true;
            }
            int ligne = 2;
            foreach (Dictionary<string, object> donnee in donnees)
            {
                for (int c = 0; c < colonnes.Count; c++)
                {
                    object valeur;
                    if (!donnee.TryGetValue(colonnes[c], out valeur) || valeur == null) continue;
                    valeur = Normaliser(colonnes[c], valeur);
                    if (valeur == null) continue;
                    IXLCell cellule = onglet.Cell(ligne, c + 1);
                    if (valeur is DateTime)
                    {
                        cellule.Value = (DateTime)valeur;
                        cellule.Style.DateFormat.Format = "dd/MM/yyyy";
                    }
                    else if (valeur is decimal || valeur is double || valeur is float)
                        cellule.Value = Convert.ToDouble(valeur, CultureInfo.InvariantCulture);
                    else if (valeur is short || valeur is int || valeur is long || valeur is byte)
                        cellule.Value = Convert.ToInt64(valeur, CultureInfo.InvariantCulture);
                    else
                        cellule.Value = Texte(valeur);
                }
                ligne++;
            }
            onglet.SheetView.FreezeRows(1);
            onglet.Columns().AdjustToContents(1, Math.Min(ligne, 200));
        }

        /// <summary>
        /// Valeurs Sage converties pour Flowork (constaté sur le serveur le 30/11/2026) :
        /// - une date vide est stockée par Sage au 01/01/1753 (affichée 31/12/1752) : cellule laissée vide ;
        /// - DO_Heure est stockée « 000HHMMSS » (ex. 000173755) : écrite « HH:mm:ss » comme dans le fichier retour de l'import.
        /// Null = cellule vide.
        /// </summary>
        internal static object Normaliser(string colonne, object valeur)
        {
            if (valeur is DateTime && ((DateTime)valeur).Year < 1900)
                return null;
            if (string.Equals(colonne, "DO_Heure", StringComparison.OrdinalIgnoreCase))
            {
                string heure = Texte(valeur);
                if (heure.Length == 0) return null;
                if (heure.Length >= 6 && heure.All(char.IsDigit))
                {
                    string hhmmss = heure.Substring(heure.Length - 6);
                    return hhmmss.Substring(0, 2) + ":" + hhmmss.Substring(2, 2) + ":" + hhmmss.Substring(4, 2);
                }
                return heure;
            }
            return valeur;
        }

        private static bool Avoir(Dictionary<string, object> facture)
        {
            object provenance = facture["DO_Provenance"];
            if (provenance == null) return false;
            int valeur = Convert.ToInt32(provenance, CultureInfo.InvariantCulture);
            return valeur == 1 || valeur == 2; // retour ou avoir
        }

        private static Dictionary<string, string> Resume(Dictionary<string, object> facture)
        {
            var resume = new Dictionary<string, string>();
            foreach (string champ in new[] { "DO_Type", "DO_Piece", "DO_Tiers", "DO_Date", "DO_Ref", "DO_TotalHTNet", "DO_TotalTTC", "DO_EStatut", "DO_MontantRegle", ColonneEcheance })
            {
                object valeur = facture[champ];
                if (valeur == null) continue;
                resume[champ] = valeur is DateTime
                    ? ((DateTime)valeur).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    : Convert.ToString(valeur, CultureInfo.InvariantCulture);
            }
            return resume;
        }

        private static string Texte(object valeur)
        {
            return (Convert.ToString(valeur, CultureInfo.InvariantCulture) ?? string.Empty).Trim();
        }
    }
}
