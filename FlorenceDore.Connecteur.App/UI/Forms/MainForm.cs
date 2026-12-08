/*
 * ---------------------------------------------------------------------------
 * Fichier : UI/Forms/MainForm.cs (partial)
 * Rôle : Coque principale de l'application — champs, constructeur et structure UI.
 * Responsabilité : Sidebar, en-tête, pied de page, navigation entre vues et assemblage
 *   initial de l'interface (BuildUI).
 * Utilité : Fenêtre racine hébergeant les vues Imports, Exports, Paramètres et Guide.
 * Interactions : Délègue le tableau de bord à MainForm.Dashboard, les imports à
 *   MainForm.Import, les exports à MainForm.Export, les paramètres à MainForm.Settings,
 *   le guide d'utilisation et l'aide contextuelle à MainForm.Guide et le thème à MainForm.Theme. Consomme les composants UI (NavItem, Card, FlatButton),
 *   les paramètres du moteur (Parametres) et l'historique (ImportHistoryStore).
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using FlorenceDore.Connecteur.App.Models;
using FlorenceDore.Connecteur.App.Services;
using FlorenceDore.Connecteur.App.UI;
using FlorenceDore.Connecteur.Config;

namespace FlorenceDore.Connecteur.App
{
    /// <summary>
    /// Fenêtre principale du connecteur Florence Doré. Orchestre la navigation, l'affichage
    /// et les états globaux (thème, paramètres, historique, import en cours).
    /// </summary>
    public partial class MainForm : Form
    {
        private Color SidebarBg;
        private Color SidebarHover;
        private Color SidebarBorder;
        private Color SidebarTextDim;
        private Color SidebarAccent;
        private Color SidebarAccentFg;
        private Color Primary;
        private Color PrimaryHover;
        private Color PrimaryDisabled;
        private Color Brand;
        private Color Accent;
        private Color Indigo;
        private Color Teal;
        private Color BgApp;
        private Color BgWhite;
        private Color BorderLight;
        private Color TextDark;
        private Color TextMuted;
        private Color Secondary;
        private Color Green;
        private Color GreenBg;
        private Color Red;
        private Color RedBg;
        private Color HeaderBg;
        private Color RowHover;
        private Color AccentSoft;
        private Color AccentBorder;
        private Color AccentIcon;
        private Color SelectionBg;

        private enum AppView { Imports, Exports, Settings, Guide }

        private AppView _view = AppView.Imports;

        private string _themeMode = "light";
        private bool _dark;

        /// <summary>Paramètres partagés avec la console (parametres.json).</summary>
        private Parametres _parametres;
        /// <summary>Erreur de lecture si parametres.json existe mais est illisible ; null sinon.</summary>
        private string _parametresIllisibles;

        private Panel _rightContainer;
        private Panel _contentHost;
        private Panel _importsView;
        private Panel _exportView;
        private Panel _settingsView;
        private Label _headerTitle;
        private Label _headerSubtitle;
        /// <summary>Recherche de l'historique des exécutions (vue Imports, à côté de « Vider l'historique »).</summary>
        private TextBox _historySearchBox;
        private NavItem _navImports;
        private NavItem _navExports;
        private NavItem _navSettings;
        private NavItem _navGuide;

        private Label statusLabel;
        private Panel progressPanel;
        private Panel footerDot;
        private Color footerDotColor;

        private HistoryTable _importsTable;
        private string _importsSearchQuery = "";

        private bool _isImporting;
        private readonly List<ImportRecord> _history = new List<ImportRecord>();

        private static string ExcelFilter =>
            Appellations.Texte("Classeur {ERP} (*.xlsx)|*.xlsx|Tous les fichiers (*.*)|*.*");

        /// <summary>Version de l'application (celle de l'assemblage) : barre latérale et Paramètres.</summary>
        private static readonly Version VersionApplication = typeof(MainForm).Assembly.GetName().Version;

        private static string ThemePath =>
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ui-theme.txt");

        /// <summary>
        /// Initialise l'application : charge le thème, les paramètres, l'historique, construit l'UI et affiche la vue courante.
        /// </summary>
        public MainForm()
        {
            footerDotColor = Color.FromArgb(46, 160, 88);
            LoadThemeMode();
            LoadParametres();
            ReloadHistoryFromDisk();
            _dark = ResolveDark();
            ApplyPalette();
            InitializeForm();
            BuildUI();
            Navigate(_view);
            Shown += (s, e) =>
            {
                EnsureCurrentViewAtTop();
                AvertirParametresIllisibles();
            };
        }

        /// <summary>
        /// Charge parametres.json (créé avec les valeurs par défaut au premier lancement) et pointe l'historique.
        /// Fichier présent mais illisible : valeurs par défaut affichées, utilisateur prévenu au démarrage, et
        /// le fichier est conservé avant tout enregistrement (sinon chemins et mots de passe chiffrés seraient perdus).
        /// </summary>
        private void LoadParametres()
        {
            try
            {
                _parametres = Parametres.Charger();
            }
            catch (Exception ex)
            {
                _parametresIllisibles = ex.Message;
                _parametres = Parametres.ParDefaut();
            }
            ImportHistoryStore.Configurer(_parametres.DossierHistorique);
        }

        private void AvertirParametresIllisibles()
        {
            if (_parametresIllisibles == null) return;
            MessageBox.Show(this,
                "Le fichier des paramètres est illisible :\n" + Parametres.Fichier + "\n\n" + _parametresIllisibles
                + "\n\nLes valeurs par défaut sont affichées. Corrigez le fichier, ou ressaisissez les paramètres "
                + "puis enregistrez : l'ancien fichier sera conservé sous « " + Path.GetFileName(Parametres.Fichier) + ".illisible ».",
                "Paramètres illisibles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        /// <summary>Fermeture refusée pendant un import ou un export : le traitement Sage serait coupé en pleine écriture.</summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_isImporting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                MessageBox.Show(this,
                    "Un traitement est en cours dans Sage.\nAttendez la fin de l'import ou de l'export avant de fermer le connecteur.",
                    "Traitement en cours", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            base.OnFormClosing(e);
        }

        /// <summary>
        /// Retire et libère les contrôles enfants. Controls.Clear() seul ne libère rien : les handles Windows
        /// s'accumuleraient à chaque rafraîchissement de l'historique (limite de 10 000 par processus).
        /// </summary>
        private static void ViderControles(Control parent)
        {
            for (int i = parent.Controls.Count - 1; i >= 0; i--)
                parent.Controls[i].Dispose();
        }

        /// <summary>
        /// Assemble la structure visuelle : sidebar, en-tête, pied de page et les trois vues (Imports, Exports, Paramètres).
        /// La vue Guide n'est construite qu'à sa première ouverture (Navigate, MainForm.Guide).
        /// </summary>
        private void BuildUI()
        {
            Panel sidebar = BuildSidebar();
            sidebar.Dock = DockStyle.Left;
            sidebar.Width = 240;

            Panel header = BuildHeader();
            header.Dock = DockStyle.Top;
            header.Height = 76;

            Panel footer = BuildFooter();
            footer.Dock = DockStyle.Bottom;
            footer.Height = 36;

            _contentHost = new Panel { Dock = DockStyle.Fill, BackColor = BgApp };

            _rightContainer = new Panel { Dock = DockStyle.Fill, BackColor = BgApp };
            _rightContainer.SuspendLayout();
            _rightContainer.Controls.Add(_contentHost);
            _rightContainer.Controls.Add(footer);
            _rightContainer.Controls.Add(header);
            _rightContainer.ResumeLayout(false);

            this.SuspendLayout();
            this.Controls.Add(_rightContainer);
            this.Controls.Add(sidebar);
            this.ResumeLayout(false);

            _importsView = BuildImportsView();
            _exportView = BuildExportView();
            _settingsView = BuildSettingsView();
            _contentHost.Controls.Add(_importsView);
            _contentHost.Controls.Add(_exportView);
            _contentHost.Controls.Add(_settingsView);

            RefreshHistory();
        }

        /// <summary>
        /// Bascule entre les vues, met à jour la navigation et l'en-tête.
        /// </summary>
        private void Navigate(AppView view)
        {
            _view = view;

            _navImports?.SetActive(view == AppView.Imports);
            _navExports?.SetActive(view == AppView.Exports);
            _navSettings?.SetActive(view == AppView.Settings);
            _navGuide?.SetActive(view == AppView.Guide);

            if (_importsView != null) _importsView.Visible = view == AppView.Imports;
            if (_exportView != null) _exportView.Visible = view == AppView.Exports;
            if (_settingsView != null) _settingsView.Visible = view == AppView.Settings;
            if (_guideView != null) _guideView.Visible = view == AppView.Guide;
            AfficherCommandesGuideEnTete(view);

            switch (view)
            {
                case AppView.Imports:
                    SetHeader("Tableau de bord", Appellations.Texte("Importez le fichier {ERP} dans Sage V12 et suivez les exécutions."));
                    ReloadHistoryFromDisk();
                    RefreshHistory();
                    _importsView?.BringToFront();
                    ScrollPanelToTop(_importsView);
                    break;
                case AppView.Exports:
                    SetHeader("Exports", Appellations.Texte("Fichiers de retour vers {ERP} et export des factures (types 6 et 7)."));
                    RefreshExportHistory();
                    _exportView?.BringToFront();
                    ScrollPanelToTop(_exportView);
                    break;
                case AppView.Settings:
                    SetHeader("Paramètres", "Connexion Sage, dossiers d'échange, règles d'import et affichage.");
                    _settingsView?.BringToFront();
                    ScrollPanelToTop(_settingsView);
                    break;
                case AppView.Guide:
                    AfficherVueGuide();
                    break;
            }
        }

        private void EnsureCurrentViewAtTop()
        {
            switch (_view)
            {
                case AppView.Imports:
                    ScrollPanelToTop(_importsView);
                    break;
                case AppView.Exports:
                    ScrollPanelToTop(_exportView);
                    break;
                case AppView.Settings:
                    ScrollPanelToTop(_settingsView);
                    break;
            }
        }

        private static void ScrollPanelToTop(Panel panel)
        {
            if (panel == null) return;
            panel.AutoScrollPosition = new Point(0, 0);
            try
            {
                if (panel.VerticalScroll.Visible)
                    panel.VerticalScroll.Value = panel.VerticalScroll.Minimum;
            }
            catch { }
        }

        private void SetHeader(string title, string subtitle)
        {
            if (_headerTitle != null) _headerTitle.Text = title;
            if (_headerSubtitle != null) _headerSubtitle.Text = subtitle;
        }

        private Panel BuildSidebar()
        {
            Panel sidebar = new Panel { Width = 240, BackColor = SidebarBg };
            Color sbBorder = SidebarBorder;
            sidebar.Paint += (s, e) =>
            {
                using Pen pen = new Pen(sbBorder, 1);
                e.Graphics.DrawLine(pen, sidebar.Width - 1, 0, sidebar.Width - 1, sidebar.Height);
            };

            FlowLayoutPanel nav = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(12, 8, 12, 12),
                BackColor = SidebarBg
            };

            Panel bottomPanel = new Panel { Dock = DockStyle.Bottom, Height = 40, BackColor = SidebarBg };
            bottomPanel.Paint += (s, e) =>
            {
                using Pen pen = new Pen(sbBorder, 1);
                e.Graphics.DrawLine(pen, 12, 0, bottomPanel.Width - 12, 0);
            };

            Panel logoPanel = new Panel { Dock = DockStyle.Top, Height = 76, BackColor = SidebarBg };
            Panel brandChip = new Panel { Size = new Size(32, 32), Location = new Point(20, 22), BackColor = SidebarBg };
            brandChip.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using GraphicsPath path = GraphicsHelper.CreateRoundedPath(brandChip.ClientRectangle, 8);
                using SolidBrush b = new SolidBrush(Brand);
                e.Graphics.FillPath(b, path);
                using Font gf = new Font("Segoe MDL2 Assets", 11F);
                using SolidBrush tb = new SolidBrush(Color.White);
                using StringFormat sf = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                e.Graphics.DrawString("", gf, tb, brandChip.ClientRectangle, sf);
            };
            logoPanel.Controls.Add(brandChip);
            Label logoTitle = new Label
            {
                Text = Appellations.Texte("{CLIENT}"),
                Font = UiFonts.SemiBold(10F),
                ForeColor = SidebarTextDim,
                AutoSize = true,
                Location = new Point(60, 22),
                BackColor = SidebarBg
            };
            Label logoSub = new Label
            {
                Text = "Connecteur Sage V12",
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(140, 150, 175),
                AutoSize = true,
                Location = new Point(60, 42),
                BackColor = SidebarBg
            };
            logoPanel.Controls.Add(logoTitle);
            logoPanel.Controls.Add(logoSub);

            Label navLabel = new Label
            {
                Text = "ESPACE DE TRAVAIL",
                Font = new Font("Segoe UI", 7.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(120, 130, 155),
                AutoSize = true,
                Margin = new Padding(10, 0, 0, 8),
                BackColor = SidebarBg
            };
            nav.Controls.Add(navLabel);

            _navImports = AddNavItem(nav, "", "Imports", AppView.Imports);
            _navExports = AddNavItem(nav, "", "Exports", AppView.Exports);
            _navSettings = AddNavItem(nav, "", "Paramètres", AppView.Settings);
            _navGuide = AddNavItem(nav, "", "Guide", AppView.Guide);

            Label version = new Label
            {
                Text = $"v{VersionApplication.Major}.{VersionApplication.Minor} · Sage V12",
                Font = new Font("Segoe UI", 7.5F),
                ForeColor = Color.FromArgb(110, 120, 145),
                AutoSize = true,
                Location = new Point(22, 14),
                BackColor = SidebarBg
            };
            bottomPanel.Controls.Add(version);

            // Logo Altaïs (texte éclairci pour la sidebar sombre, points magenta conservés).
            Image altais = ChargerLogoAltaisSidebar();
            if (altais != null)
            {
                int h = 16;
                int w = altais.Width * h / altais.Height;
                PictureBox logo = new PictureBox
                {
                    Image = altais,
                    SizeMode = PictureBoxSizeMode.Zoom,
                    Size = new Size(w, h),
                    BackColor = SidebarBg
                };
                logo.Disposed += (s, e) => altais.Dispose(); // la PictureBox ne libère pas son image
                bottomPanel.Controls.Add(logo);
                bottomPanel.Resize += (s, e) => logo.Location = new Point(bottomPanel.Width - w - 22, 13);
            }

            sidebar.Controls.Add(nav);
            sidebar.Controls.Add(bottomPanel);
            sidebar.Controls.Add(logoPanel);

            return sidebar;
        }

        /// <summary>
        /// Logo Altaïs adapté au fond sombre de la sidebar : le texte bleu nuit est éclairci,
        /// les points magenta sont conservés.
        /// </summary>
        private Image ChargerLogoAltaisSidebar()
        {
            using Image source = ChargerLogoAltais();
            if (source == null) return null;
            return SafeExecution.Ignore<Image>(() =>
            {
                Bitmap bmp = new Bitmap(source);
                Color clair = SidebarTextDim;
                for (int y = 0; y < bmp.Height; y++)
                {
                    for (int x = 0; x < bmp.Width; x++)
                    {
                        Color c = bmp.GetPixel(x, y);
                        if (c.A == 0) continue;
                        bool magenta = c.R > 120 && c.R > c.B;
                        if (!magenta)
                            bmp.SetPixel(x, y, Color.FromArgb(c.A, clair.R, clair.G, clair.B));
                    }
                }
                return bmp;
            }, fallback: null, context: "ChargerLogoAltaisSidebar");
        }

        private NavItem AddNavItem(FlowLayoutPanel parent, string glyph, string text, AppView view)
        {
            NavItem item = new NavItem(glyph, text, view == _view)
            {
                Width = 216,
                Height = 36,
                Margin = new Padding(0, 0, 0, 2),
                BgActive = SidebarAccent,
                BgHover = SidebarHover,
                FgActive = SidebarAccentFg,
                // Écart volontaire avec Plastem (FgHover = TextDark) : en thème clair, TextDark sur
                // SidebarHover rendait le libellé illisible au survol.
                FgHover = SidebarAccentFg,
                FgNormal = SidebarTextDim
            };
            item.Click += (s, e) => Navigate(view);
            parent.Controls.Add(item);
            return item;
        }

        private Panel BuildHeader()
        {
            Panel header = new Panel { Height = 76, BackColor = BgApp };
            Color bl = BorderLight;
            header.Paint += (s, e) =>
            {
                using (Pen pen = new Pen(bl, 1))
                    e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            };

            _headerTitle = new Label
            {
                Text = "Tableau de bord",
                Font = UiFonts.SemiBold(14.5F),
                ForeColor = TextDark,
                AutoSize = true,
                Location = new Point(32, 16),
                BackColor = BgApp
            };
            header.Controls.Add(_headerTitle);

            // Identité Altaïs (réunion du 01/12/2026) : mention affichée à droite du titre, sur toutes les vues.
            Label marque = new Label
            {
                Text = "Altaïs – Tout pour la gestion",
                Font = UiFonts.SemiBold(9.5F),
                ForeColor = Primary,
                AutoSize = true,
                BackColor = BgApp
            };
            void PlacerMarque() => marque.Location = new Point(_headerTitle.Right + 14, _headerTitle.Top + 7);
            _headerTitle.SizeChanged += (s, e) => PlacerMarque();
            PlacerMarque();
            header.Controls.Add(marque);

            _headerSubtitle = new Label
            {
                Text = Appellations.Texte("Importez le fichier {ERP} dans Sage V12 et suivez les exécutions."),
                Font = new Font("Segoe UI", 9F),
                ForeColor = TextMuted,
                AutoSize = true,
                Location = new Point(33, 42),
                BackColor = BgApp
            };
            header.Controls.Add(_headerSubtitle);

            // La recherche de l'historique est dans la vue Imports, à côté de « Vider l'historique » (03/12/2026).
            // À droite : « Aide sur cette page » ou, dans la vue Guide, « Version imprimable » (MainForm.Guide).
            AjouterCommandesGuideEnTete(header);
            return header;
        }

        private Panel BuildFooter()
        {
            Panel footer = new Panel { Height = 36, BackColor = BgApp };
            Color bl = BorderLight;
            footer.Paint += (s, e) =>
            {
                using (Pen pen = new Pen(bl, 1))
                    e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
            };

            progressPanel = new Panel
            {
                Size = new Size(0, 4),
                Location = new Point(0, 0),
                BackColor = Primary,
                Visible = false
            };
            footer.Controls.Add(progressPanel);
            progressPanel.BringToFront();

            footerDot = new Panel { Size = new Size(8, 8), Location = new Point(20, 14), BackColor = BgApp };
            footerDot.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush b = new SolidBrush(footerDotColor))
                    e.Graphics.FillEllipse(b, 0, 0, 7, 7);
            };
            footer.Controls.Add(footerDot);

            statusLabel = new Label
            {
                Text = Appellations.Texte("Prêt — Connecteur {ERP} → Sage V12"),
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8.5F),
                Location = new Point(36, 10),
                AutoSize = true,
                BackColor = BgApp
            };
            footer.Controls.Add(statusLabel);

            return footer;
        }
    }
}
