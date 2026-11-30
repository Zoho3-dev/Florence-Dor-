/*
 * ImportRowColumns.cs — Résolution des colonnes affichées et exportées pour les résultats d'import.
 *
 * Rôle : déterminer quelles colonnes du fichier Flowork afficher selon l'onglet importé.
 * Interactions : ImportKind, ImportRowResult, ImportRowStatus ; consommé par le drawer de détail et l'export.
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using FlorenceDore.Connecteur.App.Models;

namespace FlorenceDore.Connecteur.App.UI
{
    /// <summary>
    /// Résout les colonnes pertinentes et fournit les libellés et couleurs de statut pour le tableau de détail.
    /// </summary>
    public static class ImportRowColumns
    {
        /// <summary>Clé de cellule « onglet » des lignes d'un import complet.</summary>
        public const string KeyOnglet = "Onglet";

        /// <summary>Clé de cellule « clé de rapprochement » des lignes d'un import complet.</summary>
        public const string KeyCle = "Clé";

        /// <summary>Clé de cellule « libellé » (intitulé, nom, désignation) des lignes d'un import complet.</summary>
        public const string KeyLibelle = "Libellé";

        /// <summary>Clé de cellule « partie » des documents de vente : « Entête » ou « Ligne ».</summary>
        public const string KeyPartie = "Partie";

        /// <summary>Association entre clé technique et libellé d'affichage d'une colonne.</summary>
        /// <param name="Required">Si true, la colonne ne peut pas être masquée dans le sélecteur.</param>
        /// <param name="DefaultVisible">Si true, visible à l'ouverture du drawer.</param>
        public record ColumnDef(string Key, string Label, bool Required = false, bool DefaultVisible = true);

        private readonly record struct ColumnSpec(string Label, bool Required, bool DefaultVisible, string[] Names);

        /// <summary>
        /// Retourne les colonnes candidates pour le tableau de détail (présentes dans les données).
        /// </summary>
        public static List<ColumnDef> ForDisplay(ImportKind kind, List<ImportRowResult> rows)
        {
            if (rows == null || rows.Count == 0)
                return new List<ColumnDef>();

            var keys = CollectKeys(rows);
            return kind switch
            {
                ImportKind.Complet => ResolveColumns(keys, new[]
                {
                    new ColumnSpec("Onglet", true, true, new[] { ImportRowColumns.KeyOnglet }),
                    new ColumnSpec("Clé", true, true, new[] { ImportRowColumns.KeyCle }),
                    new ColumnSpec("Libellé", false, true, new[] { ImportRowColumns.KeyLibelle })
                }),
                ImportKind.FamillesClients => ResolveColumns(keys, new[]
                {
                    new ColumnSpec("Code famille", true, true, new[] { "FA_CodeFamille" }),
                    new ColumnSpec("Intitulé", true, true, new[] { "FA_Intitule" })
                }),
                ImportKind.Clients => ResolveColumns(keys, new[]
                {
                    new ColumnSpec("N° compte", true, true, new[] { "CT_Num" }),
                    new ColumnSpec("Intitulé", true, true, new[] { "CT_Intitule" }),
                    new ColumnSpec("Famille", false, true, new[] { "FA_CodeFamille" }),
                    new ColumnSpec("Collectif", false, true, new[] { "CG_NumPrinc" }),
                    new ColumnSpec("Ville", false, true, new[] { "CT_Ville" }),
                    new ColumnSpec("Pays", false, true, new[] { "CT_Pays" }),
                    new ColumnSpec("ID Flowork", false, true, new[] { "CT_InformationLibre01" }),
                    new ColumnSpec("Payeur", false, false, new[] { "CT_NumPayeur" }),
                    new ColumnSpec("SIRET", false, false, new[] { "CT_Siret" }),
                    new ColumnSpec("N° TVA", false, false, new[] { "CT_Identifiant" }),
                    new ColumnSpec("Téléphone", false, false, new[] { "CT_Telephone" }),
                    new ColumnSpec("E-mail", false, false, new[] { "CT_EMail" })
                }),
                ImportKind.Contacts => ResolveColumns(keys, new[]
                {
                    new ColumnSpec("N° client", true, true, new[] { "CT_Num" }),
                    new ColumnSpec("Nom", true, true, new[] { "CT_Nom" }),
                    new ColumnSpec("Prénom", false, true, new[] { "CT_Prenom" }),
                    new ColumnSpec("Fonction", false, true, new[] { "CT_Fonction" }),
                    new ColumnSpec("E-mail", false, true, new[] { "CT_EMail" }),
                    new ColumnSpec("Téléphone", false, false, new[] { "CT_Telephone" }),
                    new ColumnSpec("Portable", false, false, new[] { "CT_TelPortable" }),
                    new ColumnSpec("Service", false, false, new[] { "N_Service" }),
                    new ColumnSpec("Type contact", false, false, new[] { "N_Contact" })
                }),
                ImportKind.LieuxLivraison => ResolveColumns(keys, new[]
                {
                    new ColumnSpec("N° client", true, true, new[] { "CT_Num" }),
                    new ColumnSpec("Intitulé", true, true, new[] { "LI_Intitule" }),
                    new ColumnSpec("Ville", false, true, new[] { "LI_Ville" }),
                    new ColumnSpec("Pays", false, true, new[] { "LI_Pays" }),
                    new ColumnSpec("Principal", false, true, new[] { "LI_Principal" }),
                    new ColumnSpec("Adresse", false, false, new[] { "LI_Adresse" }),
                    new ColumnSpec("Code postal", false, false, new[] { "LI_CodePostal" }),
                    new ColumnSpec("Contact", false, false, new[] { "LI_Contact" })
                }),
                ImportKind.FamillesArticles => ResolveColumns(keys, new[]
                {
                    new ColumnSpec("Code famille", true, true, new[] { "FA_CodeFamille" }),
                    new ColumnSpec("Intitulé", true, true, new[] { "FA_Intitule" })
                }),
                ImportKind.Articles => ResolveColumns(keys, new[]
                {
                    new ColumnSpec("Référence", true, true, new[] { "AR_Ref" }),
                    new ColumnSpec("Désignation", true, true, new[] { "AR_Design" }),
                    new ColumnSpec("Famille", false, true, new[] { "FA_CodeFamille" }),
                    new ColumnSpec("Prix de vente", false, true, new[] { "AR_PrixVen" }),
                    new ColumnSpec("Code taxe", false, true, new[] { "AR_CodeTaxe" }),
                    new ColumnSpec("Compte de vente", false, false, new[] { "AR_CompteComptableVente" }),
                    new ColumnSpec("Langue 1", false, false, new[] { "AR_Langue1" }),
                    new ColumnSpec("Langue 2", false, false, new[] { "AR_Langue2" })
                }),
                // Entêtes et lignes dans le même tableau : la colonne « Partie » les distingue.
                ImportKind.DocumentsVente => ResolveColumns(keys, new[]
                {
                    new ColumnSpec("Partie", true, true, new[] { KeyPartie }),
                    new ColumnSpec("N° pièce", true, true, new[] { "DO_Piece" }),
                    new ColumnSpec("Client", true, true, new[] { "DO_Tiers" }),
                    new ColumnSpec("Article", false, true, new[] { "AR_Ref" }),
                    new ColumnSpec("Qté", false, true, new[] { "DL_Qte" }),
                    new ColumnSpec("Date", false, false, new[] { "DO_Date" }),
                    new ColumnSpec("Événement", false, false, new[] { "DO_Coord03" }),
                    new ColumnSpec("Désignation", false, false, new[] { "DL_Design" }),
                    new ColumnSpec("PU HT", false, false, new[] { "DL_PrixUnitaire" }),
                    new ColumnSpec("Total HT", false, false, new[] { "DO_TotalHT" }),
                    new ColumnSpec("Réf. devis", false, false, new[] { "DO_Ref" }),
                    new ColumnSpec("N° PO", false, false, new[] { "DO_Coord01" }),
                    new ColumnSpec("Centre de coût", false, false, new[] { "DO_Coord02" }),
                    new ColumnSpec("Lieu (LI_No)", false, false, new[] { "LI_No" }),
                    new ColumnSpec("Contact", false, false, new[] { "DO_Contact" }),
                    new ColumnSpec("Remise", false, false, new[] { "DL_Remise01REM_Valeur" })
                }),
                _ => ForExport(rows).Select(c => c with { Required = false, DefaultVisible = true }).ToList()
            };
        }

        /// <summary>
        /// Filtre les colonnes disponibles selon la sélection utilisateur (les Required restent toujours visibles).
        /// </summary>
        public static List<ColumnDef> ApplySelection(IEnumerable<ColumnDef> available, ISet<string> selectedKeys)
        {
            var list = available?.ToList() ?? new List<ColumnDef>();
            if (list.Count == 0)
                return list;

            selectedKeys ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            return list
                .Where(c => c.Required || selectedKeys.Contains(c.Key))
                .ToList();
        }

        /// <summary>Sélection initiale : colonnes Required + DefaultVisible présentes dans les données.</summary>
        public static HashSet<string> DefaultSelection(IEnumerable<ColumnDef> available) =>
            new HashSet<string>(
                (available ?? Enumerable.Empty<ColumnDef>())
                    .Where(c => c.Required || c.DefaultVisible)
                    .Select(c => c.Key),
                StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Retourne toutes les colonnes présentes dans les données, pour l'export CSV complet.
        /// </summary>
        public static List<ColumnDef> ForExport(List<ImportRowResult> rows)
        {
            if (rows == null || rows.Count == 0)
                return new List<ColumnDef>();

            var keys = CollectKeys(rows);
            return keys.Select(k => new ColumnDef(k, k)).ToList();
        }

        private static List<string> CollectKeys(List<ImportRowResult> rows)
        {
            var keys = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows)
            {
                foreach (var key in row.Cells.Keys)
                {
                    if (seen.Add(key))
                        keys.Add(key);
                }
            }
            return keys;
        }

        private static List<ColumnDef> ResolveColumns(List<string> keys, ColumnSpec[] specs)
        {
            var result = new List<ColumnDef>();
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var spec in specs)
            {
                string key = FindKey(keys, spec.Names);
                if (key == null || !used.Add(key))
                    continue;
                result.Add(new ColumnDef(key, spec.Label, spec.Required, spec.DefaultVisible));
            }
            return result;
        }

        private static string FindKey(IEnumerable<string> keys, string[] names)
        {
            foreach (string name in names)
            {
                string found = keys.FirstOrDefault(k =>
                    string.Equals(k.Trim(), name, StringComparison.OrdinalIgnoreCase));
                if (found != null)
                    return found;
            }
            return null;
        }

        /// <summary>Retourne le libellé français court associé à un statut de ligne.</summary>
        public static string StatusLabel(ImportRowStatus status) => status switch
        {
            ImportRowStatus.Created => "Créée",
            ImportRowStatus.Updated => "MAJ",
            ImportRowStatus.Error => "Erreur",
            ImportRowStatus.AlreadyImported => "Déjà importé",
            _ => ""
        };

        /// <summary>
        /// Retourne les couleurs de fond et de texte du badge de statut pour une ligne.
        /// </summary>
        public static (Color bg, Color fg) StatusBadgeColors(ImportRowStatus status, bool dark) => status switch
        {
            ImportRowStatus.Created => (
                dark ? Color.FromArgb(30, 52, 42) : Color.FromArgb(232, 248, 240),
                dark ? Color.FromArgb(74, 200, 130) : Color.FromArgb(61, 184, 122)),
            ImportRowStatus.Error => (
                dark ? Color.FromArgb(58, 36, 40) : Color.FromArgb(252, 236, 236),
                dark ? Color.FromArgb(240, 104, 104) : Color.FromArgb(224, 82, 82)),
            // Avertissement (orange) : document déjà dans Sage, non modifié.
            ImportRowStatus.AlreadyImported => (
                dark ? Color.FromArgb(58, 46, 28) : Color.FromArgb(255, 244, 229),
                dark ? Color.FromArgb(240, 170, 80) : Color.FromArgb(214, 130, 32)),
            _ => (
                dark ? Color.FromArgb(42, 42, 72) : Color.FromArgb(238, 240, 252),
                dark ? Color.FromArgb(122, 114, 236) : Color.FromArgb(92, 79, 224))
        };
    }
}
