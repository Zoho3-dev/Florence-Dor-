/*
 * ---------------------------------------------------------------------------
 * Fichier : Models/ImportError.cs
 * Rôle : Erreur unitaire d'un traitement (ligne rejetée, onglet rejeté, erreur bloquante).
 * Responsabilité : Porter la ligne, la colonne (ou l'onglet), le message et la valeur en cause.
 * Utilité : Alimente le détail d'exécution (RunDrawer), la popup d'erreur et l'export CSV.
 * Interactions : Construite par ImportHistoryStore à partir de l'historique du moteur ;
 *   consommée par ImportErrorFormatter, RunDrawer, ErrorDetailForm, ImportRowCsvExporter.
 * ---------------------------------------------------------------------------
 */
namespace FlorenceDore.Connecteur.App.Models
{
    /// <summary>
    /// Erreur unitaire détectée sur une ligne et une colonne du fichier importé.
    /// </summary>
    public class ImportError
    {
        /// <summary>Numéro de ligne dans le fichier source (base 1, 0 = erreur d'onglet ou de traitement).</summary>
        public int LineNumber { get; set; }

        /// <summary>Nom de la colonne ou de l'onglet concerné.</summary>
        public string ColumnName { get; set; }

        /// <summary>Message d'erreur descriptif.</summary>
        public string Message { get; set; }

        /// <summary>Valeur brute qui a provoqué l'erreur.</summary>
        public string Value { get; set; }

        /// <summary>Représentation textuelle formatée pour l'affichage ou les journaux.</summary>
        public override string ToString() =>
            $"Ligne {LineNumber} [{ColumnName}]: {Message} (valeur: \"{Value}\")";
    }
}
