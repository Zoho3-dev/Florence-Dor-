/*
 * ImportCardFactory.cs — Fabrique des cartes d'import sur la page d'accueil.
 *
 * Rôle : assembler visuellement une carte d'import complète (icône, textes, badge, bouton).
 * Responsabilité : créer et mettre à jour les composants d'une carte selon le thème et l'état d'exécution.
 * Utilité : factoriser la construction des cartes d'import (un onglet Flowork par carte, plus l'import complet).
 * Interactions : Card, FlatButton, ImportCardState, GraphicsHelper, UiFonts ; consommée par la vue principale.
 */
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FlorenceDore.Connecteur.App.UI
{
    /// <summary>Palette de couleurs pour le rendu d'une carte d'import.</summary>
    internal readonly struct ImportCardTheme
    {
        /// <summary>Arrière-plan de la carte.</summary>
        public Color BgWhite { get; init; }

        /// <summary>Couleur de bordure.</summary>
        public Color BorderLight { get; init; }

        /// <summary>Texte principal.</summary>
        public Color TextDark { get; init; }

        /// <summary>Texte secondaire.</summary>
        public Color TextMuted { get; init; }

        /// <summary>Couleur d'action principale.</summary>
        public Color Primary { get; init; }

        /// <summary>Survol de l'action principale.</summary>
        public Color PrimaryHover { get; init; }

        /// <summary>Action principale désactivée.</summary>
        public Color PrimaryDisabled { get; init; }

        /// <summary>Couleur de succès.</summary>
        public Color Green { get; init; }

        /// <summary>Fond des badges de succès.</summary>
        public Color GreenBg { get; init; }

        /// <summary>Fond des zones secondaires.</summary>
        public Color Secondary { get; init; }
    }

    /// <summary>Paramètres d'identité visuelle et textuelle d'une carte d'import.</summary>
    internal sealed class ImportCardRequest
    {
        /// <summary>Glyphe Segoe MDL2 de l'icône.</summary>
        public string Glyph { get; init; }

        /// <summary>Titre affiché en tête de carte.</summary>
        public string Title { get; init; }

        /// <summary>Description courte sous le titre.</summary>
        public string Description { get; init; }

        /// <summary>Nom du fichier source attendu.</summary>
        public string FileName { get; init; }

        /// <summary>Couleur d'accent du bandeau supérieur.</summary>
        public Color AccentColor { get; init; }

        /// <summary>Couleur de fond de la boîte d'icône.</summary>
        public Color IconBackground { get; init; }

        /// <summary>Couleur du glyphe d'icône.</summary>
        public Color IconForeground { get; init; }

        /// <summary>Fond de la carte ; null = fond blanc du thème. Sert à mettre en avant l'import complet.</summary>
        public Color? CardBackground { get; init; }

        /// <summary>Bordure de la carte ; null = bordure du thème.</summary>
        public Color? CardBorder { get; init; }
    }

    /// <summary>
    /// Fabrique les cartes d'import et gère l'affichage du badge d'état d'exécution.
    /// </summary>
    internal static class ImportCardFactory
    {
        /// <summary>
        /// Calcule la couleur de fond de l'icône à partir de la couleur d'accent et du thème.
        /// </summary>
        /// <param name="accent">Couleur d'accent de la carte.</param>
        /// <param name="dark">Indique si le thème sombre est actif.</param>
        /// <returns>Couleur de fond atténuée pour la boîte d'icône.</returns>
        public static Color IconBackground(Color accent, bool dark) =>
            dark
                ? Color.FromArgb(Math.Min(255, accent.R / 4 + 28), Math.Min(255, accent.G / 4 + 28), Math.Min(255, accent.B / 4 + 36))
                : Color.FromArgb(Math.Min(255, accent.R / 6 + 220), Math.Min(255, accent.G / 6 + 220), Math.Min(255, accent.B / 6 + 230));

        /// <summary>
        /// Construit une carte d'import complète avec bouton de lancement, badge et libellé de dernier run.
        /// </summary>
        /// <param name="request">Paramètres d'identité de la carte.</param>
        /// <param name="theme">Palette de couleurs du thème actif.</param>
        /// <param name="button">Bouton « Lancer l'import » créé.</param>
        /// <param name="statusBadge">Badge d'état (Prêt / En cours / Importé).</param>
        /// <param name="lastRunLabel">Libellé de la date du dernier lancement.</param>
        /// <returns>Carte assemblée prête à être ajoutée au conteneur.</returns>
        public static Card Create(ImportCardRequest request, ImportCardTheme theme,
            out FlatButton button, out Panel statusBadge, out Label lastRunLabel)
        {
            Color fond = request.CardBackground ?? theme.BgWhite;
            Card card = new Card
            {
                BackColor = fond,
                BorderColor = request.CardBorder ?? theme.BorderLight,
                Radius = 12,
                AccentColor = request.AccentColor,
                AccentStripHeight = 3
            };

            statusBadge = CreateStatusBadge(theme);
            statusBadge.Visible = false;
            card.Controls.Add(statusBadge);

            Panel iconBox = GraphicsHelper.CreateIconBox(
                request.Glyph, request.IconBackground, request.IconForeground, 36, 12F, fond);
            iconBox.Location = new Point(20, 20);
            card.Controls.Add(iconBox);

            Label titleLbl = new Label
            {
                Text = request.Title,
                Font = UiFonts.SemiBold(11F),
                ForeColor = theme.TextDark,
                AutoSize = false,
                BackColor = fond,
                Location = new Point(64, 18)
            };
            card.Controls.Add(titleLbl);

            Label descLbl = new Label
            {
                Text = request.Description,
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = theme.TextMuted,
                AutoSize = false,
                BackColor = fond,
                Location = new Point(64, 40)
            };
            card.Controls.Add(descLbl);

            Label fileLbl = new Label
            {
                Text = request.FileName,
                Font = new Font("Consolas", 8F),
                ForeColor = theme.TextMuted,
                AutoSize = false,
                BackColor = fond,
                Location = new Point(20, 118)
            };
            card.Controls.Add(fileLbl);

            lastRunLabel = new Label
            {
                Text = "Jamais lancé",
                Font = new Font("Segoe UI", 8F),
                ForeColor = theme.TextMuted,
                AutoSize = true,
                BackColor = fond,
                Location = new Point(20, 140)
            };
            card.Controls.Add(lastRunLabel);

            button = new FlatButton
            {
                Fill = theme.Primary,
                FillHover = theme.PrimaryHover,
                FillDisabled = theme.PrimaryDisabled,
                TextColor = Color.White,
                ArrowRight = true,
                Text = "Lancer l'import",
                Radius = 6
            };
            card.Controls.Add(button);

            FlatButton btnRef = button;
            Label lastRunRef = lastRunLabel;
            // Disposition verticale (03/12/2026, 4 cartes par ligne) : icône et dernière exécution en haut, puis titre
            // et description sur toute la largeur, nom de l'onglet, bouton. Textes trop longs coupés par « … ».
            titleLbl.AutoEllipsis = true;
            descLbl.AutoEllipsis = true;
            fileLbl.AutoEllipsis = true;
            void Disposer()
            {
                int w = card.Width;
                int h = card.Height;
                int largeur = Math.Max(w - 40, 10);
                lastRunRef.Location = new Point(w - lastRunRef.Width - 20, 20 + (36 - lastRunRef.Height) / 2);
                titleLbl.SetBounds(20, 66, largeur, 24);
                descLbl.SetBounds(20, 92, largeur, Math.Max(h - 84 - 92, 16));
                fileLbl.SetBounds(20, h - 80, largeur, 16);
                btnRef.SetBounds(20, h - 54, largeur, 38);
            }
            card.SizeChanged += (s, e) => Disposer();
            lastRunRef.SizeChanged += (s, e) => Disposer();

            return card;
        }

        /// <summary>
        /// Met à jour l'état visuel du badge (Prêt, En cours, Importé) et force son redessin.
        /// </summary>
        /// <param name="badge">Panneau du badge à mettre à jour.</param>
        /// <param name="state">Nouvel état d'exécution.</param>
        public static void UpdateBadge(Panel badge, ImportCardState state)
        {
            if (badge == null) return;
            badge.Tag = state;
            badge.Invalidate();
        }

        private static Panel CreateStatusBadge(ImportCardTheme theme)
        {
            Panel badge = new Panel
            {
                Size = new Size(96, 26),
                BackColor = Color.Transparent,
                Tag = ImportCardState.Ready
            };
            badge.Paint += (s, e) => PaintStatusBadge(badge, e.Graphics, theme);
            return badge;
        }

        private static void PaintStatusBadge(Panel badge, Graphics graphics, ImportCardTheme theme)
        {
            ImportCardState state = badge.Tag is ImportCardState s ? s : ImportCardState.Ready;

            Color bg, fg;
            string text;
            string glyph = null;
            switch (state)
            {
                case ImportCardState.Running:
                    bg = Color.FromArgb(38, theme.Primary);
                    fg = theme.Primary;
                    text = "En cours";
                    glyph = "\uE895";
                    break;
                case ImportCardState.Done:
                    bg = theme.GreenBg;
                    fg = theme.Green;
                    text = "Importé";
                    glyph = "\uE73E";
                    break;
                default:
                    bg = theme.Secondary;
                    fg = theme.TextMuted;
                    text = "Prêt";
                    break;
            }

            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = badge.ClientRectangle;
            r.Inflate(-1, -1);
            using GraphicsPath path = GraphicsHelper.CreateRoundedPath(r, 13);
            using SolidBrush fill = new SolidBrush(bg);
            graphics.FillPath(fill, path);

            float x = 10;
            if (state == ImportCardState.Ready)
            {
                using SolidBrush dot = new SolidBrush(theme.Green);
                graphics.FillEllipse(dot, 10, 10, 6, 6);
                x = 22;
            }
            else if (!string.IsNullOrEmpty(glyph))
            {
                using Font glyphFont = new Font("Segoe MDL2 Assets", 8.5F);
                using SolidBrush textBrush = new SolidBrush(fg);
                graphics.DrawString(glyph, glyphFont, textBrush, 8, 5);
                x = 24;
            }

            using Font labelFont = UiFonts.SemiBold(8.5F);
            using SolidBrush labelBrush = new SolidBrush(fg);
            graphics.DrawString(text, labelFont, labelBrush, x, 5);
        }
    }
}
