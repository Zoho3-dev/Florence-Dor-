/*
 * UiFonts.cs — Fabrique centralisée de polices pour l'interface.
 *
 * Rôle : fournir des polices cohérentes à tous les composants personnalisés.
 * Responsabilité : exposer une variante semi-grasse via Segoe UI + Bold (famille « Semibold » invalide).
 * Utilité : harmoniser la typographie des boutons, cartes, lignes d'historique et badges.
 * Interactions : FlatButton, DateField, HistoryRowBuilder, ImportCardFactory et les vues de MainForm.
 */
using System.Drawing;

namespace FlorenceDore.Connecteur.App.UI
{
    /// <summary>
    /// Fabrique de polices d'interface utilisant Segoe UI en gras pour simuler le semi-gras.
    /// </summary>
    internal static class UiFonts
    {
        /// <summary>
        /// Retourne une police Segoe UI en gras à la taille demandée (équivalent semi-gras).
        /// </summary>
        /// <param name="size">Taille de police en points.</param>
        /// <returns>Instance de police prête à l'emploi.</returns>
        public static Font SemiBold(float size) => new Font("Segoe UI", size, FontStyle.Bold);
    }
}
