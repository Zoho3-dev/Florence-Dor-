/*
 * ---------------------------------------------------------------------------
 * Fichier : Services/ImportHistoryStore.cs
 * Rôle : Persistance des exécutions et de leurs lignes détaillées, vue par l'interface.
 * Responsabilité : Exposer l'historique du moteur (dans DossierHistorique, un résumé JSON par traitement
 *   et le détail des lignes dans un fichier à part, lu à la demande)
 *   sous la forme attendue par les composants d'interface : ImportRecord (liste) et
 *   ImportRowsSnapshot (détail ligne à ligne, erreurs, contrôle des colonnes).
 * Utilité : Les imports manuels (interface) et automatiques (console / Planificateur de tâches)
 *   écrivent le même historique ; l'interface affiche donc les deux sans stockage séparé.
 * Interactions : HistoriqueStore et EntreeHistorique (moteur) ; ImportRecord, ImportRowResult,
 *   ImportRowsSnapshot, ImportError, ImportKindResolver ; consommé par MainForm et RunDrawer.
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Linq;
using FlorenceDore.Connecteur.App.Models;
using FlorenceDore.Connecteur.App.UI;
using FlorenceDore.Connecteur.Historique;
using FlorenceDore.Connecteur.Import;

namespace FlorenceDore.Connecteur.App.Services
{
    /// <summary>
    /// Historique des traitements, lu dans le dossier Historique des paramètres.
    /// </summary>
    public static class ImportHistoryStore
    {
        private static HistoriqueStore _store;
        private static readonly Dictionary<string, EntreeHistorique> _cache = new();

        /// <summary>Dossier Historique en cours (paramètres).</summary>
        public static string Dossier { get; private set; }

        /// <summary>Pointe le magasin sur le dossier Historique des paramètres (au démarrage et après enregistrement).</summary>
        public static void Configurer(string dossierHistorique)
        {
            Dossier = dossierHistorique;
            _store = string.IsNullOrWhiteSpace(dossierHistorique) ? null : new HistoriqueStore(dossierHistorique);
            _cache.Clear();
        }

        /// <summary>Exécutions d'import, les plus récentes d'abord.</summary>
        public static List<ImportRecord> LoadAll() => Load(FluxTraitement.Import);

        /// <summary>Traitements d'export, les plus récents d'abord.</summary>
        public static List<ImportRecord> LoadExports() => Load(FluxTraitement.Export);

        private static List<ImportRecord> Load(string flux)
        {
            return LoadEntries()
                .Where(e => string.Equals(e.Flux ?? FluxTraitement.Import, flux, StringComparison.OrdinalIgnoreCase))
                .Select(ToRecord)
                .ToList();
        }

        /// <summary>Tous les traitements (imports et exports), lus en une fois ; ils alimentent aussi <see cref="Get"/>.</summary>
        public static List<EntreeHistorique> LoadEntries()
        {
            _cache.Clear();
            if (_store == null) return new List<EntreeHistorique>();
            var entrees = new List<EntreeHistorique>();
            foreach (EntreeHistorique entree in _store.Charger())
            {
                if (string.IsNullOrEmpty(entree.Id)) continue;
                _cache[entree.Id] = entree;
                entrees.Add(entree);
            }
            return entrees;
        }

        /// <summary>Traitement complet du moteur (fichier retour, journal, onglets).</summary>
        public static EntreeHistorique Get(string recordId)
        {
            if (recordId == null) return null;
            if (!_cache.ContainsKey(recordId)) LoadAll();
            return _cache.TryGetValue(recordId, out EntreeHistorique entree) ? entree : null;
        }

        /// <summary>Convertit un traitement du moteur en ligne d'historique.</summary>
        public static ImportRecord ToRecord(EntreeHistorique entree)
        {
            List<ResultatOnglet> onglets = entree.Onglets ?? new List<ResultatOnglet>();
            int rejetsOnglets = onglets.Count(o => o.Statut == StatutOnglet.Rejete);
            ImportKind kind = ImportKindResolver.FromOnglets(onglets.Select(o => o.Onglet).ToList());
            string libelle = entree.Flux == FluxTraitement.Export ? (entree.Libelle ?? "Export") : ImportKindResolver.Libelle(kind);
            string fichier = entree.Fichier ?? "";
            if (entree.Mode == ModeTraitement.Auto) fichier += "  ·  automatique";
            else if (entree.Mode == ModeTraitement.Simulation) fichier += "  ·  simulation";

            return new ImportRecord
            {
                Id = entree.Id,
                Date = entree.Fin > entree.Debut ? entree.Fin : entree.Debut,
                Import = libelle,
                Fichier = fichier,
                Lignes = onglets.Sum(o => o.Ok + o.Rejets + o.DejaImportes),
                Creations = onglets.Sum(o => o.Creations),
                Maj = onglets.Sum(o => o.MisesAJour),
                Erreurs = onglets.Sum(o => o.Rejets) + rejetsOnglets,
                Statut = entree.Statut == StatutTraitement.Succes ? "ok" : "erreur"
            };
        }

        /// <summary>
        /// Détail ligne à ligne d'un traitement : lignes, erreurs (lignes, onglets, traitement)
        /// et contrôle des colonnes des onglets rejetés.
        /// </summary>
        public static ImportRowsSnapshot LoadSnapshot(string recordId)
        {
            EntreeHistorique entree = Get(recordId);
            if (entree == null) return null;
            _store?.ChargerLignes(entree);

            List<ResultatOnglet> onglets = entree.Onglets ?? new List<ResultatOnglet>();
            bool complet = ImportKindResolver.FromOnglets(onglets.Select(o => o.Onglet).ToList()) == ImportKind.Complet;
            var snapshot = new ImportRowsSnapshot();

            foreach (ResultatOnglet onglet in onglets)
            {
                ImportKind kindOnglet = ImportKindResolver.FromOnglet(onglet.Onglet);
                string libelleOnglet = kindOnglet == ImportKind.Complet ? onglet.Libelle : ImportKindResolver.Libelle(kindOnglet);

                foreach (LigneTraitee ligne in onglet.Lignes ?? new List<LigneTraitee>())
                    snapshot.Rows.Add(ToRowResult(ligne, onglet, kindOnglet, libelleOnglet, complet));

                AddOngletErrors(snapshot, onglet, libelleOnglet, complet);
            }

            if (entree.Statut == StatutTraitement.Erreur && !string.IsNullOrWhiteSpace(entree.Message))
                snapshot.Errors.Add(new ImportError { LineNumber = 0, ColumnName = "Traitement", Message = entree.Message });

            return snapshot;
        }

        /// <summary>Convertit une ligne traitée du moteur en ligne du détail (statut, raison et cellules).</summary>
        private static ImportRowResult ToRowResult(LigneTraitee ligne, ResultatOnglet onglet, ImportKind kindOnglet,
            string libelleOnglet, bool complet)
        {
            var row = new ImportRowResult
            {
                LineNumber = ligne.Ligne,
                Status = ToStatus(ligne.Statut),
                // La raison est aussi affichée pour un document déjà importé (« non modifié »).
                Error = ligne.Statut == StatutLigne.Rejet || ligne.Statut == StatutLigne.DejaImporte ? (ligne.Remarque ?? "") : ""
            };
            Dictionary<string, string> valeurs = ligne.Valeurs ?? new Dictionary<string, string>();
            if (complet)
            {
                row.Cells[ImportRowColumns.KeyOnglet] = libelleOnglet;
                row.Cells[ImportRowColumns.KeyCle] = Cle(kindOnglet, valeurs);
                row.Cells[ImportRowColumns.KeyLibelle] = LibelleLigne(valeurs);
                // N° et type de pièce gardés (non affichés) pour ouvrir le document dans Sage au double-clic.
                if (kindOnglet == ImportKind.DocumentsVente)
                    foreach (string cle in new[] { "DO_Piece", "DO_Type" })
                        if (valeurs.TryGetValue(cle, out string valeur)) row.Cells[cle] = valeur ?? "";
            }
            else
            {
                foreach (KeyValuePair<string, string> v in valeurs)
                    row.Cells[v.Key] = v.Value ?? "";
                if (kindOnglet == ImportKind.DocumentsVente)
                {
                    // Entêtes et lignes dans un même tableau : client sous la même colonne.
                    bool ligneArticle = string.Equals(onglet.Onglet, Onglets.LignesVente, StringComparison.OrdinalIgnoreCase);
                    row.Cells[ImportRowColumns.KeyPartie] = ligneArticle ? "Ligne" : "Entête";
                    if (ligneArticle && valeurs.TryGetValue("CT_Num", out string client))
                        row.Cells["DO_Tiers"] = client ?? "";
                }
            }
            return row;
        }

        /// <summary>Ajoute les erreurs d'un onglet (rejeté, absent ou averti) et, s'il est rejeté, ses colonnes en cause.</summary>
        private static void AddOngletErrors(ImportRowsSnapshot snapshot, ResultatOnglet onglet, string libelleOnglet, bool complet)
        {
            if (onglet.Statut == StatutOnglet.Rejete)
            {
                snapshot.Errors.Add(new ImportError { LineNumber = 0, ColumnName = libelleOnglet, Message = onglet.Message });
                if ((onglet.ColonnesManquantes?.Count ?? 0) > 0 || (onglet.ColonnesInconnues?.Count ?? 0) > 0)
                {
                    string prefixe = complet ? libelleOnglet + " : " : "";
                    snapshot.MissingColumns ??= new List<string>();
                    snapshot.UnknownColumns ??= new List<string>();
                    snapshot.DetectedColumns ??= new List<string>();
                    snapshot.MissingColumns.AddRange((onglet.ColonnesManquantes ?? new List<string>()).Select(c => prefixe + c));
                    snapshot.UnknownColumns.AddRange((onglet.ColonnesInconnues ?? new List<string>()).Select(c => prefixe + c));
                    snapshot.DetectedColumns.AddRange((onglet.ColonnesDetectees ?? new List<string>()).Select(c => prefixe + c));
                }
            }
            else if (onglet.Statut == StatutOnglet.Absent)
            {
                snapshot.Errors.Add(new ImportError { LineNumber = 0, ColumnName = libelleOnglet, Message = onglet.Message ?? StatutOnglet.MessageAbsent });
            }
            else if (!string.IsNullOrWhiteSpace(onglet.Message))
            {
                // Avertissement sans rejet (ex. LI_No / CT_No non renvoyés faute de lecture SQL).
                snapshot.Errors.Add(new ImportError { LineNumber = 0, ColumnName = libelleOnglet, Message = onglet.Message });
            }
        }

        /// <summary>Contrôle des colonnes d'un traitement (null si aucun onglet n'a de colonne manquante ou inconnue).</summary>
        public static ColumnValidationResult LoadColumnValidation(ImportRowsSnapshot snapshot)
        {
            if (snapshot == null
                || ((snapshot.MissingColumns?.Count ?? 0) == 0 && (snapshot.UnknownColumns?.Count ?? 0) == 0))
                return null;
            var result = new ColumnValidationResult();
            if (snapshot.MissingColumns != null) result.Missing.AddRange(snapshot.MissingColumns);
            if (snapshot.UnknownColumns != null) result.Unknown.AddRange(snapshot.UnknownColumns);
            if (snapshot.DetectedColumns != null) result.Detected.AddRange(snapshot.DetectedColumns);
            return result;
        }

        /// <summary>Supprime une exécution (le fichier retour archivé est conservé).</summary>
        public static bool Delete(string recordId)
        {
            _cache.Remove(recordId ?? "");
            return _store != null && _store.Supprimer(recordId);
        }

        /// <summary>Vide l'historique ; retourne le nombre d'exécutions supprimées.</summary>
        public static int DeleteAll()
        {
            _cache.Clear();
            return _store == null ? 0 : _store.SupprimerTout();
        }

        private static ImportRowStatus ToStatus(string statut) => statut switch
        {
            StatutLigne.Cree => ImportRowStatus.Created,
            StatutLigne.Rejet => ImportRowStatus.Error,
            StatutLigne.DejaImporte => ImportRowStatus.AlreadyImported,
            _ => ImportRowStatus.Updated
        };

        private static string Cle(ImportKind kind, Dictionary<string, string> v)
        {
            string Val(string k) => v.TryGetValue(k, out string s) ? s ?? "" : "";
            string Joindre(params string[] parts) => string.Join(" · ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
            return kind switch
            {
                ImportKind.Clients => Val("CT_Num"),
                ImportKind.Contacts => Joindre(Val("CT_Num"), Val("CT_Nom"), Val("CT_Prenom")),
                ImportKind.LieuxLivraison => Joindre(Val("CT_Num"), Val("LI_Intitule")),
                ImportKind.FamillesArticles => Val("FA_CodeFamille"),
                ImportKind.FamillesClients => Val("FA_CodeFamille"),
                ImportKind.Articles => Val("AR_Ref"),
                ImportKind.DocumentsVente => Joindre(Val("DO_Piece"), Val("DO_Tiers"), Val("AR_Ref")),
                _ => ""
            };
        }

        private static string LibelleLigne(Dictionary<string, string> v)
        {
            foreach (string k in new[] { "CT_Intitule", "AR_Design", "FA_Intitule", "LI_Ville", "CT_Fonction", "DO_Coord03", "DL_Design" })
                if (v.TryGetValue(k, out string s) && !string.IsNullOrWhiteSpace(s)) return s;
            return "";
        }
    }
}
