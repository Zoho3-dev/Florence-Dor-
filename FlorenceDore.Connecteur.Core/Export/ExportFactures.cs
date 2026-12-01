using System;
using System.Collections.Generic;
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

namespace FlorenceDore.Connecteur.Export
{
    /// <summary>Ce qui a déjà été envoyé à Flowork : une signature par facture, et l'heure du dernier export.</summary>
    [DataContract]
    public sealed class EtatExportFactures
    {
        [DataMember] public DateTime? DernierExport { get; set; }
        /// <summary>DO_Piece → signature (statut de facture électronique, montant réglé, total, échéance).</summary>
        [DataMember] public Dictionary<string, string> Signatures { get; set; }

        public EtatExportFactures()
        {
            Signatures = new Dictionary<string, string>();
        }
    }

    /// <summary>
    /// Export vers Flowork des factures comptabilisées (DO_Type = 7, avoirs compris), lues en SQL lecture seule :
    /// les Objets Métiers n'exposent pas le statut de facture électronique (DO_EStatut) des ventes.
    /// Fichier aux mêmes onglets et aux mêmes colonnes que l'aller (F_DOCENTETE, F_DOC_LIGNES VENTES), sans colonne
    /// ajoutée (décision du 01/12/2026 : DO_DateEcheance et DL_PieceBL retirées ; lien avec Flowork par DO_Ref).
    /// Incrémental : une facture est envoyée une fois, puis à chaque changement de sa signature.
    /// </summary>
    public sealed class ExportFactures
    {
        public const string Libelle = "Export des factures";

        /// <summary>Plus proche échéance non réglée (F_DOCREGL) : lue pour la signature, non écrite dans le fichier.</summary>
        public const string ColonneEcheance = "DO_DateEcheance";
        /// <summary>N° du bon de livraison d'origine : lu, non écrit dans le fichier depuis le 01/12/2026.</summary>
        public const string ColonnePieceBL = "DL_PieceBL";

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
                // état illisible : on repart de zéro (toutes les factures seront renvoyées)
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
            if (!TimeSpan.TryParse(p.ExportHeure ?? "18:00", CultureInfo.InvariantCulture, out heure)) heure = new TimeSpan(18, 0, 0);
            DateTime echeance = maintenant.Date + heure;
            return maintenant >= echeance && (dernier == null || dernier.Value < echeance);
        }

        /// <param name="automatique">Lancé par le Planificateur de tâches (sinon manuel).</param>
        /// <param name="toutReexporter">Ignore l'état : toutes les factures comptabilisées sont renvoyées.</param>
        public EntreeHistorique Executer(bool automatique, bool toutReexporter)
        {
            DateTime debut = DateTime.Now;
            var entree = new EntreeHistorique
            {
                Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                Debut = debut,
                Flux = "Export",
                Mode = automatique ? ModeTraitement.Auto : ModeTraitement.Manuel,
                Libelle = Libelle,
                FichierJournal = _journal.Fichier,
                Base = _p.NomBase,
                Production = _p.Production
            };

            try
            {
                if (!_p.SqlConfiguree)
                    throw new InvalidOperationException("Lecture SQL de Sage non configurée (Paramètres > Connexion SQL) : l'export des factures lit le statut de facture électronique en SQL.");

                _journal.Ecrire(Libelle + (toutReexporter ? " (tout réexporter)" : string.Empty) + " — base " + _p.NomBase);
                EtatExportFactures etat = toutReexporter ? new EtatExportFactures() : LireEtat(_p);

                List<Dictionary<string, object>> entetes = LireEntetes();
                var aEnvoyer = new List<Dictionary<string, object>>();
                int nouvelles = 0, modifiees = 0;
                var signatures = new Dictionary<string, string>(etat.Signatures, StringComparer.OrdinalIgnoreCase);
                foreach (Dictionary<string, object> facture in entetes)
                {
                    string piece = Texte(facture["DO_Piece"]);
                    string signature = Signature(facture);
                    string precedente;
                    if (signatures.TryGetValue(piece, out precedente) && precedente == signature) continue;
                    if (precedente == null) nouvelles++; else modifiees++;
                    signatures[piece] = signature;
                    aEnvoyer.Add(facture);
                }

                var resEntetes = new ResultatOnglet { Onglet = Onglets.DocumentsVente, Libelle = "Factures (entêtes)", Statut = StatutOnglet.Succes };
                var resLignes = new ResultatOnglet { Onglet = Onglets.LignesVente, Libelle = "Factures (lignes)", Statut = StatutOnglet.Succes };
                entree.Onglets.Add(resEntetes);
                entree.Onglets.Add(resLignes);

                if (aEnvoyer.Count == 0)
                {
                    entree.Message = "Aucune facture nouvelle ou modifiée depuis le dernier export (" + entetes.Count + " facture(s) comptabilisée(s) dans Sage).";
                    _journal.Ecrire(entree.Message);
                }
                else
                {
                    List<Dictionary<string, object>> lignes = LireLignes(new HashSet<string>(aEnvoyer.Select(f => Texte(f["DO_Piece"])), StringComparer.OrdinalIgnoreCase));
                    string nom = "FLORENCE_DORE_EXPORT_FACTURES_" + debut.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".xlsx";
                    entree.Fichier = nom;
                    entree.FichierRetour = _historique.CheminArchiveRetour(nom);
                    Ecrire(entree.FichierRetour, aEnvoyer, lignes);

                    Directory.CreateDirectory(_p.DossierSortie);
                    entree.FichierRetourSortie = Path.Combine(_p.DossierSortie, nom);
                    File.Copy(entree.FichierRetour, entree.FichierRetourSortie, true);

                    foreach (Dictionary<string, object> facture in aEnvoyer)
                    {
                        string piece = Texte(facture["DO_Piece"]);
                        bool nouvelle = !etat.Signatures.ContainsKey(piece);
                        resEntetes.Ok++;
                        if (nouvelle) resEntetes.Creations++; else resEntetes.MisesAJour++;
                        resEntetes.Lignes.Add(new LigneTraitee
                        {
                            Ligne = resEntetes.Ok + 1,
                            Statut = nouvelle ? StatutLigne.Cree : StatutLigne.MisAJour,
                            Valeurs = Resume(facture),
                            Remarque = Avoir(facture) ? "Avoir" : string.Empty
                        });
                    }
                    resLignes.Ok = lignes.Count;
                    resLignes.Creations = lignes.Count;
                    entree.Message = string.Format("{0} facture(s) envoyée(s) : {1} nouvelle(s), {2} modifiée(s) ; {3} ligne(s).", aEnvoyer.Count, nouvelles, modifiees, lignes.Count);
                    _journal.Ecrire(entree.Message + " Fichier : " + entree.FichierRetourSortie);
                }

                etat.Signatures = signatures;
                etat.DernierExport = debut;
                Json.Ecrire(_p.FichierEtatExportFactures, etat);
                entree.Statut = StatutTraitement.Succes;
            }
            catch (Exception ex)
            {
                entree.Statut = StatutTraitement.Erreur;
                entree.Message = ex.Message;
                _journal.Ecrire("ERREUR export des factures : " + ex.Message);
            }

            entree.Fin = DateTime.Now;
            _historique.Enregistrer(entree);
            return entree;
        }

        /// <summary>
        /// Entêtes des factures comptabilisées, aux colonnes de l'onglet F_DOCENTETE. Une colonne absente de la base
        /// (champs de facture électronique selon la version de Sage) est renvoyée vide.
        /// </summary>
        private List<Dictionary<string, object>> LireEntetes()
        {
            return SageSql.Requete(_p, RequeteEntetes(SageSql.ColonnesTable(_p, "F_DOCENTETE"), SageSql.ColonnesTable(_p, "F_DOCREGL"),
                                                      _p.InfosLibresDocumentEffectives, TypeFactureComptabilisee));
        }

        /// <summary>DO_Type des factures exportées : 7 = facture comptabilisée (avoirs compris).</summary>
        private const int TypeFactureComptabilisee = 7;

        /// <summary>Requête des entêtes d'un type de document de vente, selon les colonnes présentes dans la base.</summary>
        internal static string RequeteEntetes(HashSet<string> colonnes, HashSet<string> reglements, string[] infosLibres, int typeDocument)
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
                + " FROM F_DOCENTETE e WHERE e.DO_Domaine = 0 AND e.DO_Type = " + typeDocument.ToString(CultureInfo.InvariantCulture)
                + " ORDER BY e.DO_Date, e.DO_Piece";
        }

        /// <summary>Lignes des factures à envoyer, aux colonnes de l'onglet F_DOC_LIGNES VENTES, plus DL_PieceBL.</summary>
        private List<Dictionary<string, object>> LireLignes(HashSet<string> pieces)
        {
            return SageSql.Requete(_p, RequeteLignes(SageSql.ColonnesTable(_p, "F_DOCLIGNE"), TypeFactureComptabilisee))
                .Where(l => pieces.Contains(Texte(l["DO_Piece"])))
                .ToList();
        }

        /// <summary>Requête des lignes d'un type de document de vente, selon les colonnes présentes dans la base.</summary>
        internal static string RequeteLignes(HashSet<string> colonnes, int typeDocument)
        {
            var select = DocumentVenteImport.ChampsLignes
                .Select(c => colonnes.Contains(c.Nom) ? "l.[" + c.Nom + "] AS [" + c.Nom + "]" : "NULL AS [" + c.Nom + "]")
                .ToList();
            select.Add(colonnes.Contains(ColonnePieceBL) ? "l.DL_PieceBL AS [" + ColonnePieceBL + "]" : "NULL AS [" + ColonnePieceBL + "]");
            string ordre = colonnes.Contains("DL_Ligne") ? "l.DO_Piece, l.DL_Ligne" : "l.DO_Piece";
            return "SELECT " + string.Join(", ", select)
                + " FROM F_DOCLIGNE l WHERE l.DO_Domaine = 0 AND l.DO_Type = " + typeDocument.ToString(CultureInfo.InvariantCulture)
                + " ORDER BY " + ordre;
        }

        internal static void Ecrire(string fichier, List<Dictionary<string, object>> entetes, List<Dictionary<string, object>> lignes)
        {
            using (var classeur = new XLWorkbook())
            {
                // Exactement les colonnes de l'import (décision du 01/12/2026 : pas de colonne ajoutée ; le lien avec
                // Flowork se fait par DO_Ref). DO_DateEcheance reste lue pour la signature (renvoi si l'échéance change).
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

        /// <summary>Ce qui, en changeant, justifie de renvoyer la facture : statut RFE, règlement, total, échéance.</summary>
        private static string Signature(Dictionary<string, object> facture)
        {
            return string.Join("|", new[] { "DO_EStatut", "DO_MontantRegle", "DO_TotalTTC", ColonneEcheance }
                .Select(c => Convert.ToString(facture[c], CultureInfo.InvariantCulture)));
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
            foreach (string champ in new[] { "DO_Piece", "DO_Tiers", "DO_Date", "DO_Ref", "DO_TotalHTNet", "DO_TotalTTC", "DO_EStatut", "DO_MontantRegle", ColonneEcheance })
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
