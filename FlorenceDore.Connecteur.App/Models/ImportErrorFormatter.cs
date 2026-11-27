/*
 * ImportErrorFormatter.cs — Formatage unifié des raisons d'erreur d'import.
 *
 * Rôle : produire des messages lisibles pour l'UI, les exports et les pop-ups.
 * Responsabilité : centraliser la résolution erreur ligne / erreurs globales.
 * Utilité : évite la duplication entre RunDrawer, l'export CSV et la popup d'erreur.
 */
using System.Collections.Generic;
using System.Linq;

namespace FlorenceDore.Connecteur.App.Models
{
    /// <summary>Formate et résout les raisons d'erreur des imports.</summary>
    public static class ImportErrorFormatter
    {
        /// <summary>Formate une erreur unitaire : colonne — message — valeur.</summary>
        public static string Format(ImportError error)
        {
            if (error == null || string.IsNullOrWhiteSpace(error.Message))
                return "";

            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(error.ColumnName))
                parts.Add(error.ColumnName.Trim());
            parts.Add(error.Message.Trim());
            if (!string.IsNullOrWhiteSpace(error.Value))
                parts.Add($"valeur « {error.Value.Trim()} »");
            return string.Join(" — ", parts);
        }

        /// <summary>Résout la raison affichable pour une ligne (champ Error ou liste Errors).</summary>
        public static string ResolveForRow(ImportRowResult row, IEnumerable<ImportError> errors = null)
        {
            if (row == null)
                return "";

            if (!string.IsNullOrWhiteSpace(row.Error))
                return row.Error.Trim();

            if (errors == null)
                return "";

            var parts = errors
                .Where(e => e.LineNumber == row.LineNumber && !string.IsNullOrWhiteSpace(e.Message))
                .Select(Format)
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .ToList();

            return string.Join(" · ", parts);
        }

        /// <summary>Complète row.Error depuis la liste Errors quand le champ est vide.</summary>
        public static void EnrichRows(IList<ImportRowResult> rows, IEnumerable<ImportError> errors = null)
        {
            if (rows == null || rows.Count == 0)
                return;

            foreach (ImportRowResult row in rows)
            {
                if (row.Status != ImportRowStatus.Error)
                    continue;
                if (!string.IsNullOrWhiteSpace(row.Error))
                    continue;

                string msg = ResolveForRow(row, errors);
                if (!string.IsNullOrWhiteSpace(msg))
                    row.Error = msg;
            }
        }

        /// <summary>Messages détaillés pour une ligne en erreur (pop-up).</summary>
        public static IEnumerable<string> FormatRowDetails(ImportRowResult row, IEnumerable<ImportError> errors)
        {
            if (row == null)
                yield break;

            if (!string.IsNullOrWhiteSpace(row.Error))
            {
                yield return $"Ligne {row.LineNumber} — {row.Error.Trim()}";
                yield break;
            }

            bool any = false;
            if (errors != null)
            {
                foreach (ImportError err in errors.Where(e => e.LineNumber == row.LineNumber))
                {
                    string formatted = Format(err);
                    if (string.IsNullOrWhiteSpace(formatted))
                        continue;
                    any = true;
                    yield return $"Ligne {row.LineNumber} — {formatted}";
                }
            }

            if (!any)
                yield return $"Ligne {row.LineNumber} — Erreur sans détail disponible.";
        }

        /// <summary>Toutes les erreurs d'un import (lignes + erreurs globales).</summary>
        public static IEnumerable<string> FormatAllDetails(
            IEnumerable<ImportRowResult> rows,
            IEnumerable<ImportError> errors)
        {
            var seenLines = new HashSet<int>();
            if (rows != null)
            {
                foreach (ImportRowResult row in rows.Where(r => r.Status == ImportRowStatus.Error))
                {
                    seenLines.Add(row.LineNumber);
                    foreach (string msg in FormatRowDetails(row, errors))
                        yield return msg;
                }
            }

            if (errors == null)
                yield break;

            foreach (ImportError err in errors)
            {
                if (err.LineNumber > 0 && seenLines.Contains(err.LineNumber))
                    continue;

                string formatted = Format(err);
                if (string.IsNullOrWhiteSpace(formatted))
                    continue;

                string prefix = err.LineNumber > 0
                    ? $"Ligne {err.LineNumber}"
                    : "Erreur globale";
                yield return $"{prefix} — {formatted}";
            }
        }
    }
}
