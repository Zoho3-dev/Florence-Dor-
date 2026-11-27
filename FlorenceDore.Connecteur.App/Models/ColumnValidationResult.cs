/*
 * ---------------------------------------------------------------------------
 * Fichier : Models/ColumnValidationResult.cs
 * Rôle : Résultat du contrôle de structure (en-têtes Excel) d'un onglet.
 * Responsabilité : Lister les colonnes manquantes, inconnues et détectées.
 * Utilité : Affiché par le détail d'exécution quand un onglet est rejeté pour en-têtes non conformes.
 * Interactions : Construit par ImportHistoryStore à partir de ResultatOnglet (moteur) ; consommé par RunDrawer.
 *   Un onglet aux colonnes simplement déplacées (ordre incorrect) n'a ni manquante ni inconnue :
 *   il est signalé par une ImportError, pas par ce résultat.
 * ---------------------------------------------------------------------------
 */
using System.Collections.Generic;
using System.Text;

namespace FlorenceDore.Connecteur.App.Models
{
    /// <summary>Résultat de la validation structurelle des colonnes Excel.</summary>
    public sealed class ColumnValidationResult
    {
        /// <summary>Colonnes attendues absentes du fichier.</summary>
        public List<string> Missing { get; } = new();

        /// <summary>Colonnes du fichier inconnues du dictionnaire.</summary>
        public List<string> Unknown { get; } = new();

        /// <summary>Colonnes lues dans le fichier.</summary>
        public List<string> Detected { get; } = new();

        /// <summary>Indique si aucune colonne ne manque et aucune n'est inconnue.</summary>
        public bool IsValid => Missing.Count == 0 && Unknown.Count == 0;

        /// <summary>Message détaillé et exploitable pour l'utilisateur métier.</summary>
        public string FormatMessage(string importName)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Le fichier « {importName} » est invalide.");
            sb.AppendLine();

            if (Missing.Count > 0)
            {
                sb.AppendLine("Colonnes manquantes :");
                foreach (string col in Missing)
                    sb.AppendLine("  - " + col);
                sb.AppendLine();
            }

            if (Unknown.Count > 0)
            {
                sb.AppendLine("Colonnes inconnues :");
                foreach (string col in Unknown)
                    sb.AppendLine("  - " + col);
                sb.AppendLine();
            }

            if (Detected.Count > 0)
            {
                sb.AppendLine("Colonnes détectées :");
                foreach (string col in Detected)
                    sb.AppendLine("  - " + col);
                sb.AppendLine();
            }

            sb.Append("Corrigez les en-têtes Excel puis relancez l'import.");
            return sb.ToString();
        }
    }
}
