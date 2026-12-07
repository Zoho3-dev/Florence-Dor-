/*
 * DateField.cs — Champ date moderne à coins arrondis, avec calendrier déroulant dessiné.
 *
 * Rôle : remplacer le DateTimePicker Windows (rendu daté, non thémable) dans l'interface.
 * Responsabilité : afficher une date (jj/mm/aaaa) et une icône calendrier ; ouvrir au clic un calendrier
 *   mensuel (navigation par flèches ou molette, jour sélectionné, aujourd'hui, lien « Aujourd'hui »).
 * Utilité : période Du / Au de l'export des factures (vue Exports).
 * Interactions : couleurs fournies par MainForm (palette claire ou sombre) ; GraphicsHelper pour les arrondis.
 */
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FlorenceDore.Connecteur.App.UI
{
    /// <summary>Champ date à coins arrondis ; le clic ouvre un calendrier mensuel déroulant.</summary>
    public class DateField : Control
    {
        private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

        public Color FieldBack { get; set; } = Color.White;
        public Color BorderColor { get; set; } = Color.FromArgb(226, 228, 233);
        public Color AccentColor { get; set; } = Color.FromArgb(90, 70, 220);
        public Color AccentSoft { get; set; } = Color.FromArgb(238, 235, 255);
        public Color TextColor { get; set; } = Color.FromArgb(30, 30, 40);
        public Color MutedColor { get; set; } = Color.FromArgb(120, 124, 135);

        private DateTime _value = DateTime.Today;
        private bool _hover;
        private bool _open;
        private ToolStripDropDown _dropDown;
        private DateTime _fermeLe = DateTime.MinValue;

        public DateField()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            Size = new Size(148, 36);
            Cursor = Cursors.Hand;
            TabStop = true;
            Font = new Font("Segoe UI", 9.5F);
            BackColor = Color.Transparent;
        }

        /// <summary>Date affichée (partie date seulement).</summary>
        public DateTime Value
        {
            get => _value;
            set
            {
                DateTime d = value.Date;
                if (d == _value) return;
                _value = d;
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            // Un clic sur le champ alors que le calendrier est ouvert le ferme (AutoClose) : ne pas le rouvrir aussitôt.
            if ((DateTime.Now - _fermeLe).TotalMilliseconds < 250) return;
            if (_open) _dropDown?.Close();
            else OuvrirCalendrier();
        }

        protected override bool IsInputKey(Keys keyData) =>
            keyData == Keys.Up || keyData == Keys.Down || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Up) { Value = Value.AddDays(1); e.Handled = true; }
            else if (e.KeyCode == Keys.Down) { Value = Value.AddDays(-1); e.Handled = true; }
            else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space || e.KeyCode == Keys.F4) { OuvrirCalendrier(); e.Handled = true; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = GraphicsHelper.CreateRoundedPath(r, 7))
            {
                using (SolidBrush b = new SolidBrush(FieldBack)) g.FillPath(b, path);
                bool actif = _open || Focused;
                Color bord = actif ? AccentColor : (_hover ? Color.FromArgb(140, AccentColor) : BorderColor);
                using (Pen p = new Pen(bord, actif ? 1.5f : 1f)) g.DrawPath(p, path);
            }

            Rectangle texte = new Rectangle(12, 0, Width - 44, Height);
            TextRenderer.DrawText(g, Value.ToString("dd/MM/yyyy", Fr), Font, texte, TextColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            using (Font icone = new Font("Segoe MDL2 Assets", 10.5F))
            {
                Rectangle ri = new Rectangle(Width - 34, 0, 24, Height);
                TextRenderer.DrawText(g, "", icone, ri, _open || _hover ? AccentColor : MutedColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }

        private void OuvrirCalendrier()
        {
            if (_open) return;
            var calendrier = new CalendrierPanel(this);
            var hote = new ToolStripControlHost(calendrier)
            {
                AutoSize = false,
                Size = calendrier.Size,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            _dropDown = new ToolStripDropDown
            {
                Padding = Padding.Empty,
                Margin = Padding.Empty,
                AutoClose = true,
                DropShadowEnabled = true,
                BackColor = FieldBack
            };
            _dropDown.Items.Add(hote);
            ToolStripDropDown courant = _dropDown;
            courant.Closed += (_, _) =>
            {
                _open = false;
                _fermeLe = DateTime.Now;
                _dropDown = null;
                Invalidate();
                if (IsHandleCreated) BeginInvoke(new Action(courant.Dispose));
            };
            _open = true;
            Invalidate();
            _dropDown.Show(this, new Point(0, Height + 4));
            CoinsArrondis(_dropDown.Handle);
            calendrier.Focus();
        }

        internal void Choisir(DateTime date)
        {
            Value = date;
            _dropDown?.Close();
            Focus();
        }

        // Coins arrondis du calendrier sous Windows 11 (sans effet sur les versions antérieures).
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribut, ref int valeur, int taille);

        private static void CoinsArrondis(IntPtr handle)
        {
            try
            {
                int arrondi = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(handle, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref arrondi, sizeof(int));
            }
            catch (Exception)
            {
                // dwmapi absent ou attribut non pris en charge : coins carrés
            }
        }

        /// <summary>Calendrier mensuel dessiné (semaine commençant le lundi).</summary>
        private sealed class CalendrierPanel : Control
        {
            private const int Marge = 14;
            private const int Cellule = 34;
            private const int HautEntete = 32;
            private const int HautJours = 24;
            private const int HautPied = 36;

            // Polices partagées par tous les calendriers (statiques, jamais libérées) : le calendrier est redessiné à
            // chaque mouvement de souris.
            private static readonly Font PoliceJour = new Font("Segoe UI", 9F);
            private static readonly Font PoliceTitre = UiFonts.SemiBold(10.5F);
            private static readonly Font PoliceJoursSemaine = new Font("Segoe UI", 8F, FontStyle.Bold);
            private static readonly Font PoliceJourMarque = UiFonts.SemiBold(9F);
            private static readonly Font PoliceLien = new Font("Segoe UI", 9F, FontStyle.Bold);
            private static readonly Font PoliceLienSurvol = new Font("Segoe UI", 9F, FontStyle.Bold | FontStyle.Underline);
            private static readonly Font PoliceFleche = new Font("Segoe MDL2 Assets", 8.5F);

            private readonly DateField _champ;
            private DateTime _mois;
            private Point _souris = new Point(-1, -1);

            public CalendrierPanel(DateField champ)
            {
                _champ = champ;
                _mois = new DateTime(champ.Value.Year, champ.Value.Month, 1);
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
                Size = new Size(Marge * 2 + Cellule * 7, Marge + HautEntete + 8 + HautJours + Cellule * 6 + HautPied);
                BackColor = champ.FieldBack;
                Font = PoliceJour;
                Cursor = Cursors.Hand;
            }

            private Rectangle BoutonPrecedent => new Rectangle(Width - Marge - 60, Marge + 2, 28, 28);
            private Rectangle BoutonSuivant => new Rectangle(Width - Marge - 28, Marge + 2, 28, 28);
            private int HautGrille => Marge + HautEntete + 8 + HautJours;
            private Rectangle LienAujourdhui => new Rectangle(Marge, Height - HautPied + 6, 100, 24);

            /// <summary>Premier jour affiché (lundi de la semaine contenant le 1er du mois).</summary>
            private DateTime PremierJour
            {
                get
                {
                    int decalage = ((int)_mois.DayOfWeek + 6) % 7; // lundi = 0
                    return _mois.AddDays(-decalage);
                }
            }

            private Rectangle Case(int ligne, int colonne) =>
                new Rectangle(Marge + colonne * Cellule, HautGrille + ligne * Cellule, Cellule, Cellule);

            protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); _souris = e.Location; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _souris = new Point(-1, -1); Invalidate(); }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                base.OnMouseWheel(e);
                _mois = _mois.AddMonths(e.Delta > 0 ? -1 : 1);
                Invalidate();
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left) return;
                if (BoutonPrecedent.Contains(e.Location)) { _mois = _mois.AddMonths(-1); Invalidate(); return; }
                if (BoutonSuivant.Contains(e.Location)) { _mois = _mois.AddMonths(1); Invalidate(); return; }
                if (LienAujourdhui.Contains(e.Location)) { _champ.Choisir(DateTime.Today); return; }
                for (int l = 0; l < 6; l++)
                    for (int c = 0; c < 7; c++)
                        if (Case(l, c).Contains(e.Location))
                        {
                            _champ.Choisir(PremierJour.AddDays(l * 7 + c));
                            return;
                        }
            }

            protected override bool IsInputKey(Keys keyData) =>
                keyData == Keys.Left || keyData == Keys.Right || base.IsInputKey(keyData);

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (e.KeyCode == Keys.Left || e.KeyCode == Keys.PageUp) { _mois = _mois.AddMonths(-1); Invalidate(); }
                else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.PageDown) { _mois = _mois.AddMonths(1); Invalidate(); }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                g.Clear(_champ.FieldBack);
                using (Pen cadre = new Pen(_champ.BorderColor)) g.DrawRectangle(cadre, 0, 0, Width - 1, Height - 1);

                // En-tête : mois et année, flèches
                string titre = Fr.DateTimeFormat.GetMonthName(_mois.Month) + " " + _mois.Year;
                titre = char.ToUpper(titre[0], Fr) + titre.Substring(1);
                TextRenderer.DrawText(g, titre, PoliceTitre, new Rectangle(Marge + 4, Marge, 160, HautEntete), _champ.TextColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                DessinerFleche(g, BoutonPrecedent, "");
                DessinerFleche(g, BoutonSuivant, "");

                // Jours de la semaine
                string[] jours = { "L", "M", "M", "J", "V", "S", "D" };
                for (int c = 0; c < 7; c++)
                    TextRenderer.DrawText(g, jours[c], PoliceJoursSemaine,
                        new Rectangle(Marge + c * Cellule, Marge + HautEntete + 8, Cellule, HautJours), _champ.MutedColor,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

                // Grille des jours
                DateTime premier = PremierJour;
                DateTime aujourdhui = DateTime.Today;
                for (int l = 0; l < 6; l++)
                    for (int c = 0; c < 7; c++)
                    {
                        DateTime jour = premier.AddDays(l * 7 + c);
                        Rectangle cell = Case(l, c);
                        Rectangle pastille = new Rectangle(cell.X + 3, cell.Y + 3, cell.Width - 7, cell.Height - 7);
                        bool selection = jour == _champ.Value;
                        bool horsMois = jour.Month != _mois.Month;
                        Color couleur = horsMois ? Color.FromArgb(110, _champ.MutedColor) : _champ.TextColor;

                        if (selection)
                        {
                            using (SolidBrush b = new SolidBrush(_champ.AccentColor)) g.FillEllipse(b, pastille);
                            couleur = Color.White;
                        }
                        else if (cell.Contains(_souris))
                        {
                            using (SolidBrush b = new SolidBrush(_champ.AccentSoft)) g.FillEllipse(b, pastille);
                        }
                        if (jour == aujourdhui && !selection)
                        {
                            using (Pen p = new Pen(_champ.AccentColor, 1.2f)) g.DrawEllipse(p, pastille);
                            couleur = _champ.AccentColor;
                        }

                        TextRenderer.DrawText(g, jour.Day.ToString(Fr), selection || jour == aujourdhui ? PoliceJourMarque : Font, cell,
                            couleur, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    }

                // Pied : séparateur et lien « Aujourd'hui »
                int ySep = Height - HautPied;
                using (Pen sep = new Pen(_champ.BorderColor)) g.DrawLine(sep, Marge, ySep, Width - Marge, ySep);
                bool survolLien = LienAujourdhui.Contains(_souris);
                TextRenderer.DrawText(g, "Aujourd'hui", survolLien ? PoliceLienSurvol : PoliceLien, LienAujourdhui, _champ.AccentColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            private void DessinerFleche(Graphics g, Rectangle r, string glyphe)
            {
                if (r.Contains(_souris))
                    using (GraphicsPath path = GraphicsHelper.CreateRoundedPath(new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), 6))
                    using (SolidBrush b = new SolidBrush(_champ.AccentSoft))
                        g.FillPath(b, path);
                TextRenderer.DrawText(g, glyphe, PoliceFleche, r, _champ.TextColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }
}
