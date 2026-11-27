/*
 * ErrorDetailForm.cs — Dialogue de détail des erreurs d'import.
 *
 * Rôle : afficher une ou plusieurs raisons d'erreur de façon lisible.
 * Utilité : ouvert depuis RunDrawer (clic ligne ou bouton « Détail erreurs »).
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace FlorenceDore.Connecteur.App.UI
{
    /// <summary>Fenêtre modale de consultation des erreurs d'import.</summary>
    internal sealed class ErrorDetailForm : Form
    {
        public ErrorDetailForm(
            string title,
            IEnumerable<string> messages,
            Color bg,
            Color bgCard,
            Color text,
            Color primary)
        {
            var list = messages?.Where(m => !string.IsNullOrWhiteSpace(m)).ToList()
                       ?? new List<string>();

            Text = title ?? "Détail des erreurs";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            BackColor = bg;
            ForeColor = text;
            ClientSize = new Size(560, Math.Min(460, 130 + list.Count * 44));
            MinimumSize = new Size(440, 240);

            Label heading = new Label
            {
                Text = title ?? "Détail des erreurs",
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                ForeColor = text,
                AutoSize = false,
                Location = new Point(20, 16),
                Size = new Size(ClientSize.Width - 40, 28),
                BackColor = bg
            };
            Controls.Add(heading);

            TextBox body = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                TabStop = false,
                ShortcutsEnabled = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = bgCard,
                ForeColor = text,
                Font = new Font("Segoe UI", 9.5F),
                Location = new Point(20, 52),
                Size = new Size(ClientSize.Width - 40, ClientSize.Height - 108),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                Text = list.Count == 0
                    ? "Aucune erreur détaillée disponible."
                    : string.Join(Environment.NewLine + Environment.NewLine, list)
            };
            body.GotFocus += (s, e) => ClearTextSelection(body);
            Controls.Add(body);

            Button closeBtn = new Button
            {
                Text = "Fermer",
                DialogResult = DialogResult.OK,
                FlatStyle = FlatStyle.Flat,
                BackColor = primary,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Size = new Size(100, 32),
                Location = new Point(ClientSize.Width - 120, ClientSize.Height - 48),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right
            };
            closeBtn.FlatAppearance.BorderSize = 0;
            Controls.Add(closeBtn);
            AcceptButton = closeBtn;

            Shown += (s, e) =>
            {
                ClearTextSelection(body);
                ActiveControl = closeBtn;
            };
        }

        private static void ClearTextSelection(TextBox textBox)
        {
            if (textBox == null || textBox.TextLength == 0)
                return;
            textBox.SelectionStart = textBox.TextLength;
            textBox.SelectionLength = 0;
        }
    }
}
