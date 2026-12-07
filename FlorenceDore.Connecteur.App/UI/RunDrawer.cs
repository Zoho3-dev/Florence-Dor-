/*
 * ---------------------------------------------------------------------------
 * Fichier : UI/RunDrawer.cs (partial)
 * Rôle : Panneau latéral modal affichant le détail ligne à ligne d'un import.
 * Responsabilité : Noyau du détail : champs, construction de la fenêtre et fond flouté sur la fenêtre
 *   parente, filtres par statut, outils de dessin communs. Le reste est réparti en fichiers partiels :
 *   RunDrawer.EnTete (titre, tuiles, recherche, colonnes, export CSV), RunDrawer.Tableau (tableau
 *   paginé, souris) et RunDrawer.Erreurs (colonnes invalides, erreurs bloquantes).
 * Utilité : Permet à l'utilisateur d'analyser chaque exécution après import ou depuis l'historique.
 * Interactions : ImportRecord, ImportRowResult, ImportRowColumns, ImportHistoryStore
 *   (données passées par MainForm.Dashboard), MainForm comme propriétaire modal.
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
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
    public partial class RunDrawer : Form
    {
        private readonly ImportKind _kind;
        private readonly ImportRecord _record;
        private readonly List<ImportRowResult> _rows;
        private readonly List<ImportError> _errors;
        private readonly ColumnValidationResult _columnValidation;
        private readonly string _fileName;
        private readonly string _fichierGcmSage;
        private readonly bool _dark;
        /// <summary>Palette du thème, pour les teintes propres au détail (lignes en erreur, voile, avertissements).</summary>
        private readonly AppPalette _palette;
        private StatFilter _filter;
        private string _searchQuery = "";

        private Panel _drawer;
        private Panel _tableHeader;
        private Panel _tableBody;
        private TextBox _searchBox;
        private Label _countLabel;
        private readonly List<ImportRowColumns.ColumnDef> _displayColumns = new();
        private readonly List<ImportRowColumns.ColumnDef> _availableColumns = new();
        private readonly HashSet<string> _selectedColumnKeys;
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
        /// <summary>Largeur ajoutée au texte d'un badge de statut (8 px de chaque côté).</summary>
        private const int BadgeExtraWidth = 16;
        // Hauteurs des bandeaux du haut : en-tête, tuiles de compteurs, barre de recherche.
        private const int EnTeteHeight = 80;
        private const int TuilesHeight = 106;
        private const int RechercheHeight = 52;

        // Polices partagées (statiques, jamais libérées : ne pas les mettre dans un using).
        /// <summary>Petits libellés en gras : surtitre, en-têtes de colonnes, badges de statut, libellés des tuiles.</summary>
        private static readonly Font LabelFont = new("Segoe UI", 8.25F, FontStyle.Bold);
        private static readonly Font TitleFont = new("Segoe UI", 12.75F, FontStyle.Bold);
        /// <summary>Texte à chasse fixe : nom du fichier, n° de ligne.</summary>
        private static readonly Font MonoFont = new("Consolas", 8.25F);
        private static readonly Font CellFont = new("Segoe UI", 9F);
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
        /// <param name="fichierGcmSage">Base Sage (.gcm) : double-clic sur un document, un client ou un article pour l'ouvrir dans Sage.</param>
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
            _availableColumns.AddRange(ImportRowColumns.ForDisplay(kind, _rows));
            _selectedColumnKeys = ImportRowColumns.DefaultSelection(_availableColumns);
            _displayColumns.AddRange(ImportRowColumns.ApplySelection(_availableColumns, _selectedColumnKeys));
            _errors = errors ?? new List<ImportError>();
            _columnValidation = columnValidation;
            _fileName = record?.Fichier ?? "";
            _filter = initialFilter;
            _dark = dark;
            _palette = AppPalette.For(dark);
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
            _errorRowBg = _palette.ErrorRowBg;
            _errorRowHover = _palette.ErrorRowHover;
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
            backdrop.Controls.Add(_drawer);

            TableLayoutPanel layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                BackColor = _bg
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, EnTeteHeight));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, TuilesHeight));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, RechercheHeight));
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

            // Voile sombre à 20 % d'opacité sur la capture floutée de la fenêtre.
            using SolidBrush brush = new SolidBrush(_palette.Overlay);
            g.FillRectangle(brush, r);
        }

        /// <summary>
        /// Bouton du détail dessiné à la main (l'appelant ajoute le dessin) : main au survol, redessiné à l'entrée et
        /// à la sortie de la souris.
        /// </summary>
        private Panel CreerBoutonDessine(Size taille, Action clic)
        {
            Panel btn = new Panel { Size = taille, Cursor = Cursors.Hand, BackColor = _bg };
            btn.MouseEnter += (s, e) => btn.Invalidate();
            btn.MouseLeave += (s, e) => btn.Invalidate();
            btn.Click += (s, e) => { if (btn.Enabled) clic(); };
            return btn;
        }

        /// <summary>Glyphe Segoe MDL2 centré dans le rectangle (boutons de fermeture et de pagination).</summary>
        private static void DessinerGlyphe(Graphics g, string glyphe, Color couleur, Rectangle r)
        {
            using Font gf = new Font("Segoe MDL2 Assets", 9F);
            using SolidBrush tb = new SolidBrush(couleur);
            using StringFormat sf = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(glyphe, gf, tb, r, sf);
        }

        /// <summary>Filet de séparation à la couleur de bordure, en bas du panneau (ou en haut).</summary>
        private void AjouterFilet(Panel panneau, bool enHaut = false)
        {
            panneau.Paint += (s, e) =>
            {
                int y = enHaut ? 0 : panneau.Height - 1;
                using Pen pen = new Pen(_border);
                e.Graphics.DrawLine(pen, 0, y, panneau.Width, y);
            };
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

        private static void EnableDoubleBuffer(Control control)
        {
            typeof(Control).InvokeMember("DoubleBuffered",
                System.Reflection.BindingFlags.SetProperty | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                null, control, new object[] { true });
        }
    }
}
