/*
 * FlatButton.cs — Bouton plat personnalisé à coins arrondis.
 *
 * Rôle : remplacer les boutons WinForms standard par un composant au rendu moderne et thémable.
 * Responsabilité : gérer les états normal, survol et désactivé, avec option de flèche droite.
 * Utilité : actions principales des cartes d'import (« Lancer l'import ») et de l'interface.
 * Interactions : consommé par ImportCardFactory ; utilise UiFonts pour la typographie.
 */
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FlorenceDore.Connecteur.App.UI
{
    /// <summary>
    /// Bouton plat dessiné manuellement avec coins arrondis, survol et flèche optionnelle.
    /// </summary>
    public class FlatButton : Panel
    {
        /// <summary>Couleur de fond à l'état normal.</summary>
        public Color Fill { get; set; } = Color.FromArgb(230, 124, 20);

        /// <summary>Couleur de fond au survol.</summary>
        public Color FillHover { get; set; } = Color.FromArgb(205, 105, 12);

        /// <summary>Couleur de fond à l'état désactivé.</summary>
        public Color FillDisabled { get; set; } = Color.FromArgb(222, 202, 178);

        /// <summary>Couleur du texte et des glyphes.</summary>
        public Color TextColor { get; set; } = Color.White;

        /// <summary>Rayon des coins arrondis en pixels.</summary>
        public int Radius { get; set; } = 8;

        /// <summary>Affiche une flèche Segoe MDL2 à droite du libellé.</summary>
        public bool ArrowRight { get; set; }

        /// <summary>Événement déclenché au clic lorsque le bouton est activé.</summary>
        public event EventHandler Clicked;

        private bool _hover;

        /// <summary>Initialise le bouton avec gestion du survol, du clic et de l'état désactivé.</summary>
        public FlatButton()
        {
            this.SetStyle(ControlStyles.AllPaintingInWmPaint |
                          ControlStyles.UserPaint |
                          ControlStyles.OptimizedDoubleBuffer, true);
            this.Size = new Size(120, 40);
            this.Cursor = Cursors.Hand;
            this.Font = UiFonts.SemiBold(9.5F);
            this.BackColor = Color.Transparent;

            this.MouseEnter += (s, e) => { _hover = true; Invalidate(); };
            this.MouseLeave += (s, e) => { _hover = false; Invalidate(); };
            this.Click += (s, e) => { if (this.Enabled) Clicked?.Invoke(this, EventArgs.Empty); };
            this.EnabledChanged += (s, e) => { this.Cursor = this.Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); };
        }

        /// <summary>Redessine le bouton lorsque le texte change.</summary>
        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Invalidate();
        }

        /// <summary>Dessine le fond arrondi, le libellé centré et la flèche optionnelle.</summary>
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Rectangle r = this.ClientRectangle;
            Color bg = !this.Enabled ? FillDisabled : (_hover ? FillHover : Fill);

            using (GraphicsPath path = Rounded(r, Radius))
            {
                using (SolidBrush b = new SolidBrush(bg))
                    e.Graphics.FillPath(b, path);
            }

            using (SolidBrush tb = new SolidBrush(TextColor))
            {
                if (ArrowRight && this.Enabled)
                {
                    Rectangle textRect = new Rectangle(r.X, r.Y, r.Width - 32, r.Height);
                    using StringFormat sf = new StringFormat
                    {
                        Alignment = StringAlignment.Center,
                        LineAlignment = StringAlignment.Center
                    };
                    e.Graphics.DrawString(this.Text, this.Font, tb, textRect, sf);

                    using (Font gf = new Font("Segoe MDL2 Assets", 9.5F))
                    {
                        using StringFormat sfr = new StringFormat
                        {
                            Alignment = StringAlignment.Center,
                            LineAlignment = StringAlignment.Center
                        };
                        Rectangle ar = new Rectangle(r.Right - 32, r.Y, 24, r.Height);
                        e.Graphics.DrawString("\uE76C", gf, tb, ar, sfr);
                    }
                }
                else
                {
                    using StringFormat sf = new StringFormat
                    {
                        Alignment = StringAlignment.Center,
                        LineAlignment = StringAlignment.Center
                    };
                    e.Graphics.DrawString(this.Text, this.Font, tb, r, sf);
                }
            }
        }

        private GraphicsPath Rounded(Rectangle r, int radius)
        {
            r.Width = Math.Max(r.Width - 1, 1);
            r.Height = Math.Max(r.Height - 1, 1);
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
