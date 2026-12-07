/*
 * ---------------------------------------------------------------------------
 * Fichier : UI/RunDrawer.Erreurs.cs (partial)
 * Rôle : Erreurs d'un traitement dans le détail d'une exécution.
 * Responsabilité : Fenêtre « Détail des erreurs », panneau des colonnes manquantes ou inconnues
 *   (onglet rejeté, aucune ligne traitée) et messages d'erreur bloquante.
 * Interactions : RunDrawer (noyau), ImportErrorFormatter, ColumnValidationResult, ErrorDetailForm.
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using FlorenceDore.Connecteur.App.Models;

namespace FlorenceDore.Connecteur.App.UI
{
    public partial class RunDrawer
    {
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

        private Panel BuildColumnValidationPanel()
        {
            Color amber = _palette.Warning;
            int contentW = Math.Max(280, (_drawer?.Width ?? 480) - PadX * 2);

            Panel scroll = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = _bg,
                AutoScroll = true,
                Padding = new Padding(PadX, 16, PadX, 24)
            };

            int y = 16;

            // Bandeau d'alerte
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

            // Pastille du fichier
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

            // Panneau vide en bas : garantit la hauteur de défilement après le dernier bloc.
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
            Color pillBg = Color.FromArgb(_dark ? 70 : 30, tone);
            Color pillFg = danger ? tone : _palette.WarningText;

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
    }
}
