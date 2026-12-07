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
    }
}
