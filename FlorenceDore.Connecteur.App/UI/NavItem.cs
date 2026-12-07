/*
 * NavItem.cs — Élément de navigation latérale personnalisé.
 *
 * Rôle : afficher un glyphe et un libellé dans la barre latérale avec états actif et survol.
 * Responsabilité : dessiner l'élément avec fond arrondi, typographie adaptée et couleurs thémables.
 * Utilité : navigation entre les sections Import et Historique de l'application.
 * Interactions : consommé par la fenêtre principale ; hérite de Panel WinForms.
 */
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FlorenceDore.Connecteur.App.UI
{
    /// <summary>
    /// Élément de menu latéral affichant un glyphe Segoe MDL2 et un libellé, avec états actif et survol.
    /// </summary>
    public class NavItem : Panel
    {
        /// <summary>Glyphe Segoe MDL2 affiché à gauche.</summary>
        public string Glyph { get; set; }

        /// <summary>Libellé textuel de l'élément de navigation.</summary>
        public string Caption { get; set; }

        /// <summary>Indique si cet élément est l'onglet actuellement sélectionné.</summary>
        public bool Active { get; set; }

        /// <summary>Couleur de fond à l'état actif.</summary>
        public Color BgActive { get; set; } = Color.FromArgb(230, 124, 20);

        /// <summary>Couleur de fond au survol.</summary>
        public Color BgHover { get; set; } = Color.FromArgb(46, 60, 84);

        /// <summary>Couleur du texte et du glyphe à l'état actif.</summary>
        public Color FgActive { get; set; } = Color.White;

        /// <summary>Couleur du texte et du glyphe au survol.</summary>
        public Color FgHover { get; set; } = Color.White;

        /// <summary>Couleur du texte et du glyphe à l'état normal.</summary>
        public Color FgNormal { get; set; } = Color.FromArgb(150, 160, 178);

        private bool _hover;

        /// <summary>
        /// Initialise l'élément de navigation avec glyphe, libellé et état actif initial.
        /// </summary>
        /// <param name="glyph">Caractère glyphe Segoe MDL2.</param>
        /// <param name="caption">Libellé affiché.</param>
        /// <param name="active">Indique si l'élément démarre en état actif.</param>
        public NavItem(string glyph, string caption, bool active)
        {
            this.SetStyle(ControlStyles.AllPaintingInWmPaint |
                          ControlStyles.UserPaint |
                          ControlStyles.OptimizedDoubleBuffer, true);
            Glyph = glyph;
            Caption = caption;
            Active = active;
            this.Cursor = Cursors.Hand;
            this.BackColor = Color.Transparent;
            this.MouseEnter += (s, e) => { if (Enabled) { _hover = true; Invalidate(); } };
            this.MouseLeave += (s, e) => { _hover = false; Invalidate(); };
            this.EnabledChanged += (s, e) => { _hover = false; Invalidate(); };
        }

        /// <summary>Active ou désactive visuellement cet élément de navigation.</summary>
        /// <param name="active">Nouvel état actif.</param>
        public void SetActive(bool active)
        {
            Active = active;
            Invalidate();
        }

        /// <summary>Dessine le fond arrondi, le glyphe et le libellé selon l'état courant.</summary>
        protected override void OnPaint(PaintEventArgs e)
        {
            if (!Enabled)
            {
                e.Graphics.Clear(Parent?.BackColor ?? BackColor);
                return;
            }

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Rectangle r = new Rectangle(2, 2, this.Width - 4, this.Height - 4);

            if (Active || _hover)
            {
                using (GraphicsPath path = Rounded(r, 8))
                using (SolidBrush b = new SolidBrush(Active ? BgActive : BgHover))
                    e.Graphics.FillPath(b, path);
            }

            Color fg = Active ? FgActive : (_hover ? FgHover : FgNormal);

            using (Font gf = new Font("Segoe MDL2 Assets", 12F))
            using (SolidBrush tb = new SolidBrush(fg))
            {
                using StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center };
                Rectangle gr = new Rectangle(r.X + 12, r.Y, 24, r.Height);
                e.Graphics.DrawString(Glyph, gf, tb, gr, sf);
            }

            using (Font f = new Font("Segoe UI", 10F, Active ? FontStyle.Bold : FontStyle.Regular))
            using (SolidBrush tb = new SolidBrush(fg))
            {
                using StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center };
                Rectangle tr = new Rectangle(r.X + 44, r.Y, r.Width - 48, r.Height);
                e.Graphics.DrawString(Caption, f, tb, tr, sf);
            }
        }

        private GraphicsPath Rounded(Rectangle r, int radius)
        {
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
