/*
 * ---------------------------------------------------------------------------
 * Fichier : UI/SommaireGuide.cs
 * Rôle : Sommaire de la vue Guide, dessiné à la main.
 * Responsabilité : Lister les chapitres, et les sections du chapitre ouvert ; avec une recherche, ne garder que les
 *   chapitres et les sections qui contiennent tous les mots cherchés (sans tenir compte des accents ni des
 *   majuscules) ; marquer le chapitre et la section en cours ; signaler l'entrée cliquée.
 * Utilité : Trouver une réponse sans parcourir tout le guide.
 * Interactions : DocumentGuide (chapitres et sections), LecteurGuide (forme de recherche), ThemeGuide,
 *   MainForm.Guide (affichage du chapitre choisi).
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using FlorenceDore.Connecteur.App.Models;
using FlorenceDore.Connecteur.App.Services;

namespace FlorenceDore.Connecteur.App.UI
{
    internal sealed class SommaireGuide : Panel
    {
        private const TextFormatFlags Format = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

        private sealed class Entree
        {
            public ChapitreGuide Chapitre;
            public SectionGuide Section;
            public Rectangle Zone;
            public Rectangle Texte;
        }

        private readonly DocumentGuide _document;
        private readonly ThemeGuide _theme;
        private readonly Font _policeChapitre = UiFonts.SemiBold(9.5F);
        private readonly Font _policeSection = new Font("Segoe UI", 9F);
        private readonly Dictionary<object, string> _textes = new Dictionary<object, string>();
        private readonly List<Entree> _entrees = new List<Entree>();

        private string[] _termes = Array.Empty<string>();
        private string _recherche = "";
        private ChapitreGuide _actif;
        private string _ancreActive;
        private Entree _survol;
        private int _largeurMiseEnPage = -1;

        public SommaireGuide(DocumentGuide document, ThemeGuide theme)
        {
            _document = document;
            _theme = theme;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.ResizeRedraw, true);
            BackColor = theme.Fond;
            AutoScroll = true;
            AccessibleName = "Sommaire du guide";

            // Texte de recherche de chaque chapitre (introduction) et de chaque section, calculé une fois.
            foreach (ChapitreGuide c in document.Chapitres)
            {
                _textes[c] = LecteurGuide.PourRecherche(c.TexteIntroduction);
                foreach (SectionGuide s in c.Sections)
                    _textes[s] = LecteurGuide.PourRecherche(s.TexteBrut);
            }
        }

        /// <summary>Chapitre (et ancre de section) choisi dans le sommaire.</summary>
        public event Action<ChapitreGuide, string> EntreeChoisie;

        /// <summary>Nombre de sections ou de chapitres trouvés par la recherche en cours.</summary>
        public int NombreResultats => _entrees.Count;

        public bool RechercheActive => _termes.Length > 0;

        public void Rechercher(string texte)
        {
            _recherche = (texte ?? "").Trim();
            _termes = LecteurGuide.PourRecherche(_recherche)
                .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(t => t.Length >= 2)
                .ToArray();
            Reconstruire();
            AutoScrollPosition = Point.Empty;
        }

        /// <summary>Marque le chapitre ouvert et la section en cours de lecture.</summary>
        public void DefinirActif(ChapitreGuide chapitre, string ancre)
        {
            bool autreChapitre = chapitre != _actif;
            _actif = chapitre;
            _ancreActive = ancre;
            if (autreChapitre && !RechercheActive) Reconstruire();
            else Invalidate();
        }

        /// <summary>Premier chapitre et première section trouvés par la recherche (null si aucun).</summary>
        public (ChapitreGuide Chapitre, string Ancre)? PremierResultat()
        {
            Entree e = _entrees.FirstOrDefault(x => x.Section != null) ?? _entrees.FirstOrDefault();
            if (e == null) return null;
            return (e.Chapitre, e.Section?.Titre.Ancre ?? e.Chapitre.Titre.Ancre);
        }

        private bool Correspond(object element) => _termes.All(t => _textes[element].Contains(t));

        private void Reconstruire()
        {
            _entrees.Clear();
            _survol = null;
            foreach (ChapitreGuide c in _document.Chapitres)
            {
                if (RechercheActive)
                {
                    List<SectionGuide> sections = c.Sections.Where(Correspond).ToList();
                    if (sections.Count == 0 && !Correspond(c)) continue;
                    _entrees.Add(new Entree { Chapitre = c });
                    _entrees.AddRange(sections.Select(s => new Entree { Chapitre = c, Section = s }));
                }
                else
                {
                    _entrees.Add(new Entree { Chapitre = c });
                    if (c == _actif)
                        _entrees.AddRange(c.Sections.Select(s => new Entree { Chapitre = c, Section = s }));
                }
            }
            MettreEnPage();
        }

        private void MettreEnPage()
        {
            _largeurMiseEnPage = ClientSize.Width;
            int largeur = Math.Max(ClientSize.Width - 8, 80);
            int y = 2;
            foreach (Entree e in _entrees)
            {
                bool section = e.Section != null;
                int retrait = section ? 22 : 12;
                Font police = section ? _policeSection : _policeChapitre;
                string texte = section ? e.Section.Titre.Texte : e.Chapitre.Titre.Texte;
                int largeurTexte = largeur - retrait - 10;
                Size taille = TextRenderer.MeasureText(texte, police, new Size(largeurTexte, int.MaxValue), Format);
                int marge = section ? 5 : 8;
                e.Zone = new Rectangle(0, y, largeur, taille.Height + 2 * marge);
                e.Texte = new Rectangle(retrait, y + marge, largeurTexte, taille.Height);
                y = e.Zone.Bottom + (section ? 0 : 2);
            }
            AutoScrollMinSize = new Size(0, y + 8);
            Invalidate();
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            if (ClientSize.Width > 0 && ClientSize.Width != _largeurMiseEnPage) MettreEnPage();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(_theme.Fond);
            Point d = AutoScrollPosition;

            if (_entrees.Count == 0 && RechercheActive)
            {
                var zone = new Rectangle(12, 8, Math.Max(ClientSize.Width - 24, 40), 120);
                TextRenderer.DrawText(g, "Aucune section ne contient « " + _recherche + " ».", _policeSection, zone, _theme.Attenue, Format);
                return;
            }

            foreach (Entree entree in _entrees)
            {
                Rectangle r = entree.Zone;
                r.Offset(d);
                if (!r.IntersectsWith(e.ClipRectangle)) continue;
                bool section = entree.Section != null;
                bool actif = section
                    ? entree.Section.Titre.Ancre == _ancreActive && entree.Chapitre == _actif
                    : entree.Chapitre == _actif && !RechercheActive;

                Color fond = actif ? _theme.Actif : entree == _survol ? _theme.Survol : _theme.Fond;
                if (fond != _theme.Fond)
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using var chemin = GraphicsHelper.CreateRoundedPath(new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), 6);
                    using var pinceau = new SolidBrush(fond);
                    g.FillPath(pinceau, chemin);
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
                }
                if (actif && section)
                    using (var barre = new SolidBrush(_theme.ActifBarre))
                        g.FillRectangle(barre, r.X + 10, r.Y + 5, 3, r.Height - 10);

                Rectangle t = entree.Texte;
                t.Offset(d);
                Color couleur = section && !actif ? _theme.Attenue : _theme.Texte;
                TextRenderer.DrawText(g, section ? entree.Section.Titre.Texte : entree.Chapitre.Titre.Texte,
                    section ? _policeSection : _policeChapitre, t, couleur, Format);
            }
        }

        private Entree EntreeEn(Point p)
        {
            p.Offset(-AutoScrollPosition.X, -AutoScrollPosition.Y);
            return _entrees.FirstOrDefault(x => x.Zone.Contains(p));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Entree entree = EntreeEn(e.Location);
            if (entree == _survol) return;
            _survol = entree;
            Cursor = entree != null ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _survol = null;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            Entree entree = EntreeEn(e.Location);
            if (entree != null)
                EntreeChoisie?.Invoke(entree.Chapitre, entree.Section?.Titre.Ancre ?? entree.Chapitre.Titre.Ancre);
        }

        protected override void OnScroll(ScrollEventArgs se)
        {
            base.OnScroll(se);
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            Invalidate();
        }

        /// <summary>Zone (coordonnées du contrôle) de l'entrée du chapitre ouvert, pour les captures du guide.</summary>
        internal Rectangle ZoneChapitreActif
        {
            get
            {
                Entree e = _entrees.FirstOrDefault(x => x.Section == null && x.Chapitre == _actif);
                if (e == null) return Rectangle.Empty;
                Rectangle r = e.Zone;
                r.Offset(AutoScrollPosition);
                return r;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _policeChapitre.Dispose();
                _policeSection.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
