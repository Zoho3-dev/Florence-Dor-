/*
 * ---------------------------------------------------------------------------
 * Fichier : UI/PageGuide.cs
 * Rôle : Affichage d'un chapitre du guide d'utilisation (vue Guide), dessiné à la main.
 * Responsabilité : Mettre en page les blocs d'un chapitre (titres, paragraphes, listes, encadrés, images avec cadre
 *   fin), couper les lignes à la largeur disponible, dessiner aux couleurs du thème, défiler (molette, barre,
 *   clavier), surligner les mots recherchés et signaler les clics sur les liens, les images et les chapitres
 *   précédent et suivant.
 * Utilité : Lecture du guide sans navigateur intégré ni paquet ; un seul contrôle (une seule poignée Windows),
 *   quelle que soit la longueur du chapitre.
 * Interactions : DocumentGuide (contenu), ThemeGuide (couleurs), LecteurGuide (forme de recherche),
 *   MainForm.Guide (images, navigation, agrandissement).
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using FlorenceDore.Connecteur.App.Models;
using FlorenceDore.Connecteur.App.Services;

namespace FlorenceDore.Connecteur.App.UI
{
    /// <summary>Couleurs de la vue Guide, tirées de la palette du thème actif (clair ou sombre).</summary>
    internal sealed class ThemeGuide
    {
        public ThemeGuide(AppPalette p, bool sombre)
        {
            Fond = p.BgApp;
            Surface = p.BgWhite;
            Texte = p.TextDark;
            Attenue = p.TextMuted;
            Bordure = p.BorderLight;
            // Le violet de la palette manque de contraste sur la surface sombre : lien plus clair en thème sombre.
            Lien = sombre ? p.AccentIcon : p.Primary;
            LienSurvol = sombre ? Color.White : p.PrimaryHover;
            Actif = p.AccentSoft;
            ActifBarre = sombre ? p.Indigo : p.Primary;
            Survol = p.RowHover;
            Marque = p.Brand;
            EnBrefFond = p.AccentSoft;
            EnBrefBarre = p.Indigo;
            BonASavoirFond = p.GreenBg;
            BonASavoirBarre = p.Green;
            AttentionFond = p.OrangeBg;
            AttentionBarre = p.Orange;
            Surlignage = sombre ? Color.FromArgb(92, 78, 28) : Color.FromArgb(255, 234, 140);
        }

        public Color Fond { get; }
        public Color Surface { get; }
        public Color Texte { get; }
        public Color Attenue { get; }
        public Color Bordure { get; }
        public Color Lien { get; }
        public Color LienSurvol { get; }
        public Color Actif { get; }
        public Color ActifBarre { get; }
        public Color Survol { get; }
        public Color Marque { get; }
        public Color EnBrefFond { get; }
        public Color EnBrefBarre { get; }
        public Color BonASavoirFond { get; }
        public Color BonASavoirBarre { get; }
        public Color AttentionFond { get; }
        public Color AttentionBarre { get; }
        public Color Surlignage { get; }
    }

    /// <summary>Un chapitre du guide, mis en page et dessiné dans un panneau à défilement vertical.</summary>
    internal sealed class PageGuide : Panel
    {
        /// <summary>Texte d'aide affiché au survol d'une image.</summary>
        public const string InfoBulleImage = "Cliquer pour afficher l'image à 100 %";

        private const int MargeSurface = 24;   // écart entre le bord du contrôle et la surface blanche
        private const int MargeHaut = 18;
        private const int Retrait = 36;        // marge intérieure de la surface
        private const int LargeurLecture = 860; // largeur maximale des lignes de texte

        private const TextFormatFlags Format = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

        private readonly ThemeGuide _theme;
        private readonly Func<string, Image> _images;
        private readonly Font _normal = new Font("Segoe UI", 10F);
        private readonly Font _gras = new Font("Segoe UI", 10F, FontStyle.Bold);
        private readonly Font _lien = new Font("Segoe UI", 10F, FontStyle.Underline);
        private readonly Font _titre1 = UiFonts.SemiBold(17F);
        private readonly Font _titre2 = UiFonts.SemiBold(13F);
        private readonly Font _titre3 = UiFonts.SemiBold(10.5F);
        private readonly Font _petit = new Font("Segoe UI", 8.5F);
        private readonly Font _petitLien = new Font("Segoe UI", 9.5F, FontStyle.Underline);
        private readonly Font _encadre = UiFonts.SemiBold(9.5F);
        private readonly Font _glyphes = new Font("Segoe MDL2 Assets", 10F);
        private readonly ToolTip _infoBulle = new ToolTip();

        private readonly Dictionary<(Font, string), int> _largeurs = new Dictionary<(Font, string), int>();
        private readonly Dictionary<ImageGuide, Bitmap> _reduites = new Dictionary<ImageGuide, Bitmap>();
        private readonly List<Element> _elements = new List<Element>();
        private readonly List<Zone> _zones = new List<Zone>();
        private readonly List<(string Ancre, int Y)> _ancres = new List<(string, int)>();

        private ChapitreGuide _chapitre;
        private ChapitreGuide _precedent;
        private ChapitreGuide _suivant;
        private int _largeurMiseEnPage = -1;
        private int _hauteur;
        private Zone _survol;
        private string[] _termes = Array.Empty<string>();

        public PageGuide(ThemeGuide theme, Func<string, Image> images)
        {
            _theme = theme;
            _images = images;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = theme.Fond;
            AutoScroll = true;
            TabStop = true;
            AccessibleName = "Contenu du guide";
        }

        /// <summary>Lien interne cliqué (ancre sans le #).</summary>
        public event Action<string> LienClique;

        /// <summary>Image cliquée : l'afficher à 100 %.</summary>
        public event Action<ImageGuide> ImageCliquee;

        /// <summary>Chapitre précédent ou suivant demandé.</summary>
        public event Action<ChapitreGuide> ChapitreDemande;

        /// <summary>La position de défilement a changé (bouton « Haut de page », section active du sommaire).</summary>
        public event EventHandler Defilement;

        public ChapitreGuide Chapitre => _chapitre;

        /// <summary>Position de défilement, en pixels depuis le haut du chapitre.</summary>
        public int Position => -AutoScrollPosition.Y;

        /// <summary>Ancre du dernier titre passé en haut de la zone visible (section en cours de lecture).</summary>
        public string AncreVisible
        {
            get
            {
                string ancre = _chapitre?.Titre.Ancre;
                foreach ((string a, int y) in _ancres)
                    if (y <= Position + 40) ancre = a;
                return ancre;
            }
        }

        /// <summary>Zone (coordonnées du contrôle) de la première image du chapitre visible à l'écran ; vide sinon.</summary>
        public Rectangle ZonePremiereImageVisible
        {
            get
            {
                foreach (Zone z in _zones.Where(z => z.Image != null))
                {
                    Rectangle r = z.Rectangles[0];
                    r.Offset(AutoScrollPosition);
                    if (r.Top >= 0 && r.Top < ClientSize.Height) return r;
                }
                return Rectangle.Empty;
            }
        }

        /// <summary>Affiche un chapitre, au début ou à l'ancre donnée.</summary>
        public void Afficher(ChapitreGuide chapitre, ChapitreGuide precedent, ChapitreGuide suivant, string ancre)
        {
            bool autre = chapitre != _chapitre;
            _chapitre = chapitre;
            _precedent = precedent;
            _suivant = suivant;
            if (autre)
            {
                LibererReduites();
                MettreEnPage();
            }
            AllerA(ancre);
        }

        /// <summary>Surligne les mots qui contiennent l'un des termes recherchés (vide : aucun surlignage).</summary>
        public void Surligner(string recherche)
        {
            _termes = LecteurGuide.PourRecherche(recherche ?? "")
                .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(t => t.Length >= 2)
                .ToArray();
            Invalidate();
        }

        public void AllerA(string ancre)
        {
            int y = 0;
            if (!string.IsNullOrEmpty(ancre) && _chapitre != null && ancre != _chapitre.Titre.Ancre)
                foreach ((string a, int ya) in _ancres)
                    if (a == ancre) { y = ya; break; }
            Defiler(y);
        }

        public void AllerEnHaut() => Defiler(0);

        private void Defiler(int y)
        {
            int max = Math.Max(0, _hauteur - ClientSize.Height);
            AutoScrollPosition = new Point(0, Math.Max(0, Math.Min(y, max)));
            Invalidate();
            Defilement?.Invoke(this, EventArgs.Empty);
        }

        // ─── Mise en page ─────────────────────────────────────────────────────

        private abstract class Element
        {
            public Rectangle Zone;
        }

        /// <summary>Mot (ou groupe insécable) à dessiner ; Lien renvoie à la zone cliquable d'un lien.</summary>
        private sealed class Mot : Element
        {
            public string Texte;
            public string Normalise;
            public Font Police;
            public Color Couleur;
            public Zone Lien;
        }

        /// <summary>Fond arrondi : surface du chapitre ou encadré (avec barre de couleur à gauche).</summary>
        private sealed class Fond : Element
        {
            public Color Couleur;
            public Color? Barre;
            public Color? Contour;
        }

        private sealed class Trait : Element
        {
            public Color Couleur;
        }

        private sealed class Vignette : Element
        {
            public ImageGuide Image;
            public Image Source;
        }

        /// <summary>Zone cliquable : lien (ancre), image ou chapitre ; un lien coupé en fin de ligne a plusieurs rectangles.</summary>
        private sealed class Zone
        {
            public readonly List<Rectangle> Rectangles = new List<Rectangle>();
            public string Ancre;
            public ImageGuide Image;
            public ChapitreGuide Chapitre;
            public string InfoBulle;

            public bool Contient(Point p) => Rectangles.Any(r => r.Contains(p));
        }

        /// <summary>Morceau de texte d'un même style, sans espace ; EspaceAvant : séparé du précédent par une espace.</summary>
        private readonly struct Morceau
        {
            public Morceau(string texte, Font police, Color couleur, Zone lien, bool espaceAvant)
            {
                Texte = texte;
                Police = police;
                Couleur = couleur;
                Lien = lien;
                EspaceAvant = espaceAvant;
            }

            public string Texte { get; }
            public Font Police { get; }
            public Color Couleur { get; }
            public Zone Lien { get; }
            public bool EspaceAvant { get; }
        }

        private void MettreEnPage()
        {
            _elements.Clear();
            _zones.Clear();
            _ancres.Clear();
            _survol = null;
            _largeurMiseEnPage = ClientSize.Width;
            if (_chapitre == null || ClientSize.Width <= 0)
            {
                AutoScrollMinSize = Size.Empty;
                Invalidate();
                return;
            }

            int largeurDisponible = Math.Max(ClientSize.Width - 2 * MargeSurface, 320);
            int largeur = Math.Min(largeurDisponible - 2 * Retrait, LargeurLecture);
            int x = MargeSurface + Retrait;
            int y = MargeHaut + 30;

            y = PoserTitre(_chapitre.Titre, x, y, largeur);
            foreach (BlocGuide bloc in _chapitre.Blocs)
                y = PoserBloc(bloc, x, y, largeur);
            y = PoserNavigation(x, y + 14, largeur);

            var surface = new Rectangle(MargeSurface, MargeHaut, largeur + 2 * Retrait, y + 24 - MargeHaut);
            _elements.Insert(0, new Fond { Zone = surface, Couleur = _theme.Surface, Contour = _theme.Bordure });
            _hauteur = surface.Bottom + MargeHaut;
            AutoScrollMinSize = new Size(0, _hauteur);
            Invalidate();
        }

        private int PoserBloc(BlocGuide bloc, int x, int y, int largeur)
        {
            switch (bloc)
            {
                case TitreGuide t:
                    return PoserTitre(t, x, y, largeur);
                case ParagrapheGuide p:
                    return PoserTexte(p.Segments, x, y, largeur, _normal, _theme.Texte) + 10;
                case ListeGuide l:
                    return PoserListe(l, x, y, largeur) + 8;
                case EncadreGuide e:
                    return PoserEncadre(e, x, y, largeur) + 16;
                case ImageGuide i:
                    return PoserImage(i, x, y, largeur) + 4;
                default:
                    return y;
            }
        }

        private int PoserTitre(TitreGuide titre, int x, int y, int largeur)
        {
            var segments = new List<SegmentGuide> { new SegmentGuide(NatureSegment.Texte, titre.Texte) };
            switch (titre.Niveau)
            {
                case 1:
                    y = PoserTexte(segments, x, y, largeur, _titre1, _theme.Texte, interligne: 1.2);
                    _elements.Add(new Trait { Zone = new Rectangle(x, y + 6, 56, 3), Couleur = _theme.Marque });
                    return y + 26;
                case 2:
                    y += 20;
                    _ancres.Add((titre.Ancre, y - 14));
                    return PoserTexte(segments, x, y, largeur, _titre2, _theme.Texte, interligne: 1.25) + 8;
                default:
                    y += 10;
                    _ancres.Add((titre.Ancre, y - 14));
                    return PoserTexte(segments, x, y, largeur, _titre3, _theme.Texte, interligne: 1.3) + 6;
            }
        }

        private int PoserListe(ListeGuide liste, int x, int y, int largeur)
        {
            int gouttiere = liste.Numerotee ? 28 : 20;
            foreach (ElementListe element in liste.Elements)
            {
                string marque = liste.Numerotee ? element.Numero + "." : "•";
                Font police = liste.Numerotee ? _gras : _normal;
                int lm = Largeur(police, marque);
                int xm = liste.Numerotee ? x + gouttiere - 8 - lm : x + 5;
                AjouterMot(marque, police, liste.Numerotee ? _theme.Texte : _theme.Attenue, xm, y + Decalage(police), null);
                y = PoserTexte(element.Segments, x + gouttiere, y, largeur - gouttiere, _normal, _theme.Texte) + 4;

                foreach (ElementListe sous in element.SousElements)
                {
                    int xs = x + gouttiere;
                    AjouterMot("–", _normal, _theme.Attenue, xs + 2, y + Decalage(_normal), null);
                    y = PoserTexte(sous.Segments, xs + 18, y, largeur - gouttiere - 18, _normal, _theme.Texte) + 3;
                }
            }
            return y;
        }

        private int PoserEncadre(EncadreGuide encadre, int x, int y, int largeur)
        {
            (Color fond, Color barre, string glyphe) = encadre.Nature switch
            {
                // Glyphes Segoe MDL2 : information, avertissement, ampoule.
                NatureEncadre.EnBref => (_theme.EnBrefFond, _theme.EnBrefBarre, ""),
                NatureEncadre.Attention => (_theme.AttentionFond, _theme.AttentionBarre, ""),
                _ => (_theme.BonASavoirFond, _theme.BonASavoirBarre, "")
            };
            int index = _elements.Count;
            int haut = y;
            const int marge = 16;
            int xi = x + marge + 4;
            int li = largeur - 2 * marge - 4;

            y += 12;
            AjouterMot(glyphe, _glyphes, barre, xi, y + 2, null);
            AjouterMot(encadre.Titre, _encadre, barre, xi + 22, y, null);
            y += _encadre.Height + 8;

            foreach (BlocGuide bloc in encadre.Contenu)
                y = PoserBloc(bloc, xi, y, li);
            y += 4;

            _elements.Insert(index, new Fond { Zone = new Rectangle(x, haut, largeur, y - haut), Couleur = fond, Barre = barre });
            return y;
        }

        private int PoserImage(ImageGuide image, int x, int y, int largeur)
        {
            y += 4;
            Image source = _images(image.NomFichier);
            if (source == null)
                return PoserTexte(new List<SegmentGuide> { new SegmentGuide(NatureSegment.Texte, "Image introuvable : " + image.NomFichier) },
                    x, y, largeur, _petit, _theme.Attenue) + 6;

            int w = Math.Min(source.Width, largeur);
            int h = Math.Max(1, source.Height * w / source.Width);
            var zone = new Rectangle(x, y, w, h);
            _elements.Add(new Vignette { Zone = zone, Image = image, Source = source });
            var cliquable = new Zone { Image = image, InfoBulle = InfoBulleImage };
            cliquable.Rectangles.Add(zone);
            _zones.Add(cliquable);
            y += h + 6;
            return PoserTexte(new List<SegmentGuide> { new SegmentGuide(NatureSegment.Texte, image.Legende) },
                x, y, largeur, _petit, _theme.Attenue) + 4;
        }

        /// <summary>Liens vers le chapitre précédent et le chapitre suivant, sous un trait.</summary>
        private int PoserNavigation(int x, int y, int largeur)
        {
            _elements.Add(new Trait { Zone = new Rectangle(x, y, largeur, 1), Couleur = _theme.Bordure });
            y += 16;
            int moitie = (largeur - 24) / 2;
            int yBas = y;

            if (_precedent != null)
            {
                AjouterMot("Chapitre précédent", _petit, _theme.Attenue, x, y, null);
                yBas = Math.Max(yBas, PoserLienChapitre(_precedent, "‹  " + _precedent.Titre.Texte, x, y + _petit.Height + 4, moitie, false));
            }
            if (_suivant != null)
            {
                int lt = Largeur(_petit, "Chapitre suivant");
                AjouterMot("Chapitre suivant", _petit, _theme.Attenue, x + largeur - lt, y, null);
                yBas = Math.Max(yBas, PoserLienChapitre(_suivant, _suivant.Titre.Texte + "  ›", x + largeur - moitie, y + _petit.Height + 4, moitie, true));
            }
            return yBas;
        }

        private int PoserLienChapitre(ChapitreGuide chapitre, string texte, int x, int y, int largeur, bool aDroite)
        {
            var zone = new Zone { Chapitre = chapitre, InfoBulle = chapitre.Titre.Texte };
            _zones.Add(zone);
            List<List<Morceau>> lignes = Lignes(new List<SegmentGuide> { new SegmentGuide(NatureSegment.Texte, texte) },
                _petitLien, _petitLien, _theme.Lien, largeur, zone);
            int hauteurLigne = (int)Math.Ceiling(_petitLien.Height * 1.3);
            foreach (List<Morceau> ligne in lignes)
            {
                int lg = LargeurLigne(ligne);
                PoserLigne(ligne, aDroite ? x + largeur - lg : x, y);
                y += hauteurLigne;
            }
            return y;
        }

        /// <summary>Pose un texte à la largeur donnée ; renvoie le bas du texte.</summary>
        private int PoserTexte(List<SegmentGuide> segments, int x, int y, int largeur, Font police, Color couleur, double interligne = 1.42)
        {
            Font gras = police == _normal ? _gras : police;
            List<List<Morceau>> lignes = Lignes(segments, police, gras, couleur, largeur, null);
            int hauteurLigne = (int)Math.Ceiling(police.Height * interligne);
            foreach (List<Morceau> ligne in lignes)
            {
                PoserLigne(ligne, x, y + (hauteurLigne - police.Height) / 2);
                y += hauteurLigne;
            }
            return y;
        }

        private void PoserLigne(List<Morceau> ligne, int x, int y)
        {
            int cx = x;
            for (int i = 0; i < ligne.Count; i++)
            {
                Morceau m = ligne[i];
                if (i > 0 && m.EspaceAvant) cx += LargeurEspace(m.Police);
                int w = Largeur(m.Police, m.Texte);
                AjouterMot(m.Texte, m.Police, m.Couleur, cx, y, m.Lien);
                // Espace soulignée entre deux mots d'un même lien.
                if (m.Lien != null && i + 1 < ligne.Count && ligne[i + 1].Lien == m.Lien && ligne[i + 1].EspaceAvant)
                    m.Lien.Rectangles.Add(new Rectangle(cx + w, y, LargeurEspace(m.Police), m.Police.Height));
                cx += w;
            }
        }

        /// <summary>
        /// Découpe les segments en morceaux puis en lignes. Insécables à la française : pas de coupure avant « : ; ! ? » »
        /// ni après « « ».
        /// </summary>
        private List<List<Morceau>> Lignes(List<SegmentGuide> segments, Font police, Font gras, Color couleur, int largeur, Zone zoneImposee)
        {
            var morceaux = new List<Morceau>();
            bool espace = false;
            foreach (SegmentGuide s in segments)
            {
                Zone zone = zoneImposee;
                Font p = police;
                Color c = couleur;
                if (s.Nature == NatureSegment.Gras) p = gras;
                else if (s.Nature == NatureSegment.Lien)
                {
                    zone = new Zone { Ancre = s.Ancre, InfoBulle = null };
                    _zones.Add(zone);
                    p = police == _normal ? _lien : police;
                    c = _theme.Lien;
                }
                foreach (string mot in s.Texte.Split(' '))
                {
                    if (mot.Length == 0) { espace = true; continue; }
                    morceaux.Add(new Morceau(mot, p, c, zone, espace && morceaux.Count > 0));
                    espace = true;
                }
                espace = s.Texte.EndsWith(" ", StringComparison.Ordinal);
            }

            var lignes = new List<List<Morceau>>();
            var courante = new List<Morceau>();
            int cx = 0;
            int i = 0;
            while (i < morceaux.Count)
            {
                // Groupe insécable à partir du morceau i.
                int j = i + 1;
                while (j < morceaux.Count && !Coupable(morceaux[j - 1], morceaux[j])) j++;
                int lg = 0;
                for (int k = i; k < j; k++)
                    lg += (k > i && morceaux[k].EspaceAvant ? LargeurEspace(morceaux[k].Police) : 0) + Largeur(morceaux[k].Police, morceaux[k].Texte);
                int avant = courante.Count > 0 && morceaux[i].EspaceAvant ? LargeurEspace(morceaux[i].Police) : 0;
                if (courante.Count > 0 && cx + avant + lg > largeur)
                {
                    lignes.Add(courante);
                    courante = new List<Morceau>();
                    cx = 0;
                    avant = 0;
                }
                for (int k = i; k < j; k++)
                {
                    Morceau m = morceaux[k];
                    courante.Add(courante.Count == 0 ? new Morceau(m.Texte, m.Police, m.Couleur, m.Lien, false) : m);
                }
                cx += avant + lg;
                i = j;
            }
            if (courante.Count > 0) lignes.Add(courante);
            return lignes;
        }

        private static bool Coupable(Morceau avant, Morceau apres)
        {
            if (!apres.EspaceAvant) return false;
            if (avant.Texte == "«") return false;
            return !(apres.Texte == ":" || apres.Texte == ";" || apres.Texte == "!" || apres.Texte == "?" || apres.Texte == "»"
                     || apres.Texte.StartsWith("»", StringComparison.Ordinal));
        }

        private int LargeurLigne(List<Morceau> ligne)
        {
            int w = 0;
            for (int i = 0; i < ligne.Count; i++)
                w += (i > 0 && ligne[i].EspaceAvant ? LargeurEspace(ligne[i].Police) : 0) + Largeur(ligne[i].Police, ligne[i].Texte);
            return w;
        }

        private void AjouterMot(string texte, Font police, Color couleur, int x, int y, Zone lien)
        {
            var zone = new Rectangle(x, y, Largeur(police, texte), police.Height);
            _elements.Add(new Mot
            {
                Zone = zone,
                Texte = texte,
                Normalise = LecteurGuide.PourRecherche(texte),
                Police = police,
                Couleur = couleur,
                Lien = lien
            });
            lien?.Rectangles.Add(zone);
        }

        private int Decalage(Font police) => (int)Math.Ceiling(police.Height * 1.42 - police.Height) / 2;

        private int Largeur(Font police, string texte)
        {
            if (_largeurs.TryGetValue((police, texte), out int w)) return w;
            w = TextRenderer.MeasureText(texte, police, Size.Empty, Format).Width;
            _largeurs[(police, texte)] = w;
            return w;
        }

        private int LargeurEspace(Font police) => Math.Max(Largeur(police, "a a") - Largeur(police, "aa"), 2);

        // ─── Dessin ───────────────────────────────────────────────────────────

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(_theme.Fond);
            Point decalage = AutoScrollPosition;
            Rectangle visible = e.ClipRectangle;
            visible.Offset(-decalage.X, -decalage.Y);
            visible.Inflate(0, 4);

            foreach (Element element in _elements)
            {
                if (!element.Zone.IntersectsWith(visible)) continue;
                Rectangle r = element.Zone;
                r.Offset(decalage);
                switch (element)
                {
                    case Fond f:
                        DessinerFond(g, r, f);
                        break;
                    case Trait t:
                        using (var pinceau = new SolidBrush(t.Couleur))
                            g.FillRectangle(pinceau, r);
                        break;
                    case Vignette v:
                        DessinerImage(g, r, v);
                        break;
                    case Mot m:
                        DessinerMot(g, r, m);
                        break;
                }
            }
        }

        private void DessinerFond(Graphics g, Rectangle r, Fond f)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle contour = new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1);
            using GraphicsPath chemin = GraphicsHelper.CreateRoundedPath(contour, f.Barre.HasValue ? 8 : 12);
            using (var pinceau = new SolidBrush(f.Couleur))
                g.FillPath(pinceau, chemin);
            if (f.Barre.HasValue)
            {
                Region ancienne = g.Clip;
                g.SetClip(chemin, CombineMode.Intersect);
                using (var barre = new SolidBrush(f.Barre.Value))
                    g.FillRectangle(barre, r.X, r.Y, 4, r.Height);
                g.Clip = ancienne;
            }
            if (f.Contour.HasValue)
                using (var stylo = new Pen(f.Contour.Value, 1))
                    g.DrawPath(stylo, chemin);
            g.SmoothingMode = SmoothingMode.None;
        }

        private void DessinerImage(Graphics g, Rectangle r, Vignette v)
        {
            Image image = v.Source;
            if (image.Width != r.Width)
            {
                if (!_reduites.TryGetValue(v.Image, out Bitmap reduite) || reduite.Width != r.Width)
                {
                    reduite?.Dispose();
                    reduite = new Bitmap(r.Width, r.Height);
                    using (Graphics gr = Graphics.FromImage(reduite))
                    {
                        gr.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        gr.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        gr.DrawImage(image, new Rectangle(0, 0, r.Width, r.Height));
                    }
                    _reduites[v.Image] = reduite;
                }
                image = reduite;
            }
            g.DrawImageUnscaled(image, r.Location);
            using var stylo = new Pen(_survol?.Image == v.Image ? _theme.Lien : _theme.Bordure, 1);
            g.DrawRectangle(stylo, r.X - 1, r.Y - 1, r.Width + 1, r.Height + 1);
        }

        private void DessinerMot(Graphics g, Rectangle r, Mot m)
        {
            if (_termes.Length > 0 && m.Lien == null && _termes.Any(t => m.Normalise.Contains(t)))
                using (var fond = new SolidBrush(_theme.Surlignage))
                    g.FillRectangle(fond, r.X - 1, r.Y, r.Width + 2, r.Height);
            Color couleur = m.Lien != null && m.Lien == _survol ? _theme.LienSurvol : m.Couleur;
            TextRenderer.DrawText(g, m.Texte, m.Police, r.Location, couleur, Format);
        }

        // ─── Souris, clavier, défilement ──────────────────────────────────────

        private Zone ZoneEn(Point p)
        {
            p.Offset(-AutoScrollPosition.X, -AutoScrollPosition.Y);
            return _zones.FirstOrDefault(z => z.Contient(p));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Zone zone = ZoneEn(e.Location);
            if (zone == _survol) return;
            _survol = zone;
            Cursor = zone != null ? Cursors.Hand : Cursors.Default;
            _infoBulle.SetToolTip(this, zone?.InfoBulle ?? "");
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_survol == null) return;
            _survol = null;
            Cursor = Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            Zone zone = ZoneEn(e.Location);
            if (zone == null) return;
            if (zone.Ancre != null) LienClique?.Invoke(zone.Ancre);
            else if (zone.Image != null) ImageCliquee?.Invoke(zone.Image);
            else if (zone.Chapitre != null) ChapitreDemande?.Invoke(zone.Chapitre);
        }

        protected override bool IsInputKey(Keys keyData) =>
            keyData == Keys.Up || keyData == Keys.Down || keyData == Keys.PageUp || keyData == Keys.PageDown
            || keyData == Keys.Home || keyData == Keys.End || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int page = Math.Max(ClientSize.Height - 60, 40);
            switch (e.KeyCode)
            {
                case Keys.Up: Defiler(Position - 40); break;
                case Keys.Down: Defiler(Position + 40); break;
                case Keys.PageUp: Defiler(Position - page); break;
                case Keys.PageDown:
                case Keys.Space: Defiler(Position + page); break;
                case Keys.Home: Defiler(0); break;
                case Keys.End: Defiler(_hauteur); break;
                default: return;
            }
            e.Handled = true;
        }

        protected override void OnScroll(ScrollEventArgs se)
        {
            base.OnScroll(se);
            Invalidate();
            Defilement?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            Invalidate();
            Defilement?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            if (ClientSize.Width <= 0 || ClientSize.Width == _largeurMiseEnPage) return;
            // Nouvelle largeur : nouvelle mise en page, en gardant la section en cours de lecture.
            string ancre = AncreVisible;
            MettreEnPage();
            AllerA(ancre);
        }

        private void LibererReduites()
        {
            foreach (Bitmap b in _reduites.Values) b.Dispose();
            _reduites.Clear();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                LibererReduites();
                _infoBulle.Dispose();
                foreach (Font f in new[] { _normal, _gras, _lien, _titre1, _titre2, _titre3, _petit, _petitLien, _encadre, _glyphes })
                    f.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
