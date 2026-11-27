/*
 * ImportRowCsvExporter.cs — Export CSV des résultats d'import avec colonne Raison.
 *
 * Rôle : sérialiser les lignes traitées dans un format compatible Excel.
 * Responsabilité : en-têtes, échappement CSV et encodage UTF-8 BOM.
 * Utilité : partagé entre RunDrawer et l'historique (MainForm.Dashboard).
 */
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using FlorenceDore.Connecteur.App.Models;

namespace FlorenceDore.Connecteur.App.UI
{
    /// <summary>Export CSV unifié des résultats ligne à ligne.</summary>
    internal static class ImportRowCsvExporter
    {
        /// <summary>
        /// Exporte les lignes visibles avec colonnes données, Statut et Raison.
        /// </summary>
        public static void Export(
            string filePath,
            IList<ImportRowResult> rows,
            IList<ImportError> errors = null)
        {
            if (string.IsNullOrWhiteSpace(filePath) || rows == null || rows.Count == 0)
                return;

            ImportErrorFormatter.EnrichRows(rows, errors);

            var rowList = rows as List<ImportRowResult> ?? rows.ToList();
            var columns = ImportRowColumns.ForExport(rowList);
            var lines = new List<string>
            {
                "#;" + string.Join(";", columns.Select(c => Escape(c.Label))) + ";Statut;Raison"
            };

            foreach (ImportRowResult row in rows)
            {
                string data = string.Join(";",
                    columns.Select(c => Escape(row.Cells.TryGetValue(c.Key, out string v) ? v : "")));
                string statut = Escape(ImportRowColumns.StatusLabel(row.Status));
                string raison = Escape(ImportErrorFormatter.ResolveForRow(row, errors));
                lines.Add($"{row.LineNumber};{data};{statut};{raison}");
            }

            File.WriteAllText(filePath, string.Join("\r\n", lines), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }

        private static string Escape(string value) =>
            (value ?? "")
                .Replace(";", ",")
                .Replace("\r", " ")
                .Replace("\n", " ");
    }
}
