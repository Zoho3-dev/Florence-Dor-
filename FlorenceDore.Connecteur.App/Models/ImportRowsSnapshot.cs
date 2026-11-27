/*
 * ImportRowsSnapshot.cs — Instantané des résultats ligne à ligne d'un import.
 *
 * Rôle : regrouper les résultats détaillés et les erreurs globales pour un enregistrement donné.
 * Responsabilité : servir de conteneur sérialisable vers JSON pour la persistance des détails.
 * Utilité : permet la consultation ultérieure du détail d'un import depuis l'historique.
 * Interactions : ImportRowResult, ImportError, ImportHistoryStore ; consommé par les vues de détail.
 */
using System.Collections.Generic;

namespace FlorenceDore.Connecteur.App.Models
{
    /// <summary>
    /// Instantané persisté des lignes traitées et des erreurs associées à un import.
    /// </summary>
    public class ImportRowsSnapshot
    {
        /// <summary>Résultats détaillés par ligne.</summary>
        public List<ImportRowResult> Rows { get; set; } = new List<ImportRowResult>();

        /// <summary>Erreurs globales complémentaires aux erreurs ligne à ligne.</summary>
        public List<ImportError> Errors { get; set; } = new List<ImportError>();

        /// <summary>Colonnes manquantes (validation structurelle).</summary>
        public List<string> MissingColumns { get; set; }

        /// <summary>Colonnes inconnues (validation structurelle).</summary>
        public List<string> UnknownColumns { get; set; }

        /// <summary>Colonnes détectées dans le fichier (validation structurelle).</summary>
        public List<string> DetectedColumns { get; set; }
    }
}
