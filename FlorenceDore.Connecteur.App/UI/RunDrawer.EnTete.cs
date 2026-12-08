/*
 * ---------------------------------------------------------------------------
 * Fichier : UI/RunDrawer.EnTete.cs (partial)
 * Rôle : Haut du détail d'une exécution.
 * Responsabilité : Titre, tuiles de compteurs (filtres par statut), barre de recherche et d'outils,
 *   choix des colonnes affichées et export CSV des lignes visibles.
 * Interactions : RunDrawer (noyau), RunDrawer.Tableau (RefreshTable), RunDrawer.Erreurs (bouton Erreurs),
 *   ImportRowColumns.
 * ---------------------------------------------------------------------------
 */
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using FlorenceDore.Connecteur.App.Models;

namespace FlorenceDore.Connecteur.App.UI
{
    public partial class RunDrawer
    {
        private Panel BuildHeader()
        {
            Panel header = new Panel { Dock = DockStyle.Fill, BackColor = _bg, Padding = new Padding(PadX, 16, 16, 12) };
            AjouterFilet(header);

            Label kicker = new Label
            {
                Text = "EXÉCUTION",
                Font = LabelFont,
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
                Font = MonoFont,
                ForeColor = _textMuted,
                AutoSize = false,
                Location = new Point(PadX, 54),
                Size = new Size(600, 16),
                BackColor = _bg
            };
            header.Controls.Add(sub);

            Panel close = CreerBoutonDessine(new Size(28, 28), Close);
            close.AccessibleName = "Fermer";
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
                DessinerGlyphe(e.Graphics, "\uE711", hover ? _text : _textMuted, r);
            };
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
            AjouterFilet(bar);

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
                TextRenderer.DrawText(e.Graphics, label, LabelFont, labelRect, _textMuted,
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
            AjouterFilet(bar);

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
            Panel btn = CreerBoutonDessine(new Size(width, height), onClick);
            // Nom lu par les lecteurs d'écran (et par l'outil des captures du guide) : le libellé est dessiné.
            btn.AccessibleName = label;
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
            return btn;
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
                    Checked = col.Required || _selectedColumnKeys.Contains(col.Key),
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

            ImportRowCsvExporter.Export(this, sfd.FileName, _visibleRows);
        }
    }
}
