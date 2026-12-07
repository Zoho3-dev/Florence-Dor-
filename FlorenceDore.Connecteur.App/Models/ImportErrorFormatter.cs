/*
 * ImportErrorFormatter.cs — Formatage unifié des raisons d'erreur d'import.
 *
 * Rôle : produire des messages lisibles pour l'UI, les exports et les pop-ups.
 * Responsabilité : une seule règle pour la raison d'une ligne et pour la liste des erreurs d'un import.
 * Utilité : évite la duplication entre RunDrawer, l'export CSV et la popup d'erreur.
 *
 * La raison d'une ligne est portée par la ligne elle-même (ImportRowResult.Error). La liste Errors ne contient que
 * des erreurs globales (onglet rejeté ou absent, traitement), sans numéro de ligne (ImportHistoryStore.LoadSnapshot).
 */
using System.Collections.Generic;
using System.Linq;

namespace FlorenceDore.Connecteur.App.Models
{
    /// <summary>Formate les raisons d'erreur des imports.</summary>
    public static class ImportErrorFormatter
    {
        /// <summary>Formate une erreur globale : colonne — message — valeur.</summary>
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

        /// <summary>Raison affichable d'une ligne (vide si aucune).</summary>
        public static string ResolveForRow(ImportRowResult row) => row?.Error?.Trim() ?? "";

        /// <summary>Message détaillé d'une ligne en erreur (pop-up).</summary>
        public static IEnumerable<string> FormatRowDetails(ImportRowResult row)
        {
            if (row == null)
                yield break;
            string raison = ResolveForRow(row);
            yield return $"Ligne {row.LineNumber} — " + (raison.Length > 0 ? raison : "Erreur sans détail disponible.");
        }

        /// <summary>Toutes les erreurs d'un import : lignes en erreur, puis erreurs globales.</summary>
        public static IEnumerable<string> FormatAllDetails(
            IEnumerable<ImportRowResult> rows,
            IEnumerable<ImportError> errors)
        {
            if (rows != null)
            {
                foreach (ImportRowResult row in rows.Where(r => r.Status == ImportRowStatus.Error))
                    foreach (string msg in FormatRowDetails(row))
                        yield return msg;
            }

            if (errors == null)
                yield break;

            foreach (ImportError err in errors)
            {
                string formatted = Format(err);
                if (!string.IsNullOrWhiteSpace(formatted))
                    yield return "Erreur globale — " + formatted;
            }
        }
    }
}
