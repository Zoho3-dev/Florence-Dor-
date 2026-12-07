/*
 * ---------------------------------------------------------------------------
 * Fichier : UI/Forms/MainForm.Dashboard.cs (partial)
 * Rôle : Vue « Imports » (tableau de bord) de la fenêtre principale.
 * Responsabilité : Cartes d'import (une par onglet Flowork + import complet), historique des
 *   exécutions avec sa recherche (à côté de « Vider l'historique »), export CSV, suppression d'enregistrements
 *   et ouverture du détail (RunDrawer).
 * Utilité : Point central de lancement et de suivi des imports Flowork → Sage.
 * Interactions : ImportCardFactory, HistoryRowBuilder, ImportHistoryStore, RunDrawer,
 *   ImportKindResolver ; lancement des imports via MainForm.Import (RunImportAsync).
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using FlorenceDore.Connecteur.App.Models;
using FlorenceDore.Connecteur.App.Services;
using FlorenceDore.Connecteur.App.UI;
using FlorenceDore.Connecteur.Import;

namespace FlorenceDore.Connecteur.App
{
    public partial class MainForm
    {
        /// <summary>Carte d'import affichée sur le tableau de bord et ses contrôles.</summary>
        private sealed class CarteImport
        {
            /// <summary>Type d'import de la carte.</summary>
            public ImportKind? Kind { get; init; }
            public Card Card { get; set; }
            public FlatButton Button { get; set; }
            public Panel Badge { get; set; }
            public Label LastRun { get; set; }
        }

        private readonly List<CarteImport> _cartes = new List<CarteImport>();

        /// <summary>Grille des imports : 4 cartes par ligne, soit 2 lignes pour les 8 imports (03/12/2026).</summary>
        private const int CardColumns = 4;
        private const int CardRowHeight = 236;
        private const int CardGap = 20;

        /// <summary>Espace ajouté au-dessus d'« Exécutions récentes », en plus de l'écart sous la dernière ligne de cartes.</summary>
        private const int RunsHeaderTopGap = 8;

        /// <summary>
        /// Construit la vue Imports : grille des imports, liste d'historique et en-têtes de section.
        /// </summary>
        private Panel BuildImportsView()
        {
            Panel content = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(32, 32, 32, 24),
                BackColor = BgApp
            };

            const int cardRows = 2;
            TableLayoutPanel stack = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 4,
                BackColor = Color.Transparent
            };
            stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
            stack.RowStyles.Add(new RowStyle(SizeType.Absolute, cardRows * (CardRowHeight + CardGap)));
            stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 58 + RunsHeaderTopGap));
            stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 380));
            content.Controls.Add(stack);

            Panel importsHeader = CreateSectionHeader("Imports disponibles", "", out _);
            stack.Controls.Add(importsHeader, 0, 0);

            TableLayoutPanel importsGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = CardColumns,
                RowCount = cardRows,
                BackColor = Color.Transparent
            };
            for (int i = 0; i < CardColumns; i++)
                importsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / CardColumns));
            for (int i = 0; i < cardRows; i++)
                importsGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, CardRowHeight + CardGap));
            stack.Controls.Add(importsGrid, 0, 1);

            ImportCardTheme cardTheme = CreateImportCardTheme();
            _cartes.Clear();
            string fichier = _parametres?.NomFichier ?? "";

            // Ordre imposé : familles clients → clients → contacts → lieux → familles articles → articles,
            // précédés de l'import complet qui enchaîne les onglets dans cet ordre.
            var cartes = new[]
            {
                CreerCarte(cardTheme, ImportKind.Complet, Primary,
                    "Tous les onglets dans l'ordre imposé, puis archivage du fichier.",
                    fichier),
                CreerCarte(cardTheme, ImportKind.FamillesClients, Brand,
                    "Familles clients Flowork, importées avant les comptes clients.",
                    Onglets.FamillesClients),
                CreerCarte(cardTheme, ImportKind.Clients, Teal,
                    "Création et mise à jour des comptes clients, ID Flowork, compte payeur.",
                    Onglets.Clients),
                CreerCarte(cardTheme, ImportKind.Contacts, Indigo,
                    "Contacts des clients : service, fonction, téléphone, e-mail.",
                    Onglets.Contacts),
                CreerCarte(cardTheme, ImportKind.LieuxLivraison, Teal,
                    "Lieux de livraison des clients, dont le lieu principal.",
                    Onglets.LieuxLivraison),
                CreerCarte(cardTheme, ImportKind.FamillesArticles, Indigo,
                    "Familles d'articles de type détail.",
                    Onglets.FamillesArticles),
                CreerCarte(cardTheme, ImportKind.Articles, Brand,
                    "Articles, prix de vente, code taxe et compte de vente.",
                    Onglets.Articles),
                CreerCarte(cardTheme, ImportKind.DocumentsVente, Teal,
                    "Entêtes et lignes : bons de livraison (type 3) et factures (type 6).",
                    Onglets.DocumentsVente + " + " + Onglets.LignesVente)
            };

            for (int i = 0; i < cartes.Length; i++)
            {
                int col = i % CardColumns;
                int row = i / CardColumns;
                // Écart sous chaque ligne, dernière comprise : toutes les cartes ont ainsi la même hauteur.
                importsGrid.Controls.Add(WrapCell(cartes[i].Card, col < CardColumns - 1, true), col, row);
            }

            Panel runsHeader = CreateSectionHeader(
                "Exécutions récentes",
                "Cliquez sur une ligne pour ouvrir le détail des lignes traitées.",
                out Label runsSubtitle);
            runsHeader.Margin = new Padding(3, 3 + RunsHeaderTopGap, 3, 3);

            Panel clearHistoryBtn = new Panel
            {
                Size = new Size(132, 30),
                Cursor = Cursors.Hand,
                BackColor = Color.Transparent,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            clearHistoryBtn.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = clearHistoryBtn.ClientRectangle;
                r.Inflate(-1, -1);
                bool hover = r.Contains(clearHistoryBtn.PointToClient(Cursor.Position));
                using GraphicsPath path = GraphicsHelper.CreateRoundedPath(r, 6);
                using SolidBrush fill = new SolidBrush(hover ? RedBg : (_dark ? Secondary : Color.FromArgb(248, 249, 251)));
                e.Graphics.FillPath(fill, path);
                using Pen pen = new Pen(hover ? Red : BorderLight);
                e.Graphics.DrawPath(pen, path);
                using Font f = new Font("Segoe UI", 8.5F);
                using SolidBrush tb = new SolidBrush(hover ? Red : TextMuted);
                using StringFormat sf = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                e.Graphics.DrawString("Vider l'historique", f, tb, r, sf);
            };
            clearHistoryBtn.MouseEnter += (s, e) => clearHistoryBtn.Invalidate();
            clearHistoryBtn.MouseLeave += (s, e) => clearHistoryBtn.Invalidate();
            clearHistoryBtn.Click += (s, e) => ClearAllHistory();
            runsHeader.Controls.Add(clearHistoryBtn);
            clearHistoryBtn.BringToFront();

            // Recherche dans l'historique, à gauche de « Vider l'historique » (déplacée de l'en-tête le 03/12/2026).
            Panel historySearch = BuildHistorySearch();
            runsHeader.Controls.Add(historySearch);
            historySearch.BringToFront();

            runsHeader.Resize += (s, e) => LayoutRunsHeader(runsHeader, clearHistoryBtn, historySearch, runsSubtitle);
            runsHeader.HandleCreated += (s, e) => LayoutRunsHeader(runsHeader, clearHistoryBtn, historySearch, runsSubtitle);

            stack.Controls.Add(runsHeader, 0, 2);

            Card listCard = new Card
            {
                Dock = DockStyle.Fill,
                BackColor = BgWhite,
                BorderColor = BorderLight,
                Radius = 12,
                Padding = new Padding(0)
            };

            TableLayoutPanel listLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = BgWhite,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            listLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
            listLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            listCard.Controls.Add(listLayout);

            Panel headerHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = _dark ? Secondary : Color.FromArgb(248, 249, 251)
            };
            _importsHistoryHeader = HistoryRowBuilder.BuildTableHeader(CreateHistoryRowTheme());
            _importsHistoryHeader.Height = 38;
            headerHost.Controls.Add(_importsHistoryHeader);
            listLayout.Controls.Add(headerHost, 0, 0);

            Panel listScroll = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = BgWhite
            };
            _importsListScroll = listScroll;

            _historyList = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = BgWhite,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            listScroll.Controls.Add(_historyList);
            listLayout.Controls.Add(listScroll, 0, 1);

            listScroll.Resize += (s, e) =>
            {
                SyncHistoryListWidth();
                SyncImportsHistoryHeaderWidth();
            };
            _historyList.SizeChanged += (s, e) => SyncHistoryListWidth();

            stack.Controls.Add(listCard, 0, 3);

            return content;
        }

        /// <summary>Crée une carte d'import disponible et branche son bouton sur RunImportAsync.</summary>
        private CarteImport CreerCarte(ImportCardTheme theme, ImportKind kind, Color accent, string description, string fichier)
        {
            // Import complet mis en avant (03/12/2026) : fond violet clair, celui des icônes violettes (Contacts),
            // bordure violette et icône sur fond blanc pour rester lisible.
            bool miseEnAvant = kind == ImportKind.Complet;
            Color fondViolet = ImportCardFactory.IconBackground(Indigo, _dark);
            var carte = new CarteImport { Kind = kind };
            carte.Card = ImportCardFactory.Create(new ImportCardRequest
            {
                Glyph = ImportKindResolver.Glyph(kind),
                Title = ImportKindResolver.Libelle(kind),
                Description = description,
                FileName = fichier,
                AccentColor = accent,
                IconBackground = miseEnAvant ? BgWhite : ImportCardFactory.IconBackground(accent, _dark),
                IconForeground = accent,
                CardBackground = miseEnAvant ? fondViolet : (Color?)null,
                CardBorder = miseEnAvant ? (_dark ? Color.FromArgb(88, 82, 150) : Color.FromArgb(215, 213, 249)) : (Color?)null
            }, theme, out FlatButton button, out Panel badge, out Label lastRun);
            carte.Button = button;
            carte.Badge = badge;
            carte.LastRun = lastRun;
            button.Clicked += async (s, e) => await RunImportAsync(carte);
            _cartes.Add(carte);
            return carte;
        }

        private void SyncHistoryListWidth()
        {
            if (_historyList == null || _importsListScroll == null) return;
            int w = Math.Max(_importsListScroll.ClientSize.Width, 200);
            _historyList.Width = w;
            foreach (Control c in _historyList.Controls)
                c.Width = w;
        }

        private void SyncImportsHistoryHeaderWidth()
        {
            if (_importsHistoryHeader == null || _importsListScroll == null) return;
            int w = Math.Max(_importsListScroll.ClientSize.Width, 200);
            _importsHistoryHeader.SetBounds(0, 0, w, 38);
            _importsHistoryHeader.Invalidate();
        }

        private void UpdateImportCardLastRuns()
        {
            foreach (CarteImport carte in _cartes)
            {
                if (carte.Kind == null) continue;
                string libelle = ImportKindResolver.Libelle(carte.Kind.Value);
                SetLastRunLabel(carte.LastRun, _history.Find(r => r.Import == libelle));
            }
        }

        private static void SetLastRunLabel(Label lbl, ImportRecord rec)
        {
            if (lbl == null) return;
            if (rec == null) { lbl.Text = "Jamais lancé"; lbl.ForeColor = Color.Gray; return; }
            lbl.Text = RelativeTimeFormat.Format(rec.Date);
            lbl.ForeColor = rec.IsOk ? Color.FromArgb(61, 184, 122) : Color.FromArgb(224, 82, 82);
        }

        /// <summary>
        /// Recharge l'historique depuis le disque et rafraîchit la liste affichée (avec filtre de recherche).
        /// </summary>
        private void RefreshHistory()
        {
            if (_historyList == null) return;

            ReloadHistoryFromDisk();
            UpdateImportCardLastRuns();

            _historyList.SuspendLayout();
            ViderControles(_historyList);

            List<ImportRecord> visible = _history;
            string q = (_importsSearchQuery ?? "").Trim();
            if (q.Length > 0)
            {
                string ql = q.ToLowerInvariant();
                visible = _history.FindAll(r =>
                    ((r.Import ?? "").ToLowerInvariant().Contains(ql))
                    || ((r.Fichier ?? "").ToLowerInvariant().Contains(ql))
                    || ((r.Statut ?? "").ToLowerInvariant().Contains(ql)));
            }

            if (visible.Count == 0)
            {
                Panel emptyWrap = new Panel { Height = 160, BackColor = BgWhite };
                emptyWrap.Paint += (s, e) =>
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    Rectangle r = emptyWrap.ClientRectangle;
                    r.Inflate(-24, -16);
                    using Pen pen = new Pen(BorderLight, 1) { DashStyle = DashStyle.Dash };
                    using GraphicsPath path = GraphicsHelper.CreateRoundedPath(r, 12);
                    e.Graphics.DrawPath(pen, path);
                };
                Label empty = new Label
                {
                    Text = q.Length > 0
                        ? $"Aucun résultat pour \"{q}\"."
                        : "Aucun import enregistré\nLancez un import ci-dessus pour l'afficher ici.",
                    Font = new Font("Segoe UI", 9.5F),
                    ForeColor = TextMuted,
                    AutoSize = false,
                    Size = new Size(400, 48),
                    TextAlign = ContentAlignment.MiddleCenter,
                    BackColor = BgWhite
                };
                emptyWrap.Resize += (s, e) => empty.Location = new Point((emptyWrap.Width - empty.Width) / 2, 56);
                emptyWrap.Controls.Add(empty);
                emptyWrap.Width = Math.Max(_importsListScroll?.ClientSize.Width ?? 400, 200);
                _historyList.Controls.Add(emptyWrap);
                _historyList.ResumeLayout();
                SyncHistoryListWidth();
                return;
            }

            HistoryRowActions rowActions = CreateHistoryRowActions();
            HistoryRowTheme rowTheme = CreateHistoryRowTheme();

            foreach (ImportRecord rec in visible)
            {
                Panel r = HistoryRowBuilder.Create(rec, rowTheme, rowActions, rec.Id == _selectedRunId);
                r.Margin = Padding.Empty;
                _historyList.Controls.Add(r);
            }

            _historyList.ResumeLayout();
            SyncHistoryListWidth();
        }

        /// <summary>
        /// Ouvre le panneau latéral de détail d'une exécution (lignes traitées, filtres, export).
        /// </summary>
        private void OpenRunDrawer(ImportRecord rec)
        {
            _selectedRunId = rec.Id;
            ImportKind kind = ImportKindResolver.Resolve(rec.Import);
            ImportRowsSnapshot snapshot = ImportHistoryStore.LoadSnapshot(rec.Id);
            List<ImportRowResult> rows = snapshot?.Rows;
            List<ImportError> errors = snapshot?.Errors;
            ColumnValidationResult columnValidation = ImportHistoryStore.LoadColumnValidation(snapshot);
            // Double-clic « ouvrir dans Sage » : pas pour une simulation (rien n'a été écrit dans Sage).
            bool simulation = ImportHistoryStore.Get(rec.Id)?.Mode == Historique.ModeTraitement.Simulation;
            string fichierGcm = simulation ? null : _parametres?.SageFichierGcm;

            using (RunDrawer drawer = new RunDrawer(
                this, rec, kind, rows, errors, StatFilter.All, _dark,
                Primary, TextDark, TextMuted, BorderLight, BgApp, BgWhite, Secondary, Green, Red,
                columnValidation, fichierGcm))
            {
                drawer.ShowDialog(this);
            }
            _selectedRunId = null;
            RefreshHistory();
        }

        private ImportCardTheme CreateImportCardTheme() => new()
        {
            BgWhite = BgWhite,
            BorderLight = BorderLight,
            TextDark = TextDark,
            TextMuted = TextMuted,
            Primary = Primary,
            PrimaryHover = PrimaryHover,
            PrimaryDisabled = PrimaryDisabled,
            Green = Green,
            GreenBg = GreenBg,
            Secondary = Secondary
        };

        private HistoryRowTheme CreateHistoryRowTheme() => new()
        {
            Dark = _dark,
            BgWhite = BgWhite,
            Accent = Accent,
            BorderLight = BorderLight,
            TextDark = TextDark,
            TextMuted = TextMuted,
            Secondary = Secondary,
            Green = Green,
            GreenBg = GreenBg,
            Red = Red,
            RedBg = RedBg
        };

        private HistoryRowActions CreateHistoryRowActions() => new()
        {
            OpenDetail = OpenRunDrawer,
            Export = ExportHistoryRecord,
            Delete = DeleteHistoryRecord
        };

        /// <summary>Vrai (avec un message) si un import ou un export est en train d'écrire dans l'historique.</summary>
        private bool HistoriqueEnCoursDEcriture()
        {
            if (!_isImporting) return false;
            MessageBox.Show(this, "Impossible de modifier l'historique pendant un import ou un export.",
                "Traitement en cours", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return true;
        }

        private void DeleteHistoryRecord(ImportRecord rec)
        {
            if (HistoriqueEnCoursDEcriture()) return;

            string label = string.IsNullOrWhiteSpace(rec.Fichier) ? rec.Import : $"{rec.Import} — {rec.Fichier}";
            DialogResult confirm = MessageBox.Show(
                this,
                $"Supprimer cette exécution ?\n\n{label}\n{rec.Date.ToLocalTime():dd/MM/yyyy HH:mm}",
                "Supprimer l'historique",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (confirm != DialogResult.Yes)
                return;

            string erreur;
            try
            {
                erreur = ImportHistoryStore.Delete(rec.Id) ? null : "enregistrement introuvable.";
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                erreur = ex.Message; // fichier verrouillé, dossier en lecture seule…
            }
            if (erreur != null)
            {
                MessageBox.Show(this, "Impossible de supprimer cet enregistrement : " + erreur, "Suppression",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (_lastImportId == rec.Id)
                _lastImportId = null;

            ReloadHistoryFromDisk();
            RefreshHistory();
            RefreshExportHistory();
        }

        private void ClearAllHistory()
        {
            if (HistoriqueEnCoursDEcriture()) return;

            // Le dossier d'historique contient les imports ET les exports de factures : les deux sont supprimés.
            int total = _history.Count + ImportHistoryStore.LoadExports().Count;
            if (total == 0)
            {
                MessageBox.Show(this, "L'historique est déjà vide.", "Vider l'historique",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            DialogResult confirm = MessageBox.Show(
                this,
                $"Supprimer les {total} exécutions enregistrées (imports et exports) ?\n\n" +
                "Cette action est irréversible. Les fichiers retour archivés sont conservés.",
                "Vider l'historique",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (confirm != DialogResult.Yes)
                return;

            try
            {
                ImportHistoryStore.DeleteAll();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                MessageBox.Show(this, "L'historique n'a été vidé qu'en partie : " + ex.Message, "Vider l'historique",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            _lastImportId = null;
            ReloadHistoryFromDisk();
            RefreshHistory();
            RefreshExportHistory();
        }

        private void ExportHistoryRecord(ImportRecord rec)
        {
            ImportRowsSnapshot snapshot = ImportHistoryStore.LoadSnapshot(rec.Id);
            List<ImportRowResult> rows = snapshot?.Rows;
            if (rows == null || rows.Count == 0)
                return;

            using SaveFileDialog sfd = new SaveFileDialog
            {
                Title = "Exporter les lignes d'import",
                Filter = "Fichier CSV (*.csv)|*.csv|Tous les fichiers (*.*)|*.*",
                FileName = $"{Path.GetFileNameWithoutExtension(rec.Fichier.Split("  ·  ")[0])}-{rec.Id[..Math.Min(8, rec.Id.Length)]}.csv",
                DefaultExt = "csv"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            ImportRowCsvExporter.Export(this, sfd.FileName, rows, snapshot.Errors);
        }

        /// <summary>Largeur de la recherche de l'historique : réduite jusqu'à ce minimum quand la fenêtre est étroite.</summary>
        private const int HistorySearchWidth = 260;
        private const int HistorySearchMinWidth = 150;

        private static void LayoutRunsHeader(Panel header, Panel clearBtn, Panel search, Label subtitle)
        {
            clearBtn.Location = new Point(Math.Max(header.Width - clearBtn.Width, 0), 2);

            // La recherche garde sa largeur tant que le titre tient à gauche, puis rétrécit jusqu'au minimum.
            const int gap = 10;
            int titreDroite = 0;
            foreach (Control c in header.Controls)
                if (c is Label l && l != subtitle && l.Visible) titreDroite = Math.Max(titreDroite, l.Right);
            int disponible = clearBtn.Left - gap - (titreDroite + 24);
            search.Width = Math.Max(HistorySearchMinWidth, Math.Min(HistorySearchWidth, disponible));
            search.Location = new Point(Math.Max(clearBtn.Left - gap - search.Width, 0), 2);

            int btnReserve = header.Width - search.Left + 12;
            foreach (Control c in header.Controls)
            {
                if (c == clearBtn || c == search) continue;
                if (c is Label lbl)
                {
                    lbl.MaximumSize = new Size(Math.Max(header.Width - btnReserve, 120), 0);
                    if (lbl == subtitle)
                        lbl.Width = Math.Min(lbl.PreferredWidth, Math.Max(header.Width - btnReserve, 120));
                }
            }
        }

        /// <summary>
        /// Champ de recherche de l'historique des exécutions (import, fichier, statut) : bordure accentuée au focus,
        /// croix pour effacer, Échap pour vider.
        /// </summary>
        private Panel BuildHistorySearch()
        {
            Panel wrap = new Panel { Size = new Size(HistorySearchWidth, 30), BackColor = Color.Transparent, Cursor = Cursors.IBeam };

            Label icone = new Label
            {
                Text = "",
                Font = new Font("Segoe MDL2 Assets", 9F),
                ForeColor = TextMuted,
                AutoSize = true,
                Location = new Point(10, 8),
                BackColor = BgWhite
            };
            wrap.Controls.Add(icone);

            TextBox box = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = BgWhite,
                ForeColor = TextDark,
                Font = new Font("Segoe UI", 9F),
                Location = new Point(32, 7),
                PlaceholderText = "Rechercher dans l'historique…",
                Text = _importsSearchQuery ?? "",
                // Pas de focus automatique à l'ouverture (sinon bordure violette et texte d'aide masqué) : clic pour saisir.
                TabStop = false
            };
            wrap.Controls.Add(box);
            _historySearchBox = box;

            Label effacer = new Label
            {
                Text = "",
                Font = new Font("Segoe MDL2 Assets", 8F),
                ForeColor = TextMuted,
                AutoSize = false,
                Size = new Size(24, 24),
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand,
                BackColor = BgWhite,
                Visible = box.Text.Length > 0
            };
            ToolTip infoBulle = new ToolTip();
            infoBulle.SetToolTip(effacer, "Effacer la recherche");
            effacer.Disposed += (s, e) => infoBulle.Dispose();
            effacer.MouseEnter += (s, e) => effacer.ForeColor = TextDark;
            effacer.MouseLeave += (s, e) => effacer.ForeColor = TextMuted;
            effacer.Click += (s, e) => { box.Clear(); box.Focus(); };
            wrap.Controls.Add(effacer);

            void Placer()
            {
                effacer.Location = new Point(wrap.Width - effacer.Width - 4, (wrap.Height - effacer.Height) / 2);
                box.Width = Math.Max(effacer.Left - box.Left - 2, 40);
            }
            wrap.Resize += (s, e) => Placer();
            Placer();

            wrap.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = wrap.ClientRectangle;
                r.Width -= 1;
                r.Height -= 1;
                using GraphicsPath path = GraphicsHelper.CreateRoundedPath(r, 6);
                using SolidBrush fill = new SolidBrush(BgWhite);
                e.Graphics.FillPath(fill, path);
                using Pen pen = new Pen(box.Focused ? Primary : BorderLight, 1);
                e.Graphics.DrawPath(pen, path);
            };
            wrap.Click += (s, e) => box.Focus();
            icone.Click += (s, e) => box.Focus();
            box.GotFocus += (s, e) => wrap.Invalidate();
            box.LostFocus += (s, e) => wrap.Invalidate();
            box.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape && box.Text.Length > 0)
                {
                    box.Clear();
                    e.SuppressKeyPress = true;
                }
            };
            box.TextChanged += (s, e) =>
            {
                effacer.Visible = box.Text.Length > 0;
                _importsSearchQuery = box.Text ?? "";
                if (_view == AppView.Imports) RefreshHistory();
            };
            return wrap;
        }

        private Panel CreateSectionHeader(string title, string subtitle, out Label subtitleLabel)
        {
            Panel p = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };

            Label titleLbl = new Label
            {
                Text = title,
                Font = UiFonts.SemiBold(13F),
                ForeColor = TextDark,
                AutoSize = true,
                Location = new Point(2, 2),
                BackColor = Color.Transparent
            };
            p.Controls.Add(titleLbl);

            Label subLbl = new Label
            {
                Text = subtitle,
                Font = new Font("Segoe UI", 9.5F),
                ForeColor = TextMuted,
                AutoSize = true,
                Location = new Point(3, 28),
                BackColor = Color.Transparent,
                Visible = !string.IsNullOrEmpty(subtitle)
            };
            p.Controls.Add(subLbl);
            subtitleLabel = subLbl;
            return p;
        }

        private Panel WrapCell(Control card, bool rightGap, bool bottomGap = false)
        {
            Panel cell = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            card.Dock = DockStyle.Fill;
            cell.Padding = new Padding(0, 0, rightGap ? CardGap : 0, bottomGap ? CardGap : 0);
            cell.Controls.Add(card);
            return cell;
        }

        private void ResetAllImportCardBadges()
        {
            foreach (CarteImport carte in _cartes)
                if (carte.Badge != null) carte.Badge.Visible = false;
        }
    }
}
