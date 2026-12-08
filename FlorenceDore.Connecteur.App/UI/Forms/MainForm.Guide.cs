/*
 * ---------------------------------------------------------------------------
 * Fichier : UI/Forms/MainForm.Guide.cs (partial)
 * Rôle : Vue Guide (guide d'utilisation intégré) et aide contextuelle de l'en-tête.
 * Responsabilité : Construire la vue à sa première ouverture (recherche et sommaire à gauche, chapitre à droite,
 *   bouton « Haut de page »), ouvrir un chapitre ou une section, afficher une capture à 100 %, produire la version
 *   imprimable ; dans l'en-tête, le lien « Aide sur cette page » (vues Imports, Exports, Paramètres) ouvre le
 *   chapitre de la vue courante, le bouton « Version imprimable » n'apparaît que dans la vue Guide.
 * Utilité : Le guide (Guide/guide.md et ses captures) est incorporé à l'exécutable : rien à installer, ni
 *   navigateur intégré ni paquet. Le texte n'est lu qu'à la première ouverture de la vue.
 * Interactions : LecteurGuide (lecture), PageGuide et SommaireGuide (affichage), FenetreImageGuide (image à 100 %),
 *   GuideImprimable (HTML), MainForm (Navigate, en-tête, verrouillage pendant un traitement), outil
 *   Outils/CapturesGuide (captures et contrôle --verifier des ancres ci-dessous).
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using FlorenceDore.Connecteur.App.Models;
using FlorenceDore.Connecteur.App.Services;
using FlorenceDore.Connecteur.App.UI;
using FlorenceDore.Connecteur.Config;

namespace FlorenceDore.Connecteur.App
{
    public partial class MainForm
    {
        // Chapitres ouverts par « Aide sur cette page » : ancres des titres de guide.md (contrôlées par
        // CapturesGuide --verifier ; à mettre à jour si un titre change).
        internal const string AncreAideImports = "3-lancer-un-import";
        internal const string AncreAideExports = "5-exporter-les-factures";
        internal const string AncreAideParametres = "6-parametres";

        private const string SousTitreGuide = "Mode d'emploi illustré du connecteur : parcourez le sommaire ou cherchez un mot.";
        private const string GuideAbsent = "Le guide d'utilisation est absent de cette version du connecteur. Contactez l'assistance.";
        private const int LargeurSommaireGuide = 272;

        /// <summary>
        /// Guide lu à la première ouverture de la vue (le texte est incorporé à l'exécutable), relu seulement si les
        /// noms du client et de l'ERP ont changé depuis (paramètres enregistrés) : voir <see cref="DocumentGuideCourant"/>.
        /// </summary>
        private static DocumentGuide _documentGuide;

        /// <summary>Noms du client et de l'ERP avec lesquels <see cref="_documentGuide"/> a été lu.</summary>
        private static Appellations _nomsGuide;

        /// <summary>Guide lu avec les noms courants du client et de l'ERP.</summary>
        private static DocumentGuide DocumentGuideCourant()
        {
            if (_documentGuide == null || !ReferenceEquals(_nomsGuide, Appellations.Courantes))
            {
                _nomsGuide = Appellations.Courantes;
                _documentGuide = LecteurGuide.LireRessource(_nomsGuide);
            }
            return _documentGuide;
        }

        private Panel _guideView;
        private PageGuide _pageGuide;
        private SommaireGuide _sommaireGuide;
        private TextBox _guideSearchBox;
        private FlatButton _boutonHautDePage;
        private ThemeGuide _themeGuide;
        /// <summary>Lien « Aide sur cette page » de l'en-tête (vues Imports, Exports et Paramètres).</summary>
        private Control _lienAide;
        /// <summary>Bouton « Version imprimable » de l'en-tête (vue Guide).</summary>
        private Control _boutonImprimable;

        /// <summary>Captures déjà chargées (null : image absente), libérées avec la vue.</summary>
        private readonly Dictionary<string, Image> _imagesGuide = new Dictionary<string, Image>(StringComparer.Ordinal);

        /// <summary>Section en cours de lecture et recherche : conservées quand l'interface est reconstruite (thème).</summary>
        private string _guideAncre;
        private string _guideRecherche = "";
        /// <summary>Ancre demandée par « Aide sur cette page », ouverte à l'affichage de la vue.</summary>
        private string _ancreAideDemandee;

        // ─── Vue ──────────────────────────────────────────────────────────────

        /// <summary>Construit la vue Guide (appelé par Navigate à la première ouverture, ou après reconstruction).</summary>
        private Panel BuildGuideView()
        {
            DocumentGuideCourant();
            _themeGuide = new ThemeGuide(AppPalette.For(_dark), _dark);

            var vue = new Panel { Dock = DockStyle.Fill, BackColor = BgApp };
            vue.Disposed += (s, e) => LibererVueGuide();

            if (_documentGuide.Chapitres.Count == 0)
            {
                vue.Controls.Add(new Label
                {
                    Text = GuideAbsent,
                    Font = new Font("Segoe UI", 10F),
                    ForeColor = TextMuted,
                    BackColor = BgApp,
                    AutoSize = true,
                    Location = new Point(32, 28)
                });
                return vue;
            }

            _pageGuide = new PageGuide(_themeGuide, ImageGuideChargee) { Dock = DockStyle.Fill };
            _pageGuide.LienClique += ancre => OuvrirGuide(_documentGuide.ChapitreDe(ancre), ancre);
            _pageGuide.ChapitreDemande += chapitre => OuvrirGuide(chapitre, chapitre.Titre.Ancre);
            _pageGuide.ImageCliquee += AfficherImageGuide;
            _pageGuide.Defilement += (s, e) => SuivreLectureGuide();

            Panel gauche = new Panel { Dock = DockStyle.Left, Width = LargeurSommaireGuide, BackColor = BgApp, Padding = new Padding(20, 18, 10, 12) };
            Color bordure = BorderLight;
            gauche.Paint += (s, e) =>
            {
                using Pen pen = new Pen(bordure, 1);
                e.Graphics.DrawLine(pen, gauche.Width - 1, 0, gauche.Width - 1, gauche.Height);
            };
            _sommaireGuide = new SommaireGuide(_documentGuide, _themeGuide) { Dock = DockStyle.Fill };
            _sommaireGuide.EntreeChoisie += (chapitre, ancre) =>
            {
                OuvrirGuide(chapitre, ancre);
                _pageGuide.Focus();
            };
            Panel recherche = BuildGuideSearch();
            recherche.Dock = DockStyle.Top;
            // Ancrage par ordre inverse d'ajout : la recherche en haut, l'espace dessous, le sommaire dans le reste.
            gauche.Controls.Add(_sommaireGuide);
            gauche.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 12, BackColor = BgApp });
            gauche.Controls.Add(recherche);

            _boutonHautDePage = new FlatButton
            {
                Text = "↑  Haut de page",
                AccessibleName = "Haut de page",
                Size = new Size(140, 34),
                Fill = Primary,
                FillHover = PrimaryHover,
                FillDisabled = PrimaryDisabled,
                TextColor = Color.White,
                Radius = 8,
                Visible = false
            };
            // Bouton posé sur la page : sa forme arrondie est découpée pour ne pas laisser de coins d'une autre couleur.
            using (GraphicsPath forme = GraphicsHelper.CreateRoundedPath(new Rectangle(Point.Empty, _boutonHautDePage.Size), 8))
            {
                Region region = new Region(forme);
                _boutonHautDePage.Region = region;
                _boutonHautDePage.Disposed += (s, e) => region.Dispose();
            }
            _boutonHautDePage.Clicked += (s, e) =>
            {
                _pageGuide.AllerEnHaut();
                _pageGuide.Focus();
            };

            vue.Controls.Add(_pageGuide);
            vue.Controls.Add(gauche);
            vue.Controls.Add(_boutonHautDePage);
            _boutonHautDePage.BringToFront();
            void PlacerHautDePage() => _boutonHautDePage.Location = new Point(
                vue.Width - _boutonHautDePage.Width - SystemInformation.VerticalScrollBarWidth - 20,
                vue.Height - _boutonHautDePage.Height - 18);
            vue.Resize += (s, e) => PlacerHautDePage();
            PlacerHautDePage();

            if (_guideRecherche.Length > 0)
            {
                _guideSearchBox.Text = _guideRecherche; // relance la recherche (TextChanged)
            }
            return vue;
        }

        /// <summary>Ouvre la vue Guide au début du chapitre ou de la section de cette ancre (aide contextuelle).</summary>
        private void OuvrirAideGuide(string ancre)
        {
            _ancreAideDemandee = ancre;
            Navigate(AppView.Guide);
        }

        /// <summary>
        /// Montre la vue Guide (Navigate) : la construit au besoin ; ouvre le chapitre demandé par l'aide contextuelle,
        /// sinon garde la page affichée, sinon (vue neuve) rouvre la section mémorisée ou le premier chapitre.
        /// </summary>
        private void AfficherVueGuide()
        {
            SetHeader("Guide", SousTitreGuide);
            if (_guideView == null)
            {
                _guideView = BuildGuideView();
                _contentHost.Controls.Add(_guideView);
            }
            _guideView.Visible = true;
            _guideView.BringToFront();
            string ancre = _ancreAideDemandee;
            _ancreAideDemandee = null;
            if (_pageGuide == null) return;

            if (ancre == null && _pageGuide.Chapitre == null) ancre = _guideAncre;
            if (ancre != null || _pageGuide.Chapitre == null)
            {
                ChapitreGuide chapitre = _documentGuide.ChapitreDe(ancre) ?? _documentGuide.Chapitres[0];
                OuvrirGuide(chapitre, ancre ?? chapitre.Titre.Ancre);
            }
            _pageGuide.Focus();
        }

        /// <summary>Affiche un chapitre, au début ou à l'ancre donnée, et le marque dans le sommaire.</summary>
        private void OuvrirGuide(ChapitreGuide chapitre, string ancre)
        {
            if (chapitre == null || _pageGuide == null) return;
            List<ChapitreGuide> chapitres = _documentGuide.Chapitres;
            int i = chapitre.Index;
            _pageGuide.Afficher(chapitre,
                i > 0 ? chapitres[i - 1] : null,
                i + 1 < chapitres.Count ? chapitres[i + 1] : null,
                ancre);
            SuivreLectureGuide();
        }

        /// <summary>Après un défilement : section active du sommaire, bouton « Haut de page », position mémorisée.</summary>
        private void SuivreLectureGuide()
        {
            if (_pageGuide?.Chapitre == null) return;
            _guideAncre = _pageGuide.AncreVisible;
            _sommaireGuide.DefinirActif(_pageGuide.Chapitre, _guideAncre);
            _boutonHautDePage.Visible = _pageGuide.Position > 300;
        }

        /// <summary>Capture du guide (nom de fichier), chargée à la première demande ; null si elle est absente.</summary>
        private Image ImageGuideChargee(string nomFichier)
        {
            if (_imagesGuide.TryGetValue(nomFichier, out Image image)) return image;
            image = SafeExecution.Ignore<Image>(() =>
            {
                using Stream flux = LecteurGuide.OuvrirImage(nomFichier);
                if (flux == null) return null;
                // Copie détachée du flux : Image.FromStream exige sinon que le flux reste ouvert.
                using Image brute = Image.FromStream(flux);
                return new Bitmap(brute);
            }, fallback: null, context: "ImageGuideChargee");
            _imagesGuide[nomFichier] = image;
            return image;
        }

        private void AfficherImageGuide(ImageGuide image)
        {
            Image source = ImageGuideChargee(image.NomFichier);
            if (source == null) return;
            using var fenetre = new FenetreImageGuide(source, image.Legende, _themeGuide);
            fenetre.ShowDialog(this);
        }

        /// <summary>Écrit la version imprimable dans le dossier temporaire et l'ouvre dans le navigateur par défaut.</summary>
        private void OuvrirVersionImprimable()
        {
            Cursor = Cursors.WaitCursor;
            try
            {
                DocumentGuideCourant();
                string chemin = GuideImprimable.Ecrire(_documentGuide);
                Process.Start(new ProcessStartInfo(chemin) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Version imprimable impossible : " + ex.Message, "Guide",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void LibererVueGuide()
        {
            foreach (Image image in _imagesGuide.Values) image?.Dispose();
            _imagesGuide.Clear();
            _guideView = null;
            _pageGuide = null;
            _sommaireGuide = null;
            _guideSearchBox = null;
            _boutonHautDePage = null;
        }

        /// <summary>
        /// Recherche dans le guide (même présentation que la recherche de l'historique) : filtre le sommaire et surligne
        /// les mots dans le chapitre affiché ; Entrée ouvre le premier résultat, Échap vide la recherche.
        /// </summary>
        private Panel BuildGuideSearch()
        {
            Panel wrap = new Panel { Height = 30, BackColor = Color.Transparent, Cursor = Cursors.IBeam };

            Label icone = new Label
            {
                Text = "",
                Font = new Font("Segoe MDL2 Assets", 9F),
                ForeColor = TextMuted,
                AutoSize = true,
                Location = new Point(10, 8),
                BackColor = BgWhite
            };
            wrap.Controls.Add(icone);

            TextBox box = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = BgWhite,
                ForeColor = TextDark,
                Font = new Font("Segoe UI", 9F),
                Location = new Point(32, 7),
                PlaceholderText = "Rechercher dans le guide…",
                AccessibleName = "Rechercher dans le guide",
                // Pas de focus automatique à l'ouverture (sinon bordure violette et texte d'aide masqué) : clic pour saisir.
                TabStop = false
            };
            wrap.Controls.Add(box);
            _guideSearchBox = box;

            Label effacer = new Label
            {
                Text = "",
                Font = new Font("Segoe MDL2 Assets", 8F),
                ForeColor = TextMuted,
                AutoSize = false,
                Size = new Size(24, 24),
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand,
                BackColor = BgWhite,
                Visible = false
            };
            ToolTip infoBulle = new ToolTip();
            infoBulle.SetToolTip(effacer, "Effacer la recherche");
            effacer.Disposed += (s, e) => infoBulle.Dispose();
            effacer.MouseEnter += (s, e) => effacer.ForeColor = TextDark;
            effacer.MouseLeave += (s, e) => effacer.ForeColor = TextMuted;
            effacer.Click += (s, e) => { box.Clear(); box.Focus(); };
            wrap.Controls.Add(effacer);

            void Placer()
            {
                effacer.Location = new Point(wrap.Width - effacer.Width - 4, (wrap.Height - effacer.Height) / 2);
                box.Width = Math.Max(effacer.Left - box.Left - 2, 40);
            }
            wrap.Resize += (s, e) => Placer();
            Placer();

            wrap.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = wrap.ClientRectangle;
                r.Width -= 1;
                r.Height -= 1;
                using GraphicsPath path = GraphicsHelper.CreateRoundedPath(r, 6);
                using SolidBrush fill = new SolidBrush(BgWhite);
                e.Graphics.FillPath(fill, path);
                using Pen pen = new Pen(box.Focused ? Primary : BorderLight, 1);
                e.Graphics.DrawPath(pen, path);
            };
            wrap.Click += (s, e) => box.Focus();
            icone.Click += (s, e) => box.Focus();
            box.GotFocus += (s, e) => wrap.Invalidate();
            box.LostFocus += (s, e) => wrap.Invalidate();
            box.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape && box.Text.Length > 0)
                {
                    box.Clear();
                    e.SuppressKeyPress = true;
                }
                else if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    (ChapitreGuide Chapitre, string Ancre)? premier = _sommaireGuide?.PremierResultat();
                    if (premier.HasValue && _sommaireGuide.RechercheActive)
                        OuvrirGuide(premier.Value.Chapitre, premier.Value.Ancre);
                }
            };
            box.TextChanged += (s, e) =>
            {
                effacer.Visible = box.Text.Length > 0;
                _guideRecherche = box.Text ?? "";
                _sommaireGuide?.Rechercher(_guideRecherche);
                _pageGuide?.Surligner(_guideRecherche);
            };
            return wrap;
        }

        // ─── En-tête ──────────────────────────────────────────────────────────

        /// <summary>Ajoute à l'en-tête le lien « Aide sur cette page » et le bouton « Version imprimable », à droite.</summary>
        private void AjouterCommandesGuideEnTete(Panel header)
        {
            Color lien = _dark ? AccentIcon : Primary;

            Panel aide = new Panel { Size = new Size(170, 24), BackColor = BgApp, AccessibleName = "Aide sur cette page" };
            Label glyphe = new Label
            {
                Text = "",
                Font = new Font("Segoe MDL2 Assets", 10F),
                ForeColor = lien,
                AutoSize = true,
                Location = new Point(0, 4),
                BackColor = BgApp,
                Cursor = Cursors.Hand
            };
            LinkLabel texte = new LinkLabel
            {
                Text = "Aide sur cette page",
                Font = new Font("Segoe UI", 9.5F),
                AutoSize = true,
                Location = new Point(20, 2),
                BackColor = BgApp,
                LinkColor = lien,
                ActiveLinkColor = lien,
                VisitedLinkColor = lien,
                DisabledLinkColor = TextMuted,
                LinkBehavior = LinkBehavior.HoverUnderline,
                // Comme la recherche de l'historique : pas de focus automatique au démarrage.
                TabStop = false
            };
            aide.Controls.Add(glyphe);
            aide.Controls.Add(texte);
            aide.Width = texte.Right + 2;
            void DemanderAide()
            {
                if (!aide.Enabled) return;
                string ancre = _view switch
                {
                    AppView.Exports => AncreAideExports,
                    AppView.Settings => AncreAideParametres,
                    _ => AncreAideImports
                };
                OuvrirAideGuide(ancre);
            }
            texte.LinkClicked += (s, e) => DemanderAide();
            glyphe.Click += (s, e) => DemanderAide();
            aide.EnabledChanged += (s, e) => glyphe.ForeColor = aide.Enabled ? lien : TextMuted;
            header.Controls.Add(aide);
            _lienAide = aide;

            Panel imprimable = new Panel
            {
                Size = new Size(168, 30),
                Cursor = Cursors.Hand,
                BackColor = BgApp,
                Visible = false,
                // Nom lu par les lecteurs d'écran (et par l'outil des captures du guide) : le texte est dessiné.
                AccessibleName = "Version imprimable"
            };
            imprimable.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = imprimable.ClientRectangle;
                r.Inflate(-1, -1);
                bool survol = r.Contains(imprimable.PointToClient(Cursor.Position));
                using GraphicsPath path = GraphicsHelper.CreateRoundedPath(r, 6);
                using SolidBrush fill = new SolidBrush(survol ? AccentSoft : HeaderBg);
                e.Graphics.FillPath(fill, path);
                using Pen pen = new Pen(survol ? lien : BorderLight);
                e.Graphics.DrawPath(pen, path);
                Color couleur = survol ? lien : TextDark;
                using Font gf = new Font("Segoe MDL2 Assets", 9F);
                using Font f = new Font("Segoe UI", 8.5F);
                using SolidBrush tb = new SolidBrush(couleur);
                using StringFormat sf = new() { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };
                e.Graphics.DrawString("", gf, tb, new Rectangle(r.X + 12, r.Y, 20, r.Height), sf);
                e.Graphics.DrawString("Version imprimable", f, tb, new Rectangle(r.X + 34, r.Y, r.Width - 38, r.Height), sf);
            };
            imprimable.MouseEnter += (s, e) => imprimable.Invalidate();
            imprimable.MouseLeave += (s, e) => imprimable.Invalidate();
            imprimable.Click += (s, e) => OuvrirVersionImprimable();
            header.Controls.Add(imprimable);
            _boutonImprimable = imprimable;

            void Placer()
            {
                aide.Location = new Point(header.Width - aide.Width - 32, (header.Height - aide.Height) / 2);
                imprimable.Location = new Point(header.Width - imprimable.Width - 32, (header.Height - imprimable.Height) / 2);
            }
            header.Resize += (s, e) => Placer();
            Placer();
        }

        /// <summary>Lien d'aide hors de la vue Guide, bouton « Version imprimable » dans la vue Guide.</summary>
        private void AfficherCommandesGuideEnTete(AppView view)
        {
            if (_lienAide != null) _lienAide.Visible = view != AppView.Guide;
            if (_boutonImprimable != null) _boutonImprimable.Visible = view == AppView.Guide;
        }
    }
}
