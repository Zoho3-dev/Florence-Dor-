/*
 * HistoryRowBuilder.cs — Construction des lignes du tableau d'historique des imports.
 *
 * Rôle : assembler l'en-tête et chaque ligne de données à partir d'un ImportRecord.
 * Responsabilité : positionner les colonnes, les métriques, les badges de statut et les actions.
 * Utilité : factoriser la logique d'affichage de l'historique pour la vue principale.
 * Interactions : ImportRecord, HistoryTableLayout, GraphicsHelper, RelativeTimeFormat, ImportKindResolver.
 */
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using FlorenceDore.Connecteur.App.Models;

namespace FlorenceDore.Connecteur.App.UI
{
    /// <summary>Couleurs du thème actif pour l'en-tête et les lignes d'historique.</summary>
    internal readonly struct HistoryRowTheme
    {
        /// <summary>Arrière-plan des surfaces.</summary>
        public Color BgWhite { get; init; }

        /// <summary>Couleur des bordures.</summary>
        public Color BorderLight { get; init; }

        /// <summary>Texte principal.</summary>
        public Color TextDark { get; init; }

        /// <summary>Texte secondaire.</summary>
        public Color TextMuted { get; init; }

        /// <summary>Fond des zones secondaires.</summary>
        public Color Secondary { get; init; }

        /// <summary>Couleur de succès.</summary>
        public Color Green { get; init; }

        /// <summary>Fond des badges de succès.</summary>
        public Color GreenBg { get; init; }

        /// <summary>Couleur d'erreur.</summary>
        public Color Red { get; init; }

        /// <summary>Fond des badges d'erreur.</summary>
        public Color RedBg { get; init; }

        /// <summary>Fond de l'en-tête des colonnes.</summary>
        public Color HeaderBg { get; init; }

        /// <summary>Survol d'une ligne.</summary>
        public Color RowHover { get; init; }
    }

    /// <summary>Callbacks d'action associés à une ligne d'historique.</summary>
    internal sealed class HistoryRowActions
    {
      public Action<ImportRecord> OpenDetail { get; init; }

      /// <summary>Colonne d'action : export CSV des lignes ; null = pas de colonne d'action (vue Exports).</summary>
      public Action<ImportRecord> Export { get; init; }

      public Action<ImportRecord> Delete { get; init; }

      /// <summary>Image en dernière colonne (ex. excel.png) — remplace le chevron ; clic = OpenDetail.</summary>
      public Image TrailingImage { get; init; }

      /// <summary>Si false, OpenDetail n'est déclenché que par l'icône trailing (Excel), pas par le clic ligne.</summary>
      public bool OpenDetailOnRowClick { get; init; } = true;
    }

    /// <summary>
    /// Fabrique l'en-tête et les lignes du tableau d'historique des imports.
    /// </summary>
    internal static class HistoryRowBuilder
    {
        // Polices partagées par toutes les lignes : un contrôle ne libère pas sa police, et l'historique est
        // reconstruit à chaque frappe de la recherche (9 polices par ligne sinon). Ne jamais les libérer.
        private static readonly Font NameFont = UiFonts.SemiBold(9.5F);
        private static readonly Font FileFont = new Font("Consolas", 8F);
        private static readonly Font DateFont = new Font("Segoe UI", 9F);
        private static readonly Font DateAbsFont = new Font("Segoe UI", 8F);
        private static readonly Font MetricFont = UiFonts.SemiBold(9F);
        private static readonly Font TrailingFont = new Font("Segoe MDL2 Assets", 10F);

        /// <summary>
        /// Construit la barre d'en-tête du tableau avec les libellés de colonnes.
        /// </summary>
        /// <param name="theme">Palette de couleurs du thème actif.</param>
        /// <param name="avecAction">Colonne d'action (export CSV des lignes) ; false pour la vue Exports.</param>
        /// <returns>Panneau d'en-tête ancré en haut.</returns>
        public static Panel BuildTableHeader(
          HistoryRowTheme theme,
          bool avecAction = true,
          string primaryHeader = null,
          string trailingHeader = null)
        {
            Panel header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 38,
                BackColor = theme.HeaderBg
            };
            Color border = theme.BorderLight;
            string[] labels = (string[])HistoryTableLayout.Headers.Clone();
            if (!string.IsNullOrWhiteSpace(primaryHeader))
                labels[0] = primaryHeader;
            if (!avecAction)
                labels[HistoryTableLayout.ColonneAction] = "";
            if (trailingHeader != null)
                labels[HistoryTableLayout.ColonneFin] = trailingHeader;

            header.Paint += (s, e) =>
            {
                using Pen pen = new Pen(border, 1);
                e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);

                int[] columnWidths = HistoryTableLayout.ComputeColumnWidths(header.Width, avecAction);
                int x = HistoryTableLayout.PadLeft;
                using Font font = new Font("Segoe UI", 7.5F, FontStyle.Bold);
                using SolidBrush brush = new SolidBrush(theme.TextMuted);
                for (int i = 0; i < labels.Length; i++)
                {
                    // Métriques numériques à droite ; STATUT et le reste à gauche (aligné cellules).
                    bool far = i is >= 2 and <= 5;
                    using StringFormat format = far
                        ? new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center }
                        : new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };
                    e.Graphics.DrawString(
                      labels[i], font, brush,
                      new RectangleF(x, 0, columnWidths[i], header.Height), format);
                    x += columnWidths[i];
                }
            };
            return header;
        }

        /// <summary>
        /// Construit une ligne complète du tableau pour un enregistrement d'import.
        /// </summary>
        /// <param name="rec">Fiche d'import à afficher.</param>
        /// <param name="theme">Palette de couleurs du thème actif.</param>
        /// <param name="actions">Callbacks pour le détail, l'export et la suppression.</param>
        /// <returns>Panneau de ligne prêt à être ajouté au conteneur de liste.</returns>
        public static Panel Create(ImportRecord rec, HistoryRowTheme theme, HistoryRowActions actions)
        {
            bool ok = rec.IsOk;
            bool openOnRow = actions.OpenDetailOnRowClick;
            Color rowBg = theme.BgWhite;
            Color hoverBg = theme.RowHover;
            Panel row = CreateRowPanel(rowBg, theme.BorderLight, openOnRow);

            void WireHover(Control control)
            {
                control.MouseEnter += (s, e) => row.BackColor = hoverBg;
                control.MouseLeave += (s, e) => row.BackColor = rowBg;
            }

            void WireClick(Control control)
            {
                control.Cursor = Cursors.Hand;
                control.Click += (s, e) => actions.OpenDetail(rec);
                WireHover(control);
            }

            row.MouseEnter += (s, e) => row.BackColor = hoverBg;
            row.MouseLeave += (s, e) => row.BackColor = rowBg;
            if (openOnRow)
                row.Click += (s, e) => actions.OpenDetail(rec);

            string glyph = ImportKindResolver.GlyphFor(rec.Import);
            Panel icon = GraphicsHelper.CreateIconBox(glyph, theme.Secondary, theme.TextMuted, 32, 11F, rowBg);
            if (openOnRow)
                WireClick(icon);
            else
                WireHover(icon);
            row.Controls.Add(icon);

            Label name = CreateCellLabel(rec.Import, NameFont, theme.TextDark);
            Label file = CreateCellLabel(rec.Fichier, FileFont, theme.TextMuted);
            Label dateRel = CreateCellLabel(RelativeTimeFormat.Format(rec.Date), DateFont, theme.TextDark);
            Label dateAbs = CreateCellLabel(rec.Date.ToLocalTime().ToString("dd/MM/yyyy HH:mm"), DateAbsFont, theme.TextMuted);
            Label lignes = CreateMetric(rec.Lignes.ToString(), theme.TextDark);
            Label creations = CreateMetric("+" + rec.Creations, theme.Green);
            Label maj = CreateMetric("~" + rec.Maj, theme.TextMuted);
            Label erreurs = CreateMetric(rec.Erreurs.ToString(), rec.Erreurs > 0 ? theme.Red : theme.TextMuted);

            Panel badge = CreateStatusBadge(ok, theme);
            if (openOnRow)
                WireClick(badge);
            else
                WireHover(badge);
            row.Controls.Add(badge);

            // Colonne d'action (export CSV des lignes, glyphe téléchargement) : absente si aucune action n'est fournie.
            Panel exportBtn = null;
            if (actions.Export != null)
            {
                exportBtn = CreateActionButton("\uE896", theme, () => actions.Export(rec));
                row.Controls.Add(exportBtn);
            }

            Panel deleteBtn = CreateActionButton("\uE74D", theme, () => actions.Delete(rec), theme.Red, Color.White);
            row.Controls.Add(deleteBtn);

            // Image : bouton qui a son propre clic (détail), seul le survol est branché ; chevron : clic de ligne.
            Control trailing = CreateTrailing(rec, theme, actions);
            if (actions.TrailingImage != null)
                WireHover(trailing);
            else
                WireClick(trailing);
            row.Controls.Add(trailing);

            foreach (Control control in new Control[] { name, file, dateRel, dateAbs, lignes, creations, maj, erreurs })
            {
                if (openOnRow)
                    WireClick(control);
                else
                    WireHover(control);
                row.Controls.Add(control);
            }

            row.Resize += (s, e) => LayoutRow(row, icon, name, file, dateRel, dateAbs, lignes, creations, maj, erreurs, badge, exportBtn, deleteBtn, trailing);
            row.HandleCreated += (s, e) => LayoutRow(row, icon, name, file, dateRel, dateAbs, lignes, creations, maj, erreurs, badge, exportBtn, deleteBtn, trailing);
            return row;
        }

        /// <summary>Panneau de la ligne avec sa bordure basse ; curseur main si un clic sur la ligne ouvre le détail.</summary>
        private static Panel CreateRowPanel(Color rowBg, Color border, bool openOnRow)
        {
            Panel row = new Panel
            {
                Height = 60,
                BackColor = rowBg,
                Cursor = openOnRow ? Cursors.Hand : Cursors.Default
            };
            row.Paint += (s, e) =>
            {
                using Pen pen = new Pen(border, 1);
                e.Graphics.DrawLine(pen, 0, row.Height - 1, row.Width, row.Height - 1);
            };
            return row;
        }

        /// <summary>Libellé de texte d'une cellule (nom, fichier, dates), tronqué par des points de suspension.</summary>
        private static Label CreateCellLabel(string text, Font font, Color color) =>
            new Label
            {
                Text = text,
                Font = font,
                ForeColor = color,
                AutoEllipsis = true,
                BackColor = Color.Transparent
            };

        /// <summary>Badge de statut arrondi : « Réussi » sur fond vert ou « En erreur » sur fond rouge.</summary>
        private static Panel CreateStatusBadge(bool ok, HistoryRowTheme theme)
        {
            Panel badge = new Panel { Size = new Size(78, 24), BackColor = Color.Transparent };
            badge.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle bounds = badge.ClientRectangle;
                bounds.Inflate(-1, -1);
                using GraphicsPath path = GraphicsHelper.CreateRoundedPath(bounds, 12);
                using SolidBrush fill = new SolidBrush(ok ? theme.GreenBg : theme.RedBg);
                e.Graphics.FillPath(fill, path);
                using Font glyphFont = new Font("Segoe MDL2 Assets", 8F);
                using Font labelFont = UiFonts.SemiBold(8F);
                using SolidBrush textBrush = new SolidBrush(ok ? theme.Green : theme.Red);
                e.Graphics.DrawString(ok ? "\uE73E" : "\uE7BA", glyphFont, textBrush, 8, 4);
                e.Graphics.DrawString(ok ? "Réussi" : "En erreur", labelFont, textBrush, 24, 5);
            };
            return badge;
        }

        /// <summary>Dernière colonne : bouton image qui ouvre le détail (ex. Excel) si fourni, sinon chevron.</summary>
        private static Control CreateTrailing(ImportRecord rec, HistoryRowTheme theme, HistoryRowActions actions)
        {
            if (actions.TrailingImage != null)
                return CreateImageActionButton(actions.TrailingImage, theme, () => actions.OpenDetail(rec));
            return new Label
            {
                Text = "\uE76C",
                Font = TrailingFont,
                ForeColor = theme.TextMuted,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.Transparent
            };
        }

        private static Label CreateMetric(string text, Color color) =>
            new Label
            {
                Text = text,
                Font = MetricFont,
                ForeColor = color,
                TextAlign = ContentAlignment.MiddleRight,
                BackColor = Color.Transparent
            };

        private static Panel CreateActionButton(string glyph, HistoryRowTheme theme, Action onClick,
            Color? hoverBackground = null, Color? hoverForeground = null)
        {
            Color hoverBg = hoverBackground ?? theme.Secondary;
            Panel button = new Panel { Size = new Size(32, 32), Cursor = Cursors.Hand, BackColor = Color.Transparent };
            button.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle bounds = button.ClientRectangle;
                bounds.Inflate(-2, -2);
                bool hover = bounds.Contains(button.PointToClient(Cursor.Position));
                if (hover)
                {
                    using GraphicsPath path = GraphicsHelper.CreateRoundedPath(bounds, 6);
                    using SolidBrush fill = new SolidBrush(hoverBg);
                    e.Graphics.FillPath(fill, path);
                }

                Color foreground = hover && hoverForeground.HasValue ? hoverForeground.Value : theme.TextMuted;
                using Font glyphFont = new Font("Segoe MDL2 Assets", 10F);
                using SolidBrush textBrush = new SolidBrush(foreground);
                using StringFormat format = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                e.Graphics.DrawString(glyph, glyphFont, textBrush, bounds, format);
            };
            button.MouseEnter += (s, e) => button.Invalidate();
            button.MouseLeave += (s, e) => button.Invalidate();
            button.Click += (s, e) => onClick();
            return button;
        }

        private static Panel CreateImageActionButton(Image image, HistoryRowTheme theme, Action onClick)
        {
            Panel button = new Panel { Size = new Size(32, 32), Cursor = Cursors.Hand, BackColor = Color.Transparent };
            button.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                Rectangle bounds = button.ClientRectangle;
                bounds.Inflate(-2, -2);
                bool hover = bounds.Contains(button.PointToClient(Cursor.Position));
                if (hover)
                {
                    using GraphicsPath path = GraphicsHelper.CreateRoundedPath(bounds, 6);
                    using SolidBrush fill = new SolidBrush(theme.Secondary);
                    e.Graphics.FillPath(fill, path);
                }

                if (image != null)
                {
                    int size = 18;
                    var dest = new Rectangle(
                      bounds.X + (bounds.Width - size) / 2,
                      bounds.Y + (bounds.Height - size) / 2,
                      size, size);
                    e.Graphics.DrawImage(image, dest);
                }
            };
            button.MouseEnter += (s, e) => button.Invalidate();
            button.MouseLeave += (s, e) => button.Invalidate();
            button.Click += (s, e) => onClick();
            return button;
        }

        private static void LayoutRow(Panel row, Panel icon, Label name, Label file, Label dateRel, Label dateAbs,
            Label lignes, Label creations, Label maj, Label erreurs, Panel badge, Panel exportBtn, Panel deleteBtn, Control trailing)
        {
            int[] columnWidths = HistoryTableLayout.ComputeColumnWidths(row.Width, exportBtn != null);
            int x = HistoryTableLayout.PadLeft;

            icon.SetBounds(x + 4, 14, 32, 32);
            name.SetBounds(x + 44, 12, Math.Max(40, columnWidths[0] - 52), 18);
            file.SetBounds(x + 44, 32, Math.Max(40, columnWidths[0] - 52), 16);
            x += columnWidths[0];

            dateRel.SetBounds(x + 4, 14, Math.Max(20, columnWidths[1] - 8), 18);
            dateAbs.SetBounds(x + 4, 32, Math.Max(20, columnWidths[1] - 8), 16);
            x += columnWidths[1];

            lignes.SetBounds(x, 18, Math.Max(20, columnWidths[2] - 8), 24);
            x += columnWidths[2];
            creations.SetBounds(x, 18, Math.Max(20, columnWidths[3] - 8), 24);
            x += columnWidths[3];
            maj.SetBounds(x, 18, Math.Max(20, columnWidths[4] - 8), 24);
            x += columnWidths[4];
            erreurs.SetBounds(x, 18, Math.Max(20, columnWidths[5] - 8), 24);
            x += columnWidths[5];

            // STATUT : même ancrage gauche que l'en-tête Near
            int badgeW = Math.Min(78, Math.Max(56, columnWidths[6] - 8));
            badge.SetBounds(x + 4, 18, badgeW, 24);
            x += columnWidths[6];

            exportBtn?.SetBounds(x + Math.Max(0, (columnWidths[7] - 32) / 2), 14, 32, 32);
            x += columnWidths[7];
            deleteBtn.SetBounds(x + Math.Max(0, (columnWidths[8] - 32) / 2), 14, 32, 32);
            x += columnWidths[8];
            if (trailing is Panel)
                trailing.SetBounds(x + Math.Max(0, (columnWidths[9] - 32) / 2), 14, 32, 32);
            else
                trailing.SetBounds(x, 18, columnWidths[9], 24);
        }
    }
}
