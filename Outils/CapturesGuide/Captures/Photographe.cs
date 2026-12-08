/*
 * ---------------------------------------------------------------------------
 * Fichier : Captures/Photographe.cs
 * Rôle : Production d'une capture : image de la fenêtre, recadrage et repères numérotés.
 * Responsabilité : Dessiner la zone cliente d'une fenêtre de l'application (sans la barre de titre Windows), y
 *   reporter à leur position réelle les menus déroulants ouverts, recadrer, puis dessiner les pastilles numérotées
 *   aux positions calculées depuis les contrôles. Refuser une capture vide ou un repère hors du cadre.
 * Utilité : Les captures montrent l'interface réelle ; les repères suivent la mise en page en cas d'évolution.
 * Interactions : Scenario (prises), Capture (résultat), Pilote (positions).
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

namespace FlorenceDore.Connecteur.Outils.CapturesGuide
{
    /// <summary>
    /// Préparation d'une capture : fenêtre photographiée, cadre facultatif, menus déroulants à reporter, repères.
    /// Les positions sont exprimées dans la zone cliente de la fenêtre ; les aides de placement partent du
    /// rectangle réel des contrôles.
    /// </summary>
    internal sealed class Prise
    {
        private readonly List<(string Legende, Point Centre)> _reperes = new();
        private readonly List<ToolStripDropDown> _superpositions = new();
        private Rectangle? _cadre;

        public Prise(Form fenetre) => Fenetre = fenetre;

        public Form Fenetre { get; }

        public Prise Repere(string legende, Point centre)
        {
            _reperes.Add((legende, centre));
            return this;
        }

        /// <summary>Recadre sur la zone (coordonnées clientes de la fenêtre), agrandie de la marge.</summary>
        public Prise Cadre(Rectangle zone, int marge = 12)
        {
            zone.Inflate(marge, marge);
            _cadre = zone;
            return this;
        }

        /// <summary>Reporte sur la capture un menu déroulant ouvert (fenêtre à part, à sa position réelle).</summary>
        public Prise Superposer(ToolStripDropDown menu)
        {
            if (menu == null || !menu.Visible)
                throw new EchecOutil("Menu déroulant attendu mais fermé.");
            _superpositions.Add(menu);
            return this;
        }

        public Capture Prendre(string nom, string description) =>
            Photographe.Produire(nom, description, Fenetre, _cadre, _reperes, _superpositions);

        // ─── Aides de placement des pastilles ─────────────────────────────────

        public Rectangle Zone(Control c)
        {
            if (!c.Visible || c.Width <= 0 || c.Height <= 0)
                throw new EchecOutil("Contrôle invisible pour un repère : " + c.GetType().Name + " « " + c.Text + " ».");
            return Pilote.Zone(c, Fenetre);
        }

        /// <summary>Zone d'un rectangle exprimé dans les coordonnées clientes d'un contrôle (partie dessinée).</summary>
        public Rectangle Zone(Control c, Rectangle partie)
        {
            Rectangle z = Zone(c);
            return new Rectangle(z.X + partie.X, z.Y + partie.Y, partie.Width, partie.Height);
        }

        public static Point Droite(Rectangle z, int ecart = 16) => new Point(z.Right + ecart, z.Top + z.Height / 2);
        public static Point Gauche(Rectangle z, int ecart = 16) => new Point(z.Left - ecart, z.Top + z.Height / 2);
        public static Point Dessous(Rectangle z, int ecart = 14) => new Point(z.Left + z.Width / 2, z.Bottom + ecart);

        /// <summary>Sur le coin haut droit (la pastille chevauche le coin, sans cacher le libellé).</summary>
        public static Point Coin(Rectangle z, int dx = 4, int dy = 0) => new Point(z.Right - dx, z.Top + dy);

        /// <summary>À l'intérieur, près du coin haut droit.</summary>
        public static Point DansCoin(Rectangle z, int marge = 18) => new Point(z.Right - marge, z.Top + marge);

        public Point Droite(Control c, int ecart = 16) => Droite(Zone(c), ecart);
        public Point Gauche(Control c, int ecart = 16) => Gauche(Zone(c), ecart);
        public Point Dessous(Control c, int ecart = 14) => Dessous(Zone(c), ecart);

        /// <summary>Juste après le texte d'un libellé aligné à gauche (sur sa première ligne).</summary>
        public Point ApresTexte(Control c, int ecart = 20) => ApresTexte(Zone(c), c.Text, c.Font, ecart);

        /// <summary>Juste avant le texte d'un libellé aligné à droite.</summary>
        public Point AvantTexte(Control c, int ecart = 20)
        {
            Rectangle z = Zone(c);
            int largeur = Math.Min(LargeurTexte(c.Text, c.Font), z.Width);
            return new Point(z.Right - largeur - ecart, z.Top + z.Height / 2);
        }

        /// <summary>
        /// Juste après le texte (première ligne). Un libellé d'une ligne tronqué par des points de suspension occupe
        /// toute sa zone : la pastille se pose alors sur les points de suspension, sans déborder sur la colonne voisine.
        /// </summary>
        public static Point ApresTexte(Rectangle z, string texte, Font police, int ecart = 20)
        {
            int largeur = LargeurTexte(texte, police);
            int hauteurLigne = police.Height;
            bool uneLigne = z.Height <= hauteurLigne * 3 / 2;
            int y = uneLigne ? z.Top + z.Height / 2 : z.Top + hauteurLigne / 2 + 1;
            if (uneLigne && largeur > z.Width)
                return new Point(z.Right - 6, y);
            return new Point(z.Left + Math.Min(largeur, z.Width) + ecart, y);
        }

        public static int LargeurTexte(string texte, Font police)
        {
            string premiere = (texte ?? "").Split('\n')[0];
            return TextRenderer.MeasureText(premiere, police, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
        }
    }

    internal static class Photographe
    {
        /// <summary>Couleur de la marque (pastilles des repères).</summary>
        private static readonly Color Marque = Color.FromArgb(206, 1, 95);

        private const int RayonPastille = 14;

        public static Capture Produire(string nom, string description, Form fenetre, Rectangle? cadre,
                                       IReadOnlyList<(string Legende, Point Centre)> reperes, IEnumerable<ToolStripDropDown> superpositions)
        {
            // Les boutons dessinés lisent la position du pointeur pour leur survol : elle doit être hors de la capture.
            Point curseur = Cursor.Position;
            if (fenetre.Bounds.Contains(curseur) || superpositions.Any(m => m.Bounds.Contains(curseur)))
                throw new EchecOutil(nom + " : le pointeur de la souris est lu dans la fenêtre capturée (" + curseur
                    + ") ; un effet de survol fausserait la capture.");

            Bitmap image = ZoneCliente(fenetre);
            try
            {
                foreach (ToolStripDropDown menu in superpositions)
                    Superposer(image, fenetre, menu);

                Rectangle complete = new Rectangle(Point.Empty, image.Size);
                Rectangle zone = cadre.HasValue ? Rectangle.Intersect(cadre.Value, complete) : complete;
                if (zone.Width < 80 || zone.Height < 60)
                    throw new EchecOutil(nom + " : cadre vide ou hors de la fenêtre (" + cadre + ").");

                Bitmap finale = image.Clone(zone, PixelFormat.Format32bppArgb);
                VerifierContenu(finale, nom);

                var liste = new List<Repere>();
                using (Graphics g = Graphics.FromImage(finale))
                {
                    for (int i = 0; i < reperes.Count; i++)
                    {
                        Point c = new Point(reperes[i].Centre.X - zone.X, reperes[i].Centre.Y - zone.Y);
                        if (c.X < 0 || c.Y < 0 || c.X > finale.Width || c.Y > finale.Height)
                            throw new EchecOutil(nom + " : repère " + (i + 1) + " (« " + reperes[i].Legende + " ») hors du cadre.");
                        c = new Point(Math.Clamp(c.X, RayonPastille + 1, finale.Width - RayonPastille - 1),
                                      Math.Clamp(c.Y, RayonPastille + 1, finale.Height - RayonPastille - 1));
                        DessinerPastille(g, c, i + 1);
                        liste.Add(new Repere(i + 1, reperes[i].Legende, c));
                    }
                }
                return new Capture(nom, description, finale, liste);
            }
            finally
            {
                image.Dispose();
            }
        }

        /// <summary>Zone cliente de la fenêtre, dessinée par la fenêtre elle-même (aucune copie d'écran).</summary>
        public static Bitmap ZoneCliente(Form fenetre)
        {
            Point origine = fenetre.PointToScreen(Point.Empty);
            int dx = origine.X - fenetre.Left;
            int dy = origine.Y - fenetre.Top;
            Size client = fenetre.ClientSize;

            using var complete = new Bitmap(fenetre.Width, fenetre.Height, PixelFormat.Format32bppArgb);
            fenetre.DrawToBitmap(complete, new Rectangle(0, 0, fenetre.Width, fenetre.Height));

            var image = new Bitmap(client.Width, client.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(image))
            {
                g.DrawImage(complete, new Rectangle(Point.Empty, client), new Rectangle(dx, dy, client.Width, client.Height), GraphicsUnit.Pixel);
                RedessinerFlottants(g, fenetre, fenetre);
                DessinerTextesIndicatifs(g, fenetre, fenetre);
            }
            return image;
        }

        /// <summary>
        /// DrawToBitmap n'affiche pas le texte indicatif (PlaceholderText) d'une zone de saisie vide : la zone le dessine
        /// elle-même à l'écran. Il est donc dessiné ici comme le fait TextBox : gris système, en haut à gauche, coupé par
        /// des points de suspension, et seulement si la zone est vide et n'a pas le focus.
        /// </summary>
        private static void DessinerTextesIndicatifs(Graphics g, Form fenetre, Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                if (!c.Visible || c.Width == 0 || c.Height == 0)
                    continue;
                if (c is TextBox zone && zone.TextLength == 0 && !zone.Focused && !string.IsNullOrEmpty(zone.PlaceholderText))
                {
                    Rectangle client = new Rectangle(fenetre.PointToClient(zone.PointToScreen(Point.Empty)), zone.ClientSize);
                    Rectangle visible = client;
                    for (Control conteneur = zone.Parent; conteneur != null && conteneur != fenetre; conteneur = conteneur.Parent)
                        visible.Intersect(new Rectangle(fenetre.PointToClient(conteneur.PointToScreen(Point.Empty)), conteneur.ClientSize));
                    if (visible.IsEmpty)
                        continue;
                    // Même rendu que TextBox : décalé d'un pixel vers le bas, et d'un vers la droite pour un texte aligné à gauche.
                    TextFormatFlags alignement = zone.TextAlign switch
                    {
                        HorizontalAlignment.Center => TextFormatFlags.HorizontalCenter,
                        HorizontalAlignment.Right => TextFormatFlags.Right,
                        _ => TextFormatFlags.Left
                    };
                    // Texte GDI dessiné sur une vignette opaque du fond de la zone : sur une image à canal alpha, il serait
                    // rendu trop foncé et empâté.
                    using (var vignette = new Bitmap(client.Width, client.Height, PixelFormat.Format24bppRgb))
                    {
                        using (Graphics gv = Graphics.FromImage(vignette))
                        {
                            gv.Clear(zone.BackColor);
                            Rectangle texte = new Rectangle(zone.TextAlign == HorizontalAlignment.Left ? 1 : 0, 1, client.Width, client.Height);
                            TextRenderer.DrawText(gv, zone.PlaceholderText, zone.Font, texte, SystemColors.GrayText, zone.BackColor,
                                TextFormatFlags.NoPadding | TextFormatFlags.Top | TextFormatFlags.EndEllipsis | alignement);
                        }
                        GraphicsState etat = g.Save();
                        g.SetClip(visible);
                        g.DrawImageUnscaled(vignette, client.Location);
                        g.Restore(etat);
                    }
                }
                DessinerTextesIndicatifs(g, fenetre, c);
            }
        }

        /// <summary>
        /// DrawToBitmap peint les contrôles frères dans l'ordre inverse de l'écran : un contrôle posé par-dessus un autre
        /// (bouton flottant, sans ancrage) se retrouve caché. Il est donc redessiné ici au premier plan, comme à l'écran,
        /// découpé par sa forme (Region) et par la partie visible de ses conteneurs.
        /// </summary>
        private static void RedessinerFlottants(Graphics g, Form fenetre, Control parent)
        {
            List<Control> enfants = parent.Controls.Cast<Control>().Where(c => c.Visible && c.Width > 0 && c.Height > 0).ToList();
            bool Flottant(int i) => enfants[i].Dock == DockStyle.None
                && enfants.Skip(i + 1).Any(s => s.Bounds.IntersectsWith(enfants[i].Bounds));

            for (int i = 0; i < enfants.Count; i++)
                if (!Flottant(i))
                    RedessinerFlottants(g, fenetre, enfants[i]);

            // Indice 0 = premier plan : on peint du fond vers l'avant, puis le contenu de chaque contrôle redessiné.
            for (int i = enfants.Count - 1; i >= 0; i--)
            {
                if (!Flottant(i))
                    continue;
                Control c = enfants[i];

                using var dessin = new Bitmap(c.Width, c.Height, PixelFormat.Format32bppArgb);
                c.DrawToBitmap(dessin, new Rectangle(0, 0, c.Width, c.Height));
                Point position = fenetre.PointToClient(parent.PointToScreen(c.Location));

                Rectangle visible = new Rectangle(position, c.Size);
                for (Control conteneur = parent; conteneur != null && conteneur != fenetre; conteneur = conteneur.Parent)
                    visible.Intersect(new Rectangle(fenetre.PointToClient(conteneur.PointToScreen(Point.Empty)), conteneur.ClientSize));

                GraphicsState etat = g.Save();
                g.SetClip(visible);
                if (c.Region != null)
                {
                    using Region forme = c.Region.Clone();
                    forme.Translate(position.X, position.Y);
                    g.SetClip(forme, CombineMode.Intersect);
                }
                g.DrawImage(dessin, new Rectangle(position, c.Size));
                g.Restore(etat);
                RedessinerFlottants(g, fenetre, c);
            }
        }

        /// <summary>Dessine un menu déroulant ouvert à sa position réelle par rapport à la zone cliente de la fenêtre.</summary>
        private static void Superposer(Bitmap image, Form fenetre, ToolStripDropDown menu)
        {
            using var dessin = new Bitmap(menu.Width, menu.Height, PixelFormat.Format32bppArgb);
            menu.DrawToBitmap(dessin, new Rectangle(0, 0, menu.Width, menu.Height));
            Point position = fenetre.PointToClient(menu.Bounds.Location);
            using Graphics g = Graphics.FromImage(image);
            g.DrawImage(dessin, new Rectangle(position, menu.Size));
        }

        /// <summary>Refuse une image uniforme (rendu raté) : il faut plusieurs couleurs sur une grille de points.</summary>
        private static void VerifierContenu(Bitmap image, string nom)
        {
            var couleurs = new HashSet<int>();
            for (int y = 2; y < image.Height; y += Math.Max(image.Height / 24, 1))
                for (int x = 2; x < image.Width; x += Math.Max(image.Width / 24, 1))
                    couleurs.Add(image.GetPixel(x, y).ToArgb());
            if (couleurs.Count < 4)
                throw new EchecOutil(nom + " : capture vide (rendu de la fenêtre impossible).");
        }

        private static void DessinerPastille(Graphics g, Point c, int numero)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            int r = RayonPastille;
            using (var ombre = new SolidBrush(Color.FromArgb(60, 0, 0, 0)))
                g.FillEllipse(ombre, c.X - r, c.Y - r + 1, 2 * r, 2 * r);
            using (var anneau = new SolidBrush(Color.White))
                g.FillEllipse(anneau, c.X - r, c.Y - r, 2 * r, 2 * r);
            using (var disque = new SolidBrush(Marque))
                g.FillEllipse(disque, c.X - r + 2, c.Y - r + 2, 2 * r - 4, 2 * r - 4);
            using var police = new Font("Segoe UI", numero >= 10 ? 8.5F : 9.5F, FontStyle.Bold);
            using var texte = new SolidBrush(Color.White);
            using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(numero.ToString(), police, texte, new RectangleF(c.X - r, c.Y - r + 0.5F, 2 * r, 2 * r), format);
        }

        /// <summary>Union de rectangles (cadre englobant plusieurs contrôles).</summary>
        public static Rectangle Union(IEnumerable<Rectangle> zones) => zones.Aggregate(Rectangle.Union);
    }
}
