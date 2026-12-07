/*
 * HistoryTable.cs — Tableau « Exécutions récentes » des vues Imports et Exports.
 *
 * Rôle : carte arrondie avec l'en-tête des colonnes, puis la liste défilante des lignes d'historique.
 * Responsabilité : construire la carte, remplacer les lignes (ou afficher un message encadré quand il n'y en a pas)
 *   et garder lignes et en-tête à la largeur visible de la liste.
 * Utilité : une seule construction pour l'historique des imports et celui des fichiers renvoyés à Flowork.
 * Interactions : Card, HistoryRowBuilder (en-tête et lignes), GraphicsHelper ; utilisé par MainForm.
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FlorenceDore.Connecteur.App.UI
{
    /// <summary>Tableau d'historique : en-tête des colonnes et liste défilante des lignes.</summary>
    internal sealed class HistoryTable
    {
        private const int HeaderHeight = 38;

        private readonly HistoryRowTheme _theme;
        private readonly Panel _header;
        private readonly Panel _scroll;
        private readonly FlowLayoutPanel _list;

        /// <summary>Carte à placer dans la vue (position et taille fixées par l'appelant).</summary>
        public Card Card { get; }

        /// <param name="theme">Couleurs du thème actif.</param>
        /// <param name="header">En-tête des colonnes, construit par <see cref="HistoryRowBuilder.BuildTableHeader"/>.</param>
        public HistoryTable(HistoryRowTheme theme, Panel header)
        {
            _theme = theme;
            _header = header;

            Card = new Card
            {
                BackColor = theme.BgWhite,
                BorderColor = theme.BorderLight,
                Radius = 12,
                Padding = Padding.Empty
            };

            TableLayoutPanel layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = theme.BgWhite,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, HeaderHeight));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            Card.Controls.Add(layout);

            Panel headerHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = theme.Dark ? theme.Secondary : Color.FromArgb(248, 249, 251)
            };
            header.Height = HeaderHeight;
            headerHost.Controls.Add(header);
            layout.Controls.Add(headerHost, 0, 0);

            _scroll = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = theme.BgWhite
            };
            _list = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = theme.BgWhite,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            _scroll.Controls.Add(_list);
            layout.Controls.Add(_scroll, 0, 1);

            _scroll.Resize += (s, e) => SyncWidths();
            _list.SizeChanged += (s, e) => SyncListWidth();
        }

        /// <summary>
        /// Remplace les lignes affichées, en libérant les précédentes (Controls.Clear() seul ne libère pas les handles
        /// Windows). Sans ligne, affiche <paramref name="emptyMessage"/> dans un cadre en pointillés.
        /// </summary>
        /// <param name="emptyMessageWidth">Largeur du texte du message vide (deux lignes centrées).</param>
        public void SetRows(IReadOnlyList<Control> rows, string emptyMessage, int emptyMessageWidth)
        {
            _list.SuspendLayout();
            for (int i = _list.Controls.Count - 1; i >= 0; i--)
                _list.Controls[i].Dispose();

            if (rows.Count == 0)
                _list.Controls.Add(CreateEmptyState(emptyMessage, emptyMessageWidth));
            foreach (Control row in rows)
            {
                row.Margin = Padding.Empty;
                _list.Controls.Add(row);
            }

            _list.ResumeLayout();
            SyncWidths();
        }

        private Panel CreateEmptyState(string message, int messageWidth)
        {
            Panel wrap = new Panel { Height = 160, BackColor = _theme.BgWhite };
            wrap.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = wrap.ClientRectangle;
                r.Inflate(-24, -16);
                using Pen pen = new Pen(_theme.BorderLight, 1) { DashStyle = DashStyle.Dash };
                using GraphicsPath path = GraphicsHelper.CreateRoundedPath(r, 12);
                e.Graphics.DrawPath(pen, path);
            };
            Label text = new Label
            {
                Text = message,
                Font = new Font("Segoe UI", 9.5F),
                ForeColor = _theme.TextMuted,
                AutoSize = false,
                Size = new Size(messageWidth, 48),
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = _theme.BgWhite
            };
            wrap.Resize += (s, e) => text.Location = new Point((wrap.Width - text.Width) / 2, 56);
            wrap.Controls.Add(text);
            wrap.Width = VisibleWidth;
            return wrap;
        }

        /// <summary>Largeur visible de la liste, au moins 200 px.</summary>
        private int VisibleWidth => Math.Max(_scroll.ClientSize.Width, 200);

        private void SyncWidths()
        {
            SyncListWidth();
            _header.SetBounds(0, 0, VisibleWidth, HeaderHeight);
            _header.Invalidate();
        }

        private void SyncListWidth()
        {
            int w = VisibleWidth;
            _list.Width = w;
            foreach (Control c in _list.Controls)
                c.Width = w;
        }
    }
}
