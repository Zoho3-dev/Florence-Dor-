/*
 * ---------------------------------------------------------------------------
 * Fichier : RunDrawer.cs
 * Rôle : Panneau latéral modal affichant le détail ligne à ligne d'un import.
 * Responsabilité : Tableau paginé des résultats, filtres par statut, recherche,
 *   tuiles KPI, export CSV et fond flouté sur la fenêtre parente.
 * Utilité : Permet à l'utilisateur d'analyser chaque exécution après import ou depuis l'historique.
 * Interactions : ImportRecord, ImportRowResult, ImportRowColumns, ImportHistoryStore
 *   (données passées par MainForm.Dashboard), MainForm comme propriétaire modal.
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using FlorenceDore.Connecteur.App.Services;
using FlorenceDore.Connecteur.App.Models;

namespace FlorenceDore.Connecteur.App.UI
{
    /// <summary>
    /// Fenêtre modale plein écran simulant un tiroir latéral pour le détail d'une exécution d'import.
    /// Affiche les lignes traitées avec pagination (15 lignes par page).
    /// </summary>
    public class RunDrawer : Form
    {
        private readonly ImportKind _kind;
        private readonly ImportRecord _record;
        private readonly List<ImportRowResult> _rows;
        private readonly List<ImportError> _errors;
        private readonly ColumnValidationResult _columnValidation;
        private readonly string _fileName;
        private readonly string _fichierGcmSage;
        private readonly bool _dark;
        private StatFilter _filter;
        private string _searchQuery = "";

        private Panel _drawer;
        private Panel _tableHeader;
        private Panel _tableBody;
        private TextBox _searchBox;
        private Label _countLabel;
        private readonly List<ImportRowColumns.ColumnDef> _displayColumns = new();
        private readonly List<ImportRowColumns.ColumnDef> _availableColumns = new();
        private HashSet<string> _selectedColumnKeys;
        private readonly Dictionary<StatFilter, Panel> _metricTiles = new();
        private readonly List<ImportRowResult> _visibleRows = new();
        private int _hoverRowIndex = -1;
        private int _currentPage;
        private Panel _pagerBar;
        private Label _pageLabel;
        private Label _pageTotalLabel;
        private ComboBox _pagePicker;
        private bool _syncingPagePicker;
        private Panel _prevPageBtn;
        private Panel _nextPageBtn;
        /// <summary>Infobulles des boutons de pagination (une seule instance, libérée à la fermeture).</summary>
        private readonly ToolTip _infoBulles = new ToolTip();
        /// <summary>Menu « Colonnes » ouvert, libéré à la fermeture du détail s'il est encore affiché.</summary>
        private ContextMenuStrip _menuColonnes;

        /// <summary>
        /// Lignes par page : autant que la hauteur visible du tableau en affiche (il n'a pas de défilement).
        /// Recalculé à chaque redimensionnement, voir <see cref="AjusterPagination"/>.
        /// </summary>
        private int _pageSize = 15;

        private readonly Color _bg;
        private readonly Color _bgCard;
        private readonly Color _bgMuted;
        private readonly Color _bgMuted60;
        private readonly Color _border;
        private readonly Color _text;
        private readonly Color _textMuted;
        private readonly Color _primary;
        private readonly Color _green;
        private readonly Color _red;
        private readonly Color _hoverRow;
        private readonly Color _errorRowBg;
        private readonly Color _errorRowHover;
        private readonly Color _rowDivider;
        private readonly Color _headerBg;
        private readonly Color _searchBg;
        private readonly Color _borderActive;
        private Bitmap _backdropSnapshot;

        private const int RowHeight = 36;
        private const int HeaderHeight = 36;
        private const int PadX = 24;
        private const int PadCol = 12;
        private const int IndexColMinWidth = 56;
        private const int IndexColPad = 8;

        private static readonly Font KickerFont = new("Segoe UI", 8.25F, FontStyle.Bold);
        private static readonly Font TitleFont = new("Segoe UI", 12.75F, FontStyle.Bold);
        private static readonly Font SubFont = new("Consolas", 8.25F);
        private static readonly Font ThFont = new("Segoe UI", 8.25F, FontStyle.Bold);
        private static readonly Font CellFont = new("Segoe UI", 9F);
        private static readonly Font MonoFont = new("Consolas", 8.25F);
        private static readonly Font BadgeFont = new("Segoe UI", 8.25F, FontStyle.Bold);
        private static readonly Font MetricLabelFont = new("Segoe UI", 8.25F, FontStyle.Bold);
        private static readonly Font MetricValueFont = new("Segoe UI", 15F, FontStyle.Bold);

        /// <summary>
        /// Initialise le drawer avec les données d'exécution et la palette de couleurs du thème actif.
        /// </summary>
        /// <param name="owner">Fenêtre parente (MainForm) pour le positionnement et le flou d'arrière-plan.</param>
        /// <param name="record">Métadonnées de l'exécution (fichier, date, compteurs).</param>
        /// <param name="kind">Type d'import pour adapter les colonnes affichées.</param>
        /// <param name="rows">Résultats ligne à ligne ; peut être vide si chargé depuis l'historique.</param>
        /// <param name="errors">Erreurs globales éventuelles de l'import.</param>
        /// <param name="initialFilter">Filtre de statut initial (Tous, Créé, Mis à jour, Erreur).</param>
        /// <param name="dark">Indique si le thème sombre est actif.</param>
        /// <param name="fichierGcmSage">Base Sage (.gcm) : double-clic sur un document pour l'ouvrir dans Sage.</param>
        public RunDrawer(
            Form owner,
            ImportRecord record,
            ImportKind kind,
            List<ImportRowResult> rows,
            List<ImportError> errors,
            StatFilter initialFilter,
            bool dark,
            Color primary,
            Color textDark,
            Color textMuted,
            Color border,
            Color bg,
            Color bgCard,
            Color bgMuted,
            Color green,
            Color red,
            ColumnValidationResult columnValidation = null,
            string fichierGcmSage = null)
        {
            _record = record;
            _fichierGcmSage = fichierGcmSage;
            _kind = kind;
            _rows = rows ?? new List<ImportRowResult>();
            _errors = errors ?? new List<ImportError>();
            _columnValidation = columnValidation;
            _fileName = record?.Fichier ?? "";
            ImportErrorFormatter.EnrichRows(_rows, _errors);
            _filter = initialFilter;
            _dark = dark;
            _primary = primary;
            _text = textDark;
            _textMuted = textMuted;
            _border = border;
            _bg = bg;
            _bgCard = bgCard;
            _bgMuted = bgMuted;
            _green = green;
            _red = red;
            _bgMuted60 = Blend(bg, bgMuted, 0.6f);
            _hoverRow = Blend(bg, bgMuted, 0.5f);
            _errorRowBg = dark ? Color.FromArgb(52, 34, 38) : Color.FromArgb(255, 245, 245);
            _errorRowHover = dark ? Color.FromArgb(62, 42, 46) : Color.FromArgb(252, 232, 232);
            _rowDivider = Color.FromArgb(178, border);
            _headerBg = Blend(bg, bgMuted, 0.7f);
            _searchBg = bgCard;
            _borderActive = Color.FromArgb(51, textDark.R, textDark.G, textDark.B);

            Owner = owner;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Rectangle ownerRect = owner.RectangleToScreen(owner.ClientRectangle);
            Bounds = ownerRect;
            BackColor = _bg;
            Opacity = 1;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };

            SuspendLayout();

            _backdropSnapshot = SafeExecution.Ignore(() =>
            {
                owner.Update();
                using Bitmap raw = BitmapBlur.Capture(owner);
                return BitmapBlur.BlurLight(raw);
            }, fallback: null, context: "RunDrawer.BackdropCapture");

            Panel backdrop = new Panel { Dock = DockStyle.Fill, BackColor = Color.Black };
            EnableDoubleBuffer(backdrop);
            backdrop.Paint += PaintBackdrop;
            backdrop.Click += (s, e) => Close();
            Controls.Add(backdrop);

            int drawerW = Math.Min(900, Math.Max((int)(ownerRect.Width * 0.62), 520));
            _drawer = new Panel
            {
                Width = drawerW,
                Dock = DockStyle.Right,
                BackColor = _bg
            };
            _drawer.Paint += PaintDrawerShadow;
            backdrop.Controls.Add(_drawer);

            TableLayoutPanel layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                BackColor = _bg
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 80F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 106F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            _drawer.Controls.Add(layout);

            layout.Controls.Add(BuildHeader(), 0, 0);
            layout.Controls.Add(BuildMetrics(), 0, 1);
            layout.Controls.Add(BuildSearchBar(), 0, 2);
            layout.Controls.Add(BuildTableHost(), 0, 3);

            FormClosed += (s, e) =>
            {
                _backdropSnapshot?.Dispose();
                _backdropSnapshot = null;
                if (_menuColonnes != null && !_menuColonnes.IsDisposed)
                    _menuColonnes.Dispose();
                _infoBulles.Dispose();
            };

            ResumeLayout(false);
            PerformLayout();
            RefreshTable();
            UpdateMetricTiles();
        }

        private static Color Blend(Color baseColor, Color overlay, float amount)
        {
            amount = Math.Clamp(amount, 0f, 1f);
            int r = (int)(baseColor.R + (overlay.R - baseColor.R) * amount);
            int g = (int)(baseColor.G + (overlay.G - baseColor.G) * amount);
            int b = (int)(baseColor.B + (overlay.B - baseColor.B) * amount);
            return Color.FromArgb(r, g, b);
        }

        private void PaintBackdrop(object sender, PaintEventArgs e)
        {
            Rectangle r = ((Control)sender).ClientRectangle;
            Graphics g = e.Graphics;
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;

            if (_backdropSnapshot != null)
                g.DrawImage(_backdropSnapshot, r);
            else
                g.Clear(_bg);

            // bg-foreground/20 — assombrissement léger comme effortless-work
            Color dim = _dark ? Color.FromArgb(51, 0, 0, 0) : Color.FromArgb(51, 56, 66, 86);
            using SolidBrush brush = new SolidBrush(dim);
            g.FillRectangle(brush, r);
        }

        private void PaintDrawerShadow(object sender, PaintEventArgs e)
        {
            using Pen pen = new Pen(_border);
            e.Graphics.DrawLine(pen, 0, 0, 0, _drawer.Height);
            for (int i = 1; i <= 8; i++)
            {
                int alpha = Math.Max(0, 18 - i * 2);
                using Pen shadow = new Pen(Color.FromArgb(alpha, 0, 0, 0));
                e.Graphics.DrawLine(shadow, -i, 0, -i, _drawer.Height);
            }
        }

        private Panel BuildHeader()
        {
            Panel header = new Panel { Dock = DockStyle.Fill, BackColor = _bg, Padding = new Padding(PadX, 16, 16, 12) };
            header.Paint += (s, e) =>
            {
                using Pen pen = new Pen(_border);
                e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            };

            Label kicker = new Label
            {
                Text = "EXÉCUTION",
                Font = KickerFont,
                ForeColor = _textMuted,
                AutoSize = true,
                Location = new Point(PadX, 16),
                BackColor = _bg
            };
            header.Controls.Add(kicker);

            Label title = new Label
            {
                Text = _record.Import,
                Font = TitleFont,
                ForeColor = _text,
                AutoSize = false,
                Location = new Point(PadX, 32),
                Size = new Size(600, 22),
                BackColor = _bg
            };
            header.Controls.Add(title);

            Label sub = new Label
            {
                Text = $"{_record.Fichier} · {_record.Date.ToLocalTime():dd/MM/yyyy HH:mm}",
                Font = SubFont,
                ForeColor = _textMuted,
                AutoSize = false,
                Location = new Point(PadX, 54),
                Size = new Size(600, 16),
                BackColor = _bg
            };
            header.Controls.Add(sub);

            Panel close = new Panel { Size = new Size(28, 28), Cursor = Cursors.Hand, BackColor = _bg };
            close.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = close.ClientRectangle;
                bool hover = r.Contains(close.PointToClient(Cursor.Position));
                if (hover)
                {
                    using GraphicsPath p = GraphicsHelper.CreateRoundedPath(r, 6);
                    using SolidBrush b = new SolidBrush(_bgMuted);
                    e.Graphics.FillPath(b, p);
                }
                using Font gf = new Font("Segoe MDL2 Assets", 9F);
                using SolidBrush tb = new SolidBrush(hover ? _text : _textMuted);
                using StringFormat sf = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                e.Graphics.DrawString("\uE711", gf, tb, r, sf);
            };
            close.Click += (s, e) => Close();
            close.MouseEnter += (s, e) => close.Invalidate();
            close.MouseLeave += (s, e) => close.Invalidate();
            header.Controls.Add(close);
            header.Resize += (s, e) =>
            {
                close.Location = new Point(header.Width - 44, 18);
                title.Width = header.Width - 80;
                sub.Width = header.Width - 80;
            };

            return header;
        }

        private Panel BuildMetrics()
        {
            Panel bar = new Panel { Dock = DockStyle.Fill, BackColor = _bg, Padding = new Padding(PadX, 12, PadX, 12) };
            bar.Paint += (s, e) =>
            {
                using Pen pen = new Pen(_border);
                e.Graphics.DrawLine(pen, 0, bar.Height - 1, bar.Width, bar.Height - 1);
            };

            TableLayoutPanel grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = _bg,
                Margin = Padding.Empty
            };
            for (int i = 0; i < 4; i++)
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            grid.Controls.Add(CreateMetricTile(StatFilter.All, "\uE8A5", "Lignes", CountFor(StatFilter.All), _text), 0, 0);
            grid.Controls.Add(CreateMetricTile(StatFilter.Created, "\uE710", "Créées", CountFor(StatFilter.Created), _green), 1, 0);
            grid.Controls.Add(CreateMetricTile(StatFilter.Updated, "\uE895", "Mises à jour", CountFor(StatFilter.Updated), _primary), 2, 0);
            grid.Controls.Add(CreateMetricTile(StatFilter.Error, "\uE7BA", "Erreurs", CountFor(StatFilter.Error), _red), 3, 0);
            bar.Controls.Add(grid);
            return bar;
        }

        private Panel CreateMetricTile(StatFilter filter, string glyph, string label, int value, Color valueColor)
        {
            Panel tile = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(4, 2, 4, 2),
                Cursor = Cursors.Hand,
                BackColor = _bg,
                MinimumSize = new Size(0, 72)
            };
            tile.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                Rectangle r = tile.ClientRectangle;
                r.Inflate(-1, -1);
                bool active = _filter == filter;
                bool hover = r.Contains(tile.PointToClient(Cursor.Position));
                Color fill = active ? _bgCard : (hover ? _bgMuted : _bgMuted60);
                using GraphicsPath path = GraphicsHelper.CreateRoundedPath(r, 8);
                using SolidBrush b = new SolidBrush(fill);
                e.Graphics.FillPath(b, path);
                using Pen pen = new Pen(active ? _borderActive : Color.Transparent);
                e.Graphics.DrawPath(pen, path);

                using Font gf = new Font("Segoe MDL2 Assets", 8.5F);
                using SolidBrush muted = new SolidBrush(_textMuted);
                using SolidBrush val = new SolidBrush(valueColor);
                e.Graphics.DrawString(glyph, gf, muted, r.X + 12, r.Y + 8);

                Rectangle labelRect = new Rectangle(r.X + 28, r.Y + 8, Math.Max(r.Width - 36, 20), 18);
                TextRenderer.DrawText(e.Graphics, label, MetricLabelFont, labelRect, _textMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                e.Graphics.DrawString(value.ToString(), MetricValueFont, val, r.X + 12, r.Y + 30);
            };
            tile.Click += (s, e) =>
            {
                _filter = filter;
                UpdateMetricTiles();
                RefreshTable();
            };
            tile.MouseEnter += (s, e) => tile.Invalidate();
            tile.MouseLeave += (s, e) => tile.Invalidate();
            _metricTiles[filter] = tile;
            return tile;
        }

        private void UpdateMetricTiles()
        {
            foreach (var kv in _metricTiles)
                kv.Value.Invalidate();
        }

        private Panel BuildSearchBar()
        {
            const int gap = 8;
            const int btnH = 32;
            const int searchH = 34;

            Panel bar = new Panel { Dock = DockStyle.Fill, BackColor = _bg, Padding = new Padding(PadX, 10, PadX, 10) };
            bar.Paint += (s, e) =>
            {
                using Pen pen = new Pen(_border);
                e.Graphics.DrawLine(pen, 0, bar.Height - 1, bar.Width, bar.Height - 1);
            };

            Panel searchWrap = new Panel { Height = searchH, BackColor = Color.Transparent };
            searchWrap.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = searchWrap.ClientRectangle;
                r.Width = Math.Max(r.Width - 1, 1);
                r.Height = Math.Max(r.Height - 1, 1);
                using GraphicsPath path = GraphicsHelper.CreateRoundedPath(r, 6);
                using SolidBrush fill = new SolidBrush(_searchBg);
                e.Graphics.FillPath(fill, path);
                using Pen pen = new Pen(_border);
                e.Graphics.DrawPath(pen, path);
                using Font gf = new Font("Segoe MDL2 Assets", 8.5F);
                using SolidBrush tb = new SolidBrush(_textMuted);
                e.Graphics.DrawString("\uE721", gf, tb, 10, 7);
            };

            _searchBox = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = _searchBg,
                ForeColor = _text,
                Font = CellFont,
                Location = new Point(32, 8),
                Height = 20,
                PlaceholderText = "Rechercher…"
            };
            _searchBox.TextChanged += (s, e) =>
            {
                _searchQuery = _searchBox.Text ?? "";
                RefreshTable();
            };
            searchWrap.Controls.Add(_searchBox);

            _countLabel = new Label
            {
                Text = "0 lignes",
                Font = new Font("Segoe UI", 8.25F),
                ForeColor = _textMuted,
                AutoSize = true,
                BackColor = _bg
            };

            Panel exportBtn = CreateToolbarButton(96, btnH, "\uE896", "Exporter", _text, _border, () => ExportCsv());
            Panel columnsBtn = null;
            columnsBtn = CreateToolbarButton(118, btnH, "\uE762", "Colonnes", _text, _border, () => ShowColumnPicker(columnsBtn));

            bool hasErrors = CountFor(StatFilter.Error) > 0 || _errors.Count > 0;
            Panel errorsBtn = CreateToolbarButton(
                108, btnH, "\uE7BA", "Erreurs", _red, _red, ShowAllErrorsPopup, accentFill: true);
            errorsBtn.Visible = hasErrors;

            // Ordre Z : recherche derrière, boutons au-dessus pour rester cliquables.
            bar.Controls.Add(searchWrap);
            bar.Controls.Add(_countLabel);
            bar.Controls.Add(errorsBtn);
            bar.Controls.Add(columnsBtn);
            bar.Controls.Add(exportBtn);

            void LayoutBar()
            {
                int yBtn = Math.Max((bar.Height - btnH) / 2, 8);
                int ySearch = Math.Max((bar.Height - searchH) / 2, 8);
                int right = bar.Width - PadX;

                // Droite → gauche : Exporter | Colonnes | Erreurs (si besoin) | compteur
                exportBtn.Location = new Point(right - exportBtn.Width, yBtn);
                int cursor = exportBtn.Left - gap;

                columnsBtn.Location = new Point(cursor - columnsBtn.Width, yBtn);
                cursor = columnsBtn.Left - gap;

                if (errorsBtn.Visible)
                {
                    errorsBtn.Location = new Point(cursor - errorsBtn.Width, yBtn);
                    cursor = errorsBtn.Left - gap;
                }

                int countW = _countLabel.PreferredWidth;
                _countLabel.Location = new Point(cursor - countW, yBtn + 6);
                cursor = _countLabel.Left - gap;

                // La recherche occupe tout l'espace restant à gauche.
                int searchW = Math.Max(cursor - PadX, 100);
                searchWrap.SetBounds(PadX, ySearch, searchW, searchH);
                _searchBox.Width = Math.Max(searchWrap.Width - 40, 40);
            }

            bar.Resize += (s, e) => LayoutBar();
            bar.HandleCreated += (s, e) => LayoutBar();
            LayoutBar();

            return bar;
        }

        private Panel CreateToolbarButton(
            int width,
            int height,
            string glyph,
            string label,
            Color textColor,
            Color borderColor,
            Action onClick,
            bool accentFill = false)
        {
            Panel btn = new Panel
            {
                Size = new Size(width, height),
                Cursor = Cursors.Hand,
                BackColor = _bg
            };
            btn.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = btn.ClientRectangle;
                r.Width = Math.Max(r.Width - 1, 1);
                r.Height = Math.Max(r.Height - 1, 1);
                bool hover = r.Contains(btn.PointToClient(Cursor.Position));
                Color fillColor = accentFill
                    ? (hover ? Color.FromArgb(36, textColor) : _searchBg)
                    : (hover ? _bgMuted : _searchBg);
                using GraphicsPath path = GraphicsHelper.CreateRoundedPath(r, 6);
                using SolidBrush fill = new SolidBrush(fillColor);
                e.Graphics.FillPath(fill, path);
                using Pen pen = new Pen(borderColor);
                e.Graphics.DrawPath(pen, path);
                using Font gf = new Font("Segoe MDL2 Assets", 8.5F);
                using Font tf = new Font("Segoe UI", 8.25F, FontStyle.Bold);
                using SolidBrush tb = new SolidBrush(textColor);
                e.Graphics.DrawString(glyph, gf, tb, 10, 7);
                e.Graphics.DrawString(label, tf, tb, 30, 7);
            };
            btn.MouseEnter += (s, e) => btn.Invalidate();
            btn.MouseLeave += (s, e) => btn.Invalidate();
            btn.Click += (s, e) => onClick();
            return btn;
        }

        private Panel BuildTableHost()
        {
            Panel host = new Panel { Dock = DockStyle.Fill, BackColor = _bg };

            if (_rows.Count == 0)
            {
                if (_columnValidation != null && !_columnValidation.IsValid)
                {
                    host.Controls.Add(BuildColumnValidationPanel());
                    return host;
                }

                var fatal = FatalErrorMessages().ToList();
                if (fatal.Count > 0)
                {
                    Panel wrap = new Panel
                    {
                        Dock = DockStyle.Fill,
                        BackColor = _bg,
                        AutoScroll = true,
                        Padding = new Padding(PadX)
                    };
                    Label title = new Label
                    {
                        Text = "Erreur(s) détectée(s)",
                        Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                        ForeColor = _red,
                        AutoSize = true,
                        Location = new Point(PadX, 24),
                        BackColor = _bg
                    };
                    wrap.Controls.Add(title);
                    int y = 52;
                    // Largeur du panneau (host n'est pas encore placé : sa largeur vaut encore 200 px).
                    int largeurTexte = Math.Max(280, _drawer.Width - PadX * 2 - SystemInformation.VerticalScrollBarWidth);
                    foreach (string msg in fatal)
                    {
                        Label line = new Label
                        {
                            Text = "• " + msg,
                            Font = CellFont,
                            ForeColor = _text,
                            AutoSize = true,
                            Location = new Point(PadX, y),
                            MaximumSize = new Size(largeurTexte, 0),
                            BackColor = _bg
                        };
                        wrap.Controls.Add(line);
                        y += line.PreferredHeight + 8;
                    }
                    host.Controls.Add(wrap);
                    return host;
                }

                Label empty = new Label
                {
                    Text = "Aucune ligne pour ce filtre.",
                    Font = CellFont,
                    ForeColor = _textMuted,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Dock = DockStyle.Fill,
                    BackColor = _bg
                };
                host.Controls.Add(empty);
                return host;
            }

            _tableHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = HeaderHeight,
                BackColor = _headerBg
            };
            _tableHeader.Paint += PaintTableHeader;

            _pagerBar = BuildPagerBar();

            _tableBody = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = false,
                BackColor = _bg
            };
            EnableDoubleBuffer(_tableBody);
            _tableBody.Paint += PaintTableBody;
            _tableBody.MouseMove += TableBody_MouseMove;
            _tableBody.MouseClick += TableBody_MouseClick;
            _tableBody.MouseDoubleClick += TableBody_MouseDoubleClick;
            _tableBody.MouseLeave += (s, e) =>
            {
                if (_hoverRowIndex >= 0)
                {
                    _hoverRowIndex = -1;
                    _tableBody.Invalidate();
                }
            };
            _tableBody.Resize += (s, e) => AjusterPagination();

            host.Controls.Add(_tableBody);
            host.Controls.Add(_pagerBar);
            host.Controls.Add(_tableHeader);
            return host;
        }

        private Panel BuildPagerBar()
        {
            Panel bar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 48,
                BackColor = _bg,
                Padding = new Padding(PadX, 8, PadX, 8)
            };
            bar.Paint += (s, e) =>
            {
                using Pen pen = new Pen(_border);
                e.Graphics.DrawLine(pen, 0, 0, bar.Width, 0);
            };

            _prevPageBtn = CreatePagerButton("\uE72B", "Précédent", () => GoToPage(_currentPage - 1));
            _nextPageBtn = CreatePagerButton("\uE72A", "Suivant", () => GoToPage(_currentPage + 1));
            _pageLabel = new Label
            {
                Text = "",
                Font = new Font("Segoe UI", 8.25F),
                ForeColor = _textMuted,
                AutoSize = true,
                BackColor = _bg,
                TextAlign = ContentAlignment.MiddleLeft
            };

            Label pageCaption = new Label
            {
                Text = "Page",
                Font = new Font("Segoe UI", 8.25F),
                ForeColor = _textMuted,
                AutoSize = true,
                BackColor = _bg
            };

            _pagePicker = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5F),
                Size = new Size(58, 26),
                BackColor = _searchBg,
                ForeColor = _text,
                IntegralHeight = false,
                MaxDropDownItems = 12
            };
            _pagePicker.SelectedIndexChanged += (_, _) =>
            {
                if (_syncingPagePicker || _pagePicker.SelectedIndex < 0)
                    return;
                GoToPage(_pagePicker.SelectedIndex);
            };

            _pageTotalLabel = new Label
            {
                Text = "/ 1",
                Font = new Font("Segoe UI", 8.25F),
                ForeColor = _textMuted,
                AutoSize = true,
                BackColor = _bg
            };

            bar.Controls.Add(_prevPageBtn);
            bar.Controls.Add(_pageLabel);
            bar.Controls.Add(pageCaption);
            bar.Controls.Add(_pagePicker);
            bar.Controls.Add(_pageTotalLabel);
            bar.Controls.Add(_nextPageBtn);
            bar.Resize += (s, e) =>
            {
                int centerY = (bar.Height - _prevPageBtn.Height) / 2;
                _prevPageBtn.Location = new Point(PadX, centerY);
                _nextPageBtn.Location = new Point(bar.Width - PadX - _nextPageBtn.Width, centerY);

                // Bloc central : libellé lignes + « Page » + picker + « / N »
                int clusterW = _pageLabel.PreferredWidth + 16
                  + pageCaption.PreferredWidth + 6
                  + _pagePicker.Width + 6
                  + _pageTotalLabel.PreferredWidth;
                int clusterX = Math.Max(_prevPageBtn.Right + 12, (bar.Width - clusterW) / 2);
                int labelY = centerY + 4;

                _pageLabel.Location = new Point(clusterX, labelY);
                int x = _pageLabel.Right + 16;
                pageCaption.Location = new Point(x, labelY);
                x = pageCaption.Right + 6;
                _pagePicker.Location = new Point(x, centerY - 1);
                x = _pagePicker.Right + 6;
                _pageTotalLabel.Location = new Point(x, labelY);
            };

            return bar;
        }

        private Panel CreatePagerButton(string glyph, string tooltip, Action onClick)
        {
            Panel btn = new Panel { Size = new Size(32, 28), Cursor = Cursors.Hand, BackColor = _bg };
            _infoBulles.SetToolTip(btn, tooltip);
            btn.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = btn.ClientRectangle;
                r.Width = Math.Max(r.Width - 1, 1);
                r.Height = Math.Max(r.Height - 1, 1);
                bool hover = r.Contains(btn.PointToClient(Cursor.Position));
                bool enabled = btn.Enabled;
                using GraphicsPath path = GraphicsHelper.CreateRoundedPath(r, 6);
                using SolidBrush fill = new SolidBrush(enabled ? (hover ? _bgMuted : _searchBg) : _bg);
                e.Graphics.FillPath(fill, path);
                using Pen pen = new Pen(_border);
                e.Graphics.DrawPath(pen, path);
                using Font gf = new Font("Segoe MDL2 Assets", 9F);
                using SolidBrush tb = new SolidBrush(enabled ? _text : _textMuted);
                using StringFormat sf = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                e.Graphics.DrawString(glyph, gf, tb, r, sf);
            };
            btn.MouseEnter += (s, e) => btn.Invalidate();
            btn.MouseLeave += (s, e) => btn.Invalidate();
            btn.Click += (s, e) => { if (btn.Enabled) onClick(); };
            return btn;
        }

        private int TotalPages => _visibleRows.Count == 0 ? 1 : (int)Math.Ceiling(_visibleRows.Count / (double)_pageSize);

        private int PageRowCount
        {
            get
            {
                if (_visibleRows.Count == 0) return 0;
                int start = _currentPage * _pageSize;
                return Math.Min(_pageSize, _visibleRows.Count - start);
            }
        }

        /// <summary>
        /// Adapte la taille de page à la hauteur visible du tableau, en gardant à l'écran la première ligne affichée.
        /// </summary>
        private void AjusterPagination()
        {
            int hauteur = _tableBody.ClientSize.Height;
            int taille = hauteur / RowHeight;
            if (hauteur >= RowHeight && taille != _pageSize)   // hauteur nulle : fenêtre réduite, rien à recalculer
            {
                int premiere = _currentPage * _pageSize;
                _pageSize = taille;
                _currentPage = premiere / taille;
                _hoverRowIndex = -1;
                UpdatePager();
            }
            _tableBody.Invalidate();
        }

        private void GoToPage(int page)
        {
            int total = TotalPages;
            if (page < 0 || page >= total) return;
            _currentPage = page;
            _hoverRowIndex = -1;
            UpdatePager();
            _tableBody?.Invalidate();
        }

        private void UpdatePager()
        {
            if (_pagerBar == null) return;

            int total = TotalPages;
            bool hasRows = _visibleRows.Count > 0;
            _pagerBar.Visible = hasRows && total > 1;

            if (!hasRows)
            {
                if (_pageLabel != null) _pageLabel.Text = "";
                SyncPagePicker(0);
                return;
            }

            int start = _currentPage * _pageSize + 1;
            int end = Math.Min(start + _pageSize - 1, _visibleRows.Count);

            if (_pageLabel != null)
                _pageLabel.Text = $"Lignes {start}–{end} sur {_visibleRows.Count}";

            if (_pageTotalLabel != null)
                _pageTotalLabel.Text = $"/ {total}";

            SyncPagePicker(total);

            if (_prevPageBtn != null)
            {
                _prevPageBtn.Enabled = _currentPage > 0;
                _prevPageBtn.Invalidate();
            }
            if (_nextPageBtn != null)
            {
                _nextPageBtn.Enabled = _currentPage < total - 1;
                _nextPageBtn.Invalidate();
            }
            _pagerBar.PerformLayout();
        }

        private void SyncPagePicker(int totalPages)
        {
            if (_pagePicker == null) return;

            _syncingPagePicker = true;
            try
            {
                int total = Math.Max(totalPages, 1);
                if (_pagePicker.Items.Count != total)
                {
                    _pagePicker.Items.Clear();
                    for (int i = 1; i <= total; i++)
                        _pagePicker.Items.Add(i.ToString());
                }

                int idx = Math.Clamp(_currentPage, 0, total - 1);
                if (_pagePicker.SelectedIndex != idx)
                    _pagePicker.SelectedIndex = idx;

                _pagePicker.Enabled = total > 1;
            }
            finally
            {
                _syncingPagePicker = false;
            }
        }

        private void TableBody_MouseMove(object sender, MouseEventArgs e)
        {
            int idx = e.Y / RowHeight;
            int pageRows = PageRowCount;
            if (idx != _hoverRowIndex && idx >= 0 && idx < pageRows)
            {
                _hoverRowIndex = idx;
                _tableBody.Invalidate();
            }
            else if (idx < 0 || idx >= pageRows)
            {
                if (_hoverRowIndex >= 0)
                {
                    _hoverRowIndex = -1;
                    _tableBody.Invalidate();
                }
            }

            ImportRowResult survolee = RowAt(e.Y);
            bool cliquable = survolee != null
                && (survolee.Status == ImportRowStatus.Error
                    || survolee.Status == ImportRowStatus.AlreadyImported
                    || PeutOuvrirDansSage(survolee));
            _tableBody.Cursor = cliquable ? Cursors.Hand : Cursors.Default;
        }

        /// <summary>
        /// Ligne de la page affichée sous l'ordonnée <paramref name="y"/> du tableau, ou null dans la zone vide
        /// sous la dernière ligne (sinon un clic à cet endroit viserait une ligne de la page suivante).
        /// </summary>
        private ImportRowResult RowAt(int y)
        {
            int index = y / RowHeight;
            return y >= 0 && index < PageRowCount ? _visibleRows[_currentPage * _pageSize + index] : null;
        }

        private void TableBody_MouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
                return;

            ImportRowResult row = RowAt(e.Y);
            if (row == null)
                return;

            if (row.Status == ImportRowStatus.AlreadyImported)
            {
                using var info = new ErrorDetailForm($"Déjà importé — ligne {row.LineNumber}",
                    new[] { row.Error ?? "", "Ce document existe déjà dans Sage : il n'a été ni créé ni modifié. Ce n'est pas une erreur." },
                    _bg, _bgCard, _text, _primary);
                info.ShowDialog(this);
                return;
            }
            if (row.Status != ImportRowStatus.Error)
                return;

            ShowRowErrorPopup(row);
        }

        /// <summary>Double-clic sur un document créé ou mis à jour : l'ouvre dans Sage Gestion commerciale.</summary>
        private void TableBody_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
                return;

            ImportRowResult row = RowAt(e.Y);
            if (row == null || !PeutOuvrirDansSage(row))
                return;

            string erreur = OuvertureSage.OuvrirDocument(_fichierGcmSage, row);
            if (erreur != null)
                MessageBox.Show(this, erreur, "Ouvrir dans Sage", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        /// <summary>Base Sage connue (pas une simulation) et ligne correspondant à un document présent dans Sage.</summary>
        private bool PeutOuvrirDansSage(ImportRowResult row) =>
            _fichierGcmSage != null && OuvertureSage.PeutOuvrir(row);

        private void ShowRowErrorPopup(ImportRowResult row)
        {
            using var dlg = new ErrorDetailForm(
                $"Erreur — ligne {row.LineNumber}",
                ImportErrorFormatter.FormatRowDetails(row, _errors),
                _bg, _bgCard, _text, _primary);
            dlg.ShowDialog(this);
        }

        private void ShowAllErrorsPopup()
        {
            var messages = ImportErrorFormatter.FormatAllDetails(_rows, _errors).ToList();
            if (messages.Count == 0)
            {
                MessageBox.Show(this, "Aucune erreur à afficher.", "Détail des erreurs",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var dlg = new ErrorDetailForm(
                $"Détail des erreurs ({messages.Count})",
                messages,
                _bg, _bgCard, _text, _primary);
            dlg.ShowDialog(this);
        }

        private void ShowColumnPicker(Control anchor)
        {
            // Un seul menu à la fois : il reste ouvert jusqu'à « Fermer » (AutoClose = false).
            if (_availableColumns.Count == 0 || (_menuColonnes != null && !_menuColonnes.IsDisposed))
                return;

            ContextMenuStrip menu = new ContextMenuStrip
            {
                ShowCheckMargin = true,
                ShowImageMargin = false,
                AutoClose = false,
                Font = new Font("Segoe UI", 9F)
            };

            ToolStripLabel title = new ToolStripLabel("Choisir les colonnes")
            {
                Font = new Font("Segoe UI", 8.25F, FontStyle.Bold),
                ForeColor = _textMuted
            };
            menu.Items.Add(title);
            menu.Items.Add(new ToolStripSeparator());

            foreach (ImportRowColumns.ColumnDef col in _availableColumns)
            {
                ToolStripMenuItem item = new ToolStripMenuItem(col.Label)
                {
                    CheckOnClick = true,
                    Checked = col.Required || (_selectedColumnKeys?.Contains(col.Key) ?? false),
                    Enabled = !col.Required,
                    Tag = col.Key
                };
                if (col.Required)
                    item.Text = col.Label + "  ·  requis";

                item.CheckedChanged += (_, _) =>
                {
                    if (col.Required)
                    {
                        item.Checked = true;
                        return;
                    }

                    _selectedColumnKeys ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    if (item.Checked)
                        _selectedColumnKeys.Add(col.Key);
                    else
                        _selectedColumnKeys.Remove(col.Key);

                    ApplyColumnSelection(resetPage: false);
                };
                menu.Items.Add(item);
            }

            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem done = new ToolStripMenuItem("Fermer")
            {
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold)
            };
            done.Click += (_, _) => menu.Close(ToolStripDropDownCloseReason.CloseCalled);
            menu.Items.Add(done);

            // Ne pas Dispose pendant Closed : WinForms accède encore au menu → ObjectDisposedException.
            // Détail déjà fermé : plus de BeginInvoke possible, le menu est libéré par FormClosed.
            menu.Closed += (_, _) =>
            {
                if (IsDisposed || !IsHandleCreated)
                    return;
                BeginInvoke(new Action(() =>
                {
                    if (!menu.IsDisposed)
                        menu.Dispose();
                }));
            };
            _menuColonnes = menu;
            menu.Show(anchor, new Point(0, anchor.Height + 2));
        }

        private void ApplyColumnSelection(bool resetPage)
        {
            _displayColumns.Clear();
            _displayColumns.AddRange(ImportRowColumns.ApplySelection(_availableColumns, _selectedColumnKeys));

            if (resetPage)
                _currentPage = 0;

            _hoverRowIndex = -1;
            UpdatePager();
            _tableBody?.Invalidate();
            _tableHeader?.Invalidate();
        }

        private void RefreshTable()
        {
            _availableColumns.Clear();
            _availableColumns.AddRange(ImportRowColumns.ForDisplay(_kind, _rows));

            if (_selectedColumnKeys == null)
                _selectedColumnKeys = ImportRowColumns.DefaultSelection(_availableColumns);
            else
            {
                // Conserve la sélection ; force les colonnes requises
                foreach (ImportRowColumns.ColumnDef col in _availableColumns.Where(c => c.Required))
                    _selectedColumnKeys.Add(col.Key);
            }

            _displayColumns.Clear();
            _displayColumns.AddRange(ImportRowColumns.ApplySelection(_availableColumns, _selectedColumnKeys));

            _visibleRows.Clear();
            string q = (_searchQuery ?? "").Trim();
            bool hasQuery = q.Length > 0;

            foreach (ImportRowResult row in FilteredRows())
            {
                if (hasQuery)
                {
                    bool match = row.LineNumber.ToString().Contains(q, StringComparison.OrdinalIgnoreCase)
                        || ImportRowColumns.StatusLabel(row.Status).Contains(q, StringComparison.OrdinalIgnoreCase)
                        || (!string.IsNullOrEmpty(row.Error) && row.Error.Contains(q, StringComparison.OrdinalIgnoreCase))
                        || (row.Status == ImportRowStatus.Error
                            && ImportErrorFormatter.ResolveForRow(row, _errors).Contains(q, StringComparison.OrdinalIgnoreCase))
                        || row.Cells.Values.Any(v => (v ?? "").Contains(q, StringComparison.OrdinalIgnoreCase));
                    if (!match) continue;
                }
                _visibleRows.Add(row);
            }

            _currentPage = 0;
            _hoverRowIndex = -1;

            if (_countLabel != null)
                _countLabel.Text = $"{_visibleRows.Count} ligne{(_visibleRows.Count > 1 ? "s" : "")}";

            UpdatePager();

            if (_tableBody != null)
                _tableBody.Invalidate();
            if (_tableHeader != null)
                _tableHeader.Invalidate();

            UpdateMetricTiles();
        }

        private float[] GetColumnWeights()
        {
            // # | données… | Statut | Raison
            int n = _displayColumns.Count + 3;
            var weights = new float[n];
            weights[0] = 0.08f;
            weights[^2] = 0.10f;
            weights[^1] = 0.22f;
            float dataWeight = 1f - weights[0] - weights[^2] - weights[^1];
            float perCol = dataWeight / Math.Max(_displayColumns.Count, 1);
            for (int i = 1; i <= _displayColumns.Count; i++)
                weights[i] = perCol;
            return weights;
        }

        private int[] GetColumnWidths(int totalWidth)
        {
            float[] weights = GetColumnWeights();
            int[] widths = new int[weights.Length];
            int used = 0;
            for (int i = 0; i < weights.Length - 1; i++)
            {
                widths[i] = (int)(totalWidth * weights[i]);
                used += widths[i];
            }
            widths[^1] = Math.Max(totalWidth - used, 40);

            // Colonne # : largeur mini pour numéros de ligne lisibles (ex. 718)
            if (widths[0] < IndexColMinWidth)
            {
                int deficit = IndexColMinWidth - widths[0];
                widths[0] = IndexColMinWidth;
                widths[^1] = Math.Max(40, widths[^1] - deficit);
            }

            // Colonne Statut : assez large pour le badge le plus long (« Déjà importé »).
            int statut = widths.Length - 2;
            int statutMin = TextRenderer.MeasureText(ImportRowColumns.StatusLabel(ImportRowStatus.AlreadyImported), BadgeFont).Width + 16 + 2 * PadCol;
            if (statut > 0 && widths[statut] < statutMin)
            {
                int deficit = statutMin - widths[statut];
                widths[statut] = statutMin;
                widths[^1] = Math.Max(40, widths[^1] - deficit);
            }
            return widths;
        }

        private void PaintTableHeader(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle bounds = _tableHeader.ClientRectangle;
            using (SolidBrush fond = new SolidBrush(_headerBg))
                g.FillRectangle(fond, bounds);

            int w = bounds.Width;
            int[] colWidths = GetColumnWidths(w);
            int x = 0;
            string[] headers = BuildHeaderLabels();

            for (int i = 0; i < headers.Length; i++)
            {
                Rectangle cell = new Rectangle(x, 0, colWidths[i], HeaderHeight);
                if (i == 0)
                {
                    TextRenderer.DrawText(g, headers[i], ThFont, cell, _textMuted,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
                }
                else
                {
                    TextRenderer.DrawText(g, headers[i].ToUpperInvariant(), ThFont,
                        new Rectangle(cell.X + PadCol, cell.Y, cell.Width - PadCol - 8, cell.Height),
                        _textMuted,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
                x += colWidths[i];
            }

            using Pen pen = new Pen(_border);
            g.DrawLine(pen, 0, bounds.Height - 1, bounds.Width, bounds.Height - 1);
        }

        private string[] BuildHeaderLabels()
        {
            var labels = new List<string> { "#" };
            labels.AddRange(_displayColumns.Select(c => c.Label));
            labels.Add("Statut");
            labels.Add("Raison");
            return labels.ToArray();
        }

        private void PaintTableBody(object sender, PaintEventArgs e)
        {
            if (_visibleRows.Count == 0)
            {
                TextRenderer.DrawText(e.Graphics, "Aucune ligne pour ce filtre.", CellFont,
                    _tableBody.ClientRectangle, _textMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                return;
            }

            Graphics g = e.Graphics;
            g.SetClip(e.ClipRectangle);
            int w = _tableBody.ClientSize.Width;
            int[] colWidths = GetColumnWidths(w);
            int startIdx = _currentPage * _pageSize;
            int endIdx = Math.Min(startIdx + _pageSize, _visibleRows.Count);
            int y = 0;

            for (int rowIdx = startIdx; rowIdx < endIdx; rowIdx++)
            {
                int pageLocalIdx = rowIdx - startIdx;
                ImportRowResult row = _visibleRows[rowIdx];
                bool isError = row.Status == ImportRowStatus.Error;
                bool hover = pageLocalIdx == _hoverRowIndex;
                Color rowBg = isError
                    ? (hover ? _errorRowHover : _errorRowBg)
                    : (hover ? _hoverRow : _bg);

                using (SolidBrush rowBrush = new SolidBrush(rowBg))
                    g.FillRectangle(rowBrush, 0, y, w, RowHeight);

                if (isError)
                {
                    using Pen accent = new Pen(_red, 3);
                    g.DrawLine(accent, 0, y, 0, y + RowHeight);
                }

                int x = 0;
                int col = 0;

                // # : centré, padding réduit → numéros lisibles (fichiers de plusieurs centaines de lignes)
                DrawCell(g, row.LineNumber.ToString(), x, y, colWidths[col], _textMuted, MonoFont,
                    IndexColPad, center: true);
                x += colWidths[col++];

                foreach (var def in _displayColumns)
                {
                    row.Cells.TryGetValue(def.Key, out string val);
                    DrawCell(g, val ?? "", x, y, colWidths[col], _text, CellFont, PadCol);
                    x += colWidths[col++];
                }

                DrawStatusBadge(g, row.Status, x, y, colWidths[col]);
                x += colWidths[col++];

                // Déjà importé : la raison (« non modifié ») est affichée en gris, ce n'est pas une erreur.
                string raison = isError ? ImportErrorFormatter.ResolveForRow(row, _errors)
                    : row.Status == ImportRowStatus.AlreadyImported ? RaisonDejaImporte(row.Error) : "";
                DrawCell(g, raison, x, y, colWidths[col], isError ? _red : _textMuted, CellFont, PadCol);

                using Pen pen = new Pen(_rowDivider);
                g.DrawLine(pen, 0, y + RowHeight - 1, w, y + RowHeight - 1);

                y += RowHeight;
            }
        }

        private void DrawCell(Graphics g, string text, int x, int y, int width, Color fg, Font font, int padLeft,
            bool center = false)
        {
            Rectangle rect = center
                ? new Rectangle(x + IndexColPad, y, Math.Max(8, width - IndexColPad * 2), RowHeight)
                : new Rectangle(x + padLeft, y, Math.Max(8, width - padLeft - 8), RowHeight);
            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
                | (center ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left);
            TextRenderer.DrawText(g, text, font, rect, fg, flags);
        }

        /// <summary>Raison d'un document déjà importé, sans le préfixe « Déjà importé : » déjà porté par le badge.</summary>
        private static string RaisonDejaImporte(string remarque)
        {
            const string prefixe = "Déjà importé : ";
            string r = remarque ?? "";
            return r.StartsWith(prefixe, StringComparison.OrdinalIgnoreCase) ? r.Substring(prefixe.Length) : r;
        }

        private void DrawStatusBadge(Graphics g, ImportRowStatus status, int x, int y, int width)
        {
            var (badgeBg, badgeFg) = ImportRowColumns.StatusBadgeColors(status, _dark);
            string label = ImportRowColumns.StatusLabel(status);
            Size textSize = TextRenderer.MeasureText(label, BadgeFont);
            int badgeW = textSize.Width + 16;
            int badgeH = 20;
            int bx = x + PadCol;
            int by = y + (RowHeight - badgeH) / 2;
            Rectangle badgeRect = new Rectangle(bx, by, badgeW, badgeH);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = GraphicsHelper.CreateRoundedPath(badgeRect, badgeH / 2);
            using SolidBrush brush = new SolidBrush(badgeBg);
            g.FillPath(brush, path);
            TextRenderer.DrawText(g, label, BadgeFont, badgeRect, badgeFg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        private int CountFor(StatFilter filter)
        {
            if (_rows.Count == 0)
            {
                return filter switch
                {
                    StatFilter.All => _record.Lignes,
                    StatFilter.Created => _record.Creations,
                    StatFilter.Updated => _record.Maj,
                    StatFilter.Error => _record.Erreurs,
                    _ => 0
                };
            }
            return filter switch
            {
                StatFilter.All => _rows.Count,
                StatFilter.Created => _rows.Count(r => r.Status == ImportRowStatus.Created),
                StatFilter.Updated => _rows.Count(r => r.Status == ImportRowStatus.Updated),
                StatFilter.Error => _rows.Count(r => r.Status == ImportRowStatus.Error),
                _ => 0
            };
        }

        private IEnumerable<ImportRowResult> FilteredRows()
        {
            foreach (ImportRowResult row in _rows)
            {
                if (_filter != StatFilter.All)
                {
                    ImportRowStatus expected = _filter switch
                    {
                        StatFilter.Created => ImportRowStatus.Created,
                        StatFilter.Updated => ImportRowStatus.Updated,
                        StatFilter.Error => ImportRowStatus.Error,
                        _ => row.Status
                    };
                    if (row.Status != expected) continue;
                }
                yield return row;
            }
        }

        private void ExportCsv()
        {
            if (_visibleRows.Count == 0) return;

            using SaveFileDialog sfd = new SaveFileDialog
            {
                Title = "Exporter les lignes d'import",
                Filter = "Fichier CSV (*.csv)|*.csv|Tous les fichiers (*.*)|*.*",
                FileName = $"{Path.GetFileNameWithoutExtension(_record.Fichier)}-{_record.Id[..8]}.csv",
                DefaultExt = "csv"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            ImportRowCsvExporter.Export(this, sfd.FileName, _visibleRows, _errors);
        }

        private Panel BuildColumnValidationPanel()
        {
            Color amber = Color.FromArgb(232, 148, 46);
            int contentW = Math.Max(280, (_drawer?.Width ?? 480) - PadX * 2);

            Panel scroll = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = _bg,
                AutoScroll = true,
                Padding = new Padding(PadX, 16, PadX, 24)
            };

            int y = 16;

            // Banner
            Panel banner = new Panel
            {
                Location = new Point(PadX, y),
                Size = new Size(contentW, 64),
                BackColor = _errorRowBg
            };
            banner.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, banner.Width - 1, banner.Height - 1);
                using GraphicsPath path = GraphicsHelper.CreateRoundedPath(r, 8);
                using SolidBrush fill = new SolidBrush(_errorRowBg);
                e.Graphics.FillPath(fill, path);
                using Pen pen = new Pen(Color.FromArgb(60, _red));
                e.Graphics.DrawPath(pen, path);
            };
            Label bannerTitle = new Label
            {
                Text = "Colonnes du fichier invalides",
                Font = new Font("Segoe UI Semibold", 10F, FontStyle.Bold),
                ForeColor = _red,
                AutoSize = false,
                Location = new Point(14, 10),
                Size = new Size(contentW - 28, 22),
                BackColor = Color.Transparent
            };
            Label bannerDesc = new Label
            {
                Text = "L'import a été bloqué avant tout traitement. Aucune ligne n'a été envoyée à Sage.",
                Font = new Font("Segoe UI", 8.25F),
                ForeColor = _textMuted,
                AutoSize = false,
                Location = new Point(14, 34),
                Size = new Size(contentW - 28, 24),
                BackColor = Color.Transparent
            };
            banner.Controls.Add(bannerTitle);
            banner.Controls.Add(bannerDesc);
            scroll.Controls.Add(banner);
            y += banner.Height + 14;

            // File chip
            Panel fileChip = new Panel
            {
                Location = new Point(PadX, y),
                Size = new Size(contentW, 34),
                BackColor = _bgMuted
            };
            string fileLabel = string.IsNullOrWhiteSpace(_fileName) ? "fichier.xlsx" : _fileName;
            fileChip.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, fileChip.Width - 1, fileChip.Height - 1);
                using GraphicsPath path = GraphicsHelper.CreateRoundedPath(r, 8);
                using SolidBrush fill = new SolidBrush(_bgMuted);
                e.Graphics.FillPath(fill, path);
                using Pen pen = new Pen(_border);
                e.Graphics.DrawPath(pen, path);
                using Font font = new Font("Consolas", 8.5F);
                using SolidBrush tb = new SolidBrush(_text);
                using StringFormat sf = new() { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
                e.Graphics.DrawString(fileLabel, font, tb, new RectangleF(12, 0, fileChip.Width - 24, fileChip.Height), sf);
            };
            scroll.Controls.Add(fileChip);
            y += fileChip.Height + 18;

            y = AddColumnSection(scroll, y, contentW,
                "Colonnes manquantes",
                "Attendues par le mapping d'import mais absentes du fichier.",
                _columnValidation.Missing,
                _red,
                true);

            y = AddColumnSection(scroll, y + 12, contentW,
                "Colonnes inconnues",
                "Présentes dans le fichier mais non reconnues par le processeur.",
                _columnValidation.Unknown,
                amber,
                false);

            // Spacer to ensure scroll extent
            scroll.Controls.Add(new Panel
            {
                Location = new Point(0, y + 8),
                Size = new Size(1, 1),
                BackColor = _bg
            });

            scroll.Resize += (_, _) =>
            {
                int w = Math.Max(280, scroll.ClientSize.Width - PadX * 2 - SystemInformation.VerticalScrollBarWidth);
                foreach (Control c in scroll.Controls)
                {
                    if (c.Left >= PadX - 2)
                        c.Width = Math.Min(c.Width > 100 ? w : c.Width, w);
                }
            };

            return scroll;
        }

        private int AddColumnSection(
            Panel parent,
            int y,
            int contentW,
            string title,
            string hint,
            List<string> items,
            Color tone,
            bool danger)
        {
            items ??= new List<string>();

            Label titleLbl = new Label
            {
                Text = title.ToUpperInvariant(),
                Font = new Font("Segoe UI Semibold", 7.5F, FontStyle.Bold),
                ForeColor = _textMuted,
                AutoSize = true,
                Location = new Point(PadX, y),
                BackColor = _bg
            };
            parent.Controls.Add(titleLbl);

            Label countLbl = new Label
            {
                Text = items.Count.ToString(),
                Font = new Font("Segoe UI", 7.5F),
                ForeColor = _textMuted,
                AutoSize = true,
                Location = new Point(PadX + contentW - 24, y),
                BackColor = _bg
            };
            parent.Controls.Add(countLbl);
            y += 18;

            Label hintLbl = new Label
            {
                Text = hint,
                Font = new Font("Segoe UI", 8F),
                ForeColor = _textMuted,
                AutoSize = false,
                Location = new Point(PadX, y),
                Size = new Size(contentW, 20),
                BackColor = _bg
            };
            parent.Controls.Add(hintLbl);
            y += 24;

            FlowLayoutPanel pills = new FlowLayoutPanel
            {
                Location = new Point(PadX, y),
                MaximumSize = new Size(contentW, 0),
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                BackColor = _bg
            };

            if (items.Count == 0)
            {
                Label empty = new Label
                {
                    Text = "Aucune",
                    Font = new Font("Segoe UI", 8.25F),
                    ForeColor = _textMuted,
                    AutoSize = false,
                    Size = new Size(contentW, 32),
                    TextAlign = ContentAlignment.MiddleLeft,
                    Padding = new Padding(10, 0, 0, 0),
                    BackColor = _bg
                };
                empty.Paint += (_, e) =>
                {
                    using Pen pen = new Pen(_border) { DashStyle = DashStyle.Dash };
                    e.Graphics.DrawRectangle(pen, 0, 0, empty.Width - 1, empty.Height - 1);
                };
                pills.Controls.Add(empty);
            }
            else
            {
                foreach (string col in items)
                    pills.Controls.Add(CreateColumnPill(col, tone, danger, contentW));
            }

            pills.PerformLayout();
            parent.Controls.Add(pills);
            return y + Math.Max(32, pills.PreferredSize.Height) + 8;
        }

        private Panel CreateColumnPill(string text, Color tone, bool danger, int contentW)
        {
            Color pillBg = danger
                ? (_dark ? Color.FromArgb(70, tone) : Color.FromArgb(30, tone))
                : (_dark ? Color.FromArgb(70, tone) : Color.FromArgb(30, tone));
            Color pillFg = danger
                ? tone
                : (_dark ? Color.FromArgb(250, 180, 80) : Color.FromArgb(180, 110, 20));

            using Font font = new Font("Consolas", 8F);
            Size textSize = TextRenderer.MeasureText(text, font);
            Panel pill = new Panel
            {
                Size = new Size(Math.Min(contentW, textSize.Width + 16), 26),
                Margin = new Padding(0, 0, 6, 6),
                BackColor = Color.Transparent
            };
            pill.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, pill.Width - 1, pill.Height - 1);
                using GraphicsPath path = GraphicsHelper.CreateRoundedPath(r, 6);
                using SolidBrush fill = new SolidBrush(pillBg);
                e.Graphics.FillPath(fill, path);
                using Pen pen = new Pen(Color.FromArgb(60, tone));
                e.Graphics.DrawPath(pen, path);
                using Font f = new Font("Consolas", 8F);
                using SolidBrush tb = new SolidBrush(pillFg);
                using StringFormat sf = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                e.Graphics.DrawString(text, f, tb, r, sf);
            };
            return pill;
        }

        private IEnumerable<string> FatalErrorMessages()
        {
            foreach (ImportError err in _errors)
            {
                if (err.LineNumber <= 0 && !string.IsNullOrWhiteSpace(err.Message))
                    yield return err.Message;
            }
        }

        private static void EnableDoubleBuffer(Control control)
        {
            typeof(Control).InvokeMember("DoubleBuffered",
                System.Reflection.BindingFlags.SetProperty | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                null, control, new object[] { true });
        }
    }
}
