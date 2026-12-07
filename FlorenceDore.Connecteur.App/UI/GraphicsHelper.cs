/*
 * GraphicsHelper.cs — Utilitaires de dessin GDI+ partagés par l'interface.
 *
 * Rôle : centraliser la création de formes arrondies et de boîtes d'icônes réutilisables.
 * Responsabilité : produire des GraphicsPath et des panneaux d'icône avec rendu anti-aliasé.
 * Utilité : un seul code de dessin pour les coins arrondis et les icônes de toute l'interface.
 * Interactions : Card, FlatButton, NavItem, DateField, HistoryRowBuilder, HistoryTable, ImportCardFactory,
 *   RunDrawer et les vues de MainForm.
 */
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FlorenceDore.Connecteur.App.UI
{
    /// <summary>
    /// Fonctions utilitaires de dessin : chemins arrondis et boîtes d'icônes Segoe MDL2.
    /// </summary>
    internal static class GraphicsHelper
    {
        /// <summary>
        /// Rectangle à coins arrondis réduit d'un pixel à droite et en bas, pour que le trait de bordure reste visible.
        /// </summary>
        /// <param name="bounds">Rectangle englobant.</param>
        /// <param name="radius">Rayon des coins en pixels.</param>
        /// <returns>Chemin graphique prêt à être rempli ou contouré.</returns>
        public static GraphicsPath CreateRoundedPath(Rectangle bounds, int radius)
        {
            bounds.Width = Math.Max(bounds.Width - 1, 1);
            bounds.Height = Math.Max(bounds.Height - 1, 1);
            return CreateRoundedPathExact(bounds, radius);
        }

        /// <summary>Rectangle à coins arrondis occupant exactement <paramref name="bounds"/> (fond sans bordure, région de découpe).</summary>
        public static GraphicsPath CreateRoundedPathExact(Rectangle bounds, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int diameter = radius * 2;
            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>
        /// Crée un panneau carré affichant un glyphe Segoe MDL2 sur fond arrondi.
        /// </summary>
        /// <param name="glyph">Caractère Unicode du glyphe MDL2.</param>
        /// <param name="background">Couleur de fond de la boîte.</param>
        /// <param name="foreground">Couleur du glyphe.</param>
        /// <param name="size">Taille du panneau (carré).</param>
        /// <param name="glyphSize">Taille de police du glyphe.</param>
        /// <param name="hostBackColor">Couleur de fond du conteneur parent (transparence simulée).</param>
        /// <returns>Panneau prêt à être positionné dans un conteneur.</returns>
        public static Panel CreateIconBox(string glyph, Color background, Color foreground, int size, float glyphSize, Color hostBackColor)
        {
            Panel box = new Panel { Size = new Size(size, size), BackColor = hostBackColor };
            box.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using GraphicsPath path = CreateRoundedPath(box.ClientRectangle, 10);
                using SolidBrush fill = new SolidBrush(background);
                e.Graphics.FillPath(fill, path);
                using Font iconFont = new Font("Segoe MDL2 Assets", glyphSize);
                using SolidBrush text = new SolidBrush(foreground);
                using StringFormat format = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                e.Graphics.DrawString(glyph, iconFont, text, box.ClientRectangle, format);
            };
            return box;
        }
    }
}
