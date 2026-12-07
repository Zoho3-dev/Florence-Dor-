/*
 * Card.cs — Panneau personnalisé à coins arrondis avec bandeau d'accent optionnel.
 *
 * Rôle : fournir un conteneur visuel cohérent pour les cartes d'import et les blocs d'information.
 * Responsabilité : dessiner un rectangle arrondi, une bordure et un bandeau coloré en haut,
 *   et clipper le contenu (Region) pour que les tableaux / Dock.Fill respectent les coins.
 * Utilité : base réutilisable pour structurer l'interface avec un style moderne.
 * Interactions : consommée par ImportCardFactory, historiques, Export ; hérite de Panel WinForms.
 */
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FlorenceDore.Connecteur.App.UI
{
    /// <summary>
    /// Panneau à coins arrondis avec bordure personnalisable et bandeau d'accent en haut.
    /// </summary>
    public class Card : Panel
    {
        private int _radius = 14;

        /// <summary>Couleur du bandeau d'accent supérieur.</summary>
        public Color AccentColor { get; set; } = Color.FromArgb(230, 124, 20);

        /// <summary>Couleur de la bordure du contour.</summary>
        public Color BorderColor { get; set; } = Color.FromArgb(223, 226, 232);

        /// <summary>Rayon des coins arrondis en pixels.</summary>
        public int Radius
        {
            get => _radius;
            set
            {
                if (_radius == value) return;
                _radius = value;
                ApplyRoundedRegion();
                Invalidate();
            }
        }

        /// <summary>Hauteur du bandeau d'accent ; 0 pour le désactiver.</summary>
        public int AccentStripHeight { get; set; } = 0;

        /// <summary>Initialise le style de peinture personnalisée avec double tampon.</summary>
        public Card()
        {
            this.SetStyle(ControlStyles.AllPaintingInWmPaint |
                          ControlStyles.UserPaint |
                          ControlStyles.OptimizedDoubleBuffer, true);
            this.BackColor = Color.White;
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            ApplyRoundedRegion();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyRoundedRegion();
        }

        /// <summary>Dessine le fond arrondi, le bandeau d'accent et la bordure.</summary>
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = this.ClientRectangle;
            using (GraphicsPath path = RoundedRect(rect, Radius, shrinkForPen: true))
            {
                using (SolidBrush brush = new SolidBrush(this.BackColor))
                    e.Graphics.FillPath(brush, path);

                if (AccentStripHeight > 0)
                {
                    using Region old = e.Graphics.Clip;
                    e.Graphics.SetClip(path, CombineMode.Replace);
                    using (SolidBrush ab = new SolidBrush(AccentColor))
                        e.Graphics.FillRectangle(ab, rect.X, rect.Y, rect.Width, AccentStripHeight);
                    e.Graphics.SetClip(old, CombineMode.Replace);
                }

                using (Pen pen = new Pen(BorderColor, 1))
                    e.Graphics.DrawPath(pen, path);
            }
            base.OnPaint(e);
        }

        private void ApplyRoundedRegion()
        {
            if (!IsHandleCreated || Width <= 0 || Height <= 0 || Radius <= 0)
            {
                Region = null;
                return;
            }

            using GraphicsPath path = RoundedRect(ClientRectangle, Radius, shrinkForPen: false);
            Region old = Region;
            Region = new Region(path);
            old?.Dispose();
        }

        private static GraphicsPath RoundedRect(Rectangle r, int radius, bool shrinkForPen)
        {
            if (shrinkForPen)
            {
                r.Width = Math.Max(r.Width - 1, 1);
                r.Height = Math.Max(r.Height - 1, 1);
            }
            else
            {
                r.Width = Math.Max(r.Width, 1);
                r.Height = Math.Max(r.Height, 1);
            }

            int rad = Math.Max(1, Math.Min(radius, Math.Min(r.Width, r.Height) / 2));
            int d = rad * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
