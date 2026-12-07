/*
 * ---------------------------------------------------------------------------
 * Fichier : UI/RunDrawer.Tableau.cs (partial)
 * Rôle : Tableau paginé des lignes traitées dans le détail d'une exécution.
 * Responsabilité : Construction du tableau et de la pagination, dessin des en-têtes, cellules et badges
 *   de statut, survol, clic (erreur de la ligne) et double-clic (ouverture dans Sage du document, du client ou de l'article).
 * Interactions : RunDrawer (noyau), ImportRowColumns, OuvertureSage, ErrorDetailForm.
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
    public partial class RunDrawer
    {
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
            AjouterFilet(bar, enHaut: true);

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
            // Layout (et non Resize) : le bloc central est replacé aussi quand le libellé des lignes change de longueur.
            bar.Layout += (s, e) =>
            {
                int centerY = (bar.Height - _prevPageBtn.Height) / 2;
                _prevPageBtn.Location = new Point(PadX, centerY);
                _nextPageBtn.Location = new Point(bar.Width - PadX - _nextPageBtn.Width, centerY);

                // Bloc central : libellé lignes + « Page » + liste des pages + « / N »
                const int ecartLibelle = 16, ecart = 6;
                int clusterW = _pageLabel.PreferredWidth + ecartLibelle
                  + pageCaption.PreferredWidth + ecart
                  + _pagePicker.Width + ecart
                  + _pageTotalLabel.PreferredWidth;
                int clusterX = Math.Max(_prevPageBtn.Right + 12, (bar.Width - clusterW) / 2);
                int labelY = centerY + 4;

                _pageLabel.Location = new Point(clusterX, labelY);
                int x = _pageLabel.Right + ecartLibelle;
                pageCaption.Location = new Point(x, labelY);
                x = pageCaption.Right + ecart;
                _pagePicker.Location = new Point(x, centerY - 1);
                x = _pagePicker.Right + ecart;
                _pageTotalLabel.Location = new Point(x, labelY);
            };

            return bar;
        }

        private Panel CreatePagerButton(string glyph, string tooltip, Action onClick)
        {
            Panel btn = CreerBoutonDessine(new Size(32, 28), onClick);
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
                DessinerGlyphe(e.Graphics, glyph, enabled ? _text : _textMuted, r);
            };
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

        /// <summary>Double-clic sur une ligne présente dans Sage (document, client ou article) : l'ouvre dans Sage Gestion commerciale.</summary>
        private void TableBody_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
                return;

            ImportRowResult row = RowAt(e.Y);
            if (row == null || !PeutOuvrirDansSage(row))
                return;

            string erreur = OuvertureSage.Ouvrir(_fichierGcmSage, row);
            if (erreur != null)
                MessageBox.Show(this, erreur, "Ouvrir dans Sage", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        /// <summary>Base Sage connue (pas une simulation) et ligne correspondant à un document, un client ou un article présent dans Sage.</summary>
        private bool PeutOuvrirDansSage(ImportRowResult row) =>
            _fichierGcmSage != null && OuvertureSage.PeutOuvrir(row);

        private void ShowRowErrorPopup(ImportRowResult row)
        {
            using var dlg = new ErrorDetailForm(
                $"Erreur — ligne {row.LineNumber}",
                ImportErrorFormatter.FormatRowDetails(row),
                _bg, _bgCard, _text, _primary);
            dlg.ShowDialog(this);
        }

        private void RefreshTable()
        {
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
            int statutMin = TextRenderer.MeasureText(ImportRowColumns.StatusLabel(ImportRowStatus.AlreadyImported), LabelFont).Width + BadgeExtraWidth + 2 * PadCol;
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
                    TextRenderer.DrawText(g, headers[i], LabelFont, cell, _textMuted,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
                }
                else
                {
                    TextRenderer.DrawText(g, headers[i].ToUpperInvariant(), LabelFont,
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
                string raison = isError ? ImportErrorFormatter.ResolveForRow(row)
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
            Size textSize = TextRenderer.MeasureText(label, LabelFont);
            int badgeW = textSize.Width + BadgeExtraWidth;
            int badgeH = 20;
            int bx = x + PadCol;
            int by = y + (RowHeight - badgeH) / 2;
            Rectangle badgeRect = new Rectangle(bx, by, badgeW, badgeH);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = GraphicsHelper.CreateRoundedPath(badgeRect, badgeH / 2);
            using SolidBrush brush = new SolidBrush(badgeBg);
            g.FillPath(brush, path);
            TextRenderer.DrawText(g, label, LabelFont, badgeRect, badgeFg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }
}
