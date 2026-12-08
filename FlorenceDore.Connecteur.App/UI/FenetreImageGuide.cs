/*
 * ---------------------------------------------------------------------------
 * Fichier : UI/FenetreImageGuide.cs
 * Rôle : Fenêtre d'une capture du guide affichée à 100 % (clic sur une image de la vue Guide).
 * Responsabilité : Montrer l'image en taille réelle, avec défilement si elle dépasse l'écran ; se fermer avec
 *   Échap ou la croix.
 * Utilité : Lire le détail d'une capture réduite à la largeur de la page.
 * Interactions : MainForm.Guide (ouverture, cache des images : la fenêtre ne libère pas l'image), ThemeGuide.
 * ---------------------------------------------------------------------------
 */
using System;
using System.Drawing;
using System.Windows.Forms;

namespace FlorenceDore.Connecteur.App.UI
{
    internal sealed class FenetreImageGuide : Form
    {
        private const int Marge = 12;

        private readonly Image _image;

        public FenetreImageGuide(Image image, string legende, ThemeGuide theme)
        {
            _image = image;
            Text = legende;
            FormBorderStyle = FormBorderStyle.Sizable;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            ShowIcon = false;
            ShowInTaskbar = false;
            KeyPreview = true;
            BackColor = theme.Fond;
            MinimumSize = new Size(360, 240);

            var defilement = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                AutoScrollMargin = new Size(Marge, Marge),
                BackColor = theme.Fond
            };
            // La PictureBox ne libère pas son image : elle reste dans le cache de la vue Guide.
            var vue = new PictureBox
            {
                Image = image,
                SizeMode = PictureBoxSizeMode.AutoSize,
                Location = new Point(Marge, Marge),
                BorderStyle = BorderStyle.FixedSingle,
                AccessibleName = legende
            };
            defilement.Controls.Add(vue);
            Controls.Add(defilement);
        }

        /// <summary>Taille ajustée à l'image, sans dépasser 90 % de la zone de travail de l'écran de la fenêtre principale.</summary>
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Rectangle ecran = Screen.FromControl(Owner ?? (Control)this).WorkingArea;
            int largeur = _image.Width + 2 * Marge + 2 + SystemInformation.VerticalScrollBarWidth;
            int hauteur = _image.Height + 2 * Marge + 2 + SystemInformation.HorizontalScrollBarHeight;
            ClientSize = new Size(Math.Min(largeur, ecran.Width * 9 / 10), Math.Min(hauteur, ecran.Height * 9 / 10));
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
