/*
 * ---------------------------------------------------------------------------
 * Fichier : Captures/ControleEcran.cs
 * Rôle : Commande --controler de l'outil : contrôle à l'écran de la vue Guide, sur un bureau Windows masqué.
 * Responsabilité : Dans la fenêtre principale réelle, en thème clair puis sombre, à la taille minimale (1080 × 720)
 *   puis agrandie en plein écran : ouvrir chaque vue (non-régression), suivre le lien « Aide sur cette page » de
 *   chaque vue, chercher dans le guide (avec et sans résultat), faire défiler puis revenir par « Haut de page »,
 *   agrandir une image par un clic dans la page, et produire la version imprimable (HTML écrit à côté des images
 *   de contrôle, sans ouvrir de navigateur). Chaque étape est vérifiée ; un écart arrête l'outil.
 * Utilité : Contrôle reproductible du rendu et du fonctionnement de la vue Guide, sans clic réel ni fenêtre visible.
 * Interactions : MainForm, PageGuide, SommaireGuide, FenetreImageGuide et GuideImprimable de l'application (par
 *   réflexion pour les membres privés) ; Pilote, Photographe, Planche, BureauMasque, EnvironnementDemo.
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using FlorenceDore.Connecteur.App;
using FlorenceDore.Connecteur.App.Models;
using FlorenceDore.Connecteur.Config;

namespace FlorenceDore.Connecteur.Outils.CapturesGuide
{
    internal sealed class ControleEcran
    {
        private const BindingFlags Membres = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        /// <summary>Dossier des images de contrôle (dossier temporaire de l'utilisateur, hors du dépôt).</summary>
        public static string Dossier => Path.Combine(Path.GetTempPath(), "CapturesGuide-controle");

        private readonly MainForm _f;
        private readonly List<Capture> _captures;
        private readonly List<string> _journal = new List<string>();
        private string _prefixe = "";
        /// <summary>Version imprimable produite pendant le contrôle, écrite avec les images une fois le dossier refait.</summary>
        private string _versionImprimable;

        private ControleEcran(MainForm f, List<Capture> captures)
        {
            _f = f;
            _captures = captures;
        }

        public static void Produire()
        {
            Console.WriteLine("- Environnement de démonstration : " + EnvironnementDemo.Racine);
            Parametres p = EnvironnementDemo.Creer();
            DonneesDemo.Generer(p);
            EnvironnementDemo.ForcerThemeClair();

            var captures = new List<Capture>();
            try
            {
                Console.WriteLine("- Contrôle de la vue Guide sur un bureau Windows masqué");
                ControleEcran controle = null;
                BureauMasque.Executer(CreerFenetre, f =>
                {
                    controle = new ControleEcran((MainForm)f, captures);
                    return controle.Derouler();
                }, TimeSpan.FromMinutes(6));

                if (Directory.Exists(Dossier))
                    Directory.Delete(Dossier, true);
                Directory.CreateDirectory(Dossier);
                foreach (Capture c in captures)
                    c.Enregistrer(Dossier);
                string imprimable = Path.Combine(Dossier, Appellations.Texte("Guide-{PREFIXE}.html"));
                File.WriteAllText(imprimable, controle._versionImprimable, new UTF8Encoding(false));
                string planche = Path.Combine(AppContext.BaseDirectory, "controle.html");
                Planche.Ecrire(captures, planche,
                    captures.Count + " images de contrôle produites le " + DateTime.Now.ToString("dd/MM/yyyy à HH:mm")
                    + " par CapturesGuide.exe --controler (fenêtre réelle, thèmes clair et sombre, 1080 × 720 et plein écran). "
                    + "Vérifications : " + string.Join(" ; ", controle._journal) + ".");
                Console.WriteLine("- Images de contrôle : " + Dossier);
                Console.WriteLine("- Version imprimable (à ouvrir dans un navigateur) : " + imprimable);
                Console.WriteLine("- Planche de contrôle : " + planche);
                Console.WriteLine();
                Console.WriteLine(controle._journal.Count + " vérifications réussies, " + captures.Count + " images.");
            }
            finally
            {
                foreach (Capture c in captures)
                    c.Dispose();
                EnvironnementDemo.ForcerThemeClair();
            }
        }

        private static Form CreerFenetre()
        {
            var fenetre = new MainForm { StartPosition = FormStartPosition.Manual };
            fenetre.Location = new Point(40, 40);
            return fenetre;
        }

        private async Task Derouler()
        {
            await Pilote.Pause(800);
            foreach (string theme in new[] { "light", "dark" })
            {
                if (theme == "dark")
                    await Theme("dark");
                foreach (bool pleinEcran in new[] { false, true })
                {
                    await Taille(pleinEcran);
                    _prefixe = (theme == "dark" ? "sombre" : "clair") + "-" + (pleinEcran ? "plein-ecran" : "1080x720");
                    await AutresVues();
                    await AideContextuelle();
                    await Recherche();
                    await HautDePage();
                    await Agrandissement();
                }
            }
            VersionImprimable();
            await Taille(false);
            await Theme("light");
        }

        // ─── Outils ────────────────────────────────────────────────────────────

        private void Verifier(bool condition, string description)
        {
            if (!condition)
                throw new EchecOutil("Contrôle à l'écran (" + _prefixe + ") : " + description + ".");
        }

        private void Noter(string verification)
        {
            string ligne = _prefixe + " : " + verification;
            _journal.Add(ligne);
            Console.WriteLine("  OK " + ligne);
        }

        private void Photographier(string sujet, string description, Form fenetre = null)
        {
            Form cible = fenetre ?? _f;
            var capture = new Capture(_prefixe + "-" + sujet + ".png", description, Photographe.ZoneCliente(cible), Array.Empty<Repere>());
            _captures.Add(capture);
        }

        private async Task Naviguer(string vue)
        {
            Pilote.Appeler(_f, "Navigate", Pilote.Enumeration(typeof(MainForm), "AppView", vue));
            _f.ActiveControl = null;
            await Pilote.Pause(500);
        }

        private string VueCourante() => Pilote.Champ<object>(_f, "_view").ToString();

        private Control Page() => Pilote.Champ<Control>(_f, "_pageGuide");

        private string AncreChapitre()
        {
            object chapitre = Pilote.Propriete<object>(Page(), "Chapitre");
            Verifier(chapitre != null, "aucun chapitre affiché dans la vue Guide");
            return ((ChapitreGuide)chapitre).Titre.Ancre;
        }

        private int Position() => Pilote.Propriete<int>(Page(), "Position");

        private async Task Theme(string mode)
        {
            Pilote.Appeler(_f, "ApplyTheme", mode);
            await Pilote.Pause(1500);
            bool sombre = Pilote.Champ<bool>(_f, "_dark");
            Verifier(sombre == (mode == "dark"), "le thème « " + mode + " » n'est pas appliqué");
        }

        private async Task Taille(bool pleinEcran)
        {
            if (pleinEcran)
            {
                _f.WindowState = FormWindowState.Maximized;
            }
            else
            {
                _f.WindowState = FormWindowState.Normal;
                _f.Size = _f.MinimumSize;
            }
            await Pilote.Pause(900);
            if (!pleinEcran)
                Verifier(_f.Size == new Size(1080, 720), "taille minimale attendue 1080 × 720, obtenue " + _f.Size);
        }

        // ─── Étapes ────────────────────────────────────────────────────────────

        private async Task AutresVues()
        {
            foreach ((string vue, string sujet) in new[] { ("Imports", "imports"), ("Exports", "exports"), ("Settings", "parametres") })
            {
                await Naviguer(vue);
                Verifier(VueCourante() == vue, "la vue " + vue + " ne s'affiche pas");
                Control lien = Pilote.ParNomAccessible(_f, "Aide sur cette page");
                Verifier(lien.Visible && lien.Enabled, "lien « Aide sur cette page » absent de la vue " + vue);
                Photographier(sujet, "Vue " + vue + " (non-régression), lien « Aide sur cette page » dans l'en-tête.");
            }
            Noter("vues Imports, Exports et Paramètres affichées avec le lien d'aide");
        }

        private async Task AideContextuelle()
        {
            foreach ((string vue, string champ) in new[] { ("Imports", "AncreAideImports"), ("Exports", "AncreAideExports"), ("Settings", "AncreAideParametres") })
            {
                await Naviguer(vue);
                LinkLabel lien = Pilote.Unique<LinkLabel>(_f, l => l.Text == "Aide sur cette page", "lien « Aide sur cette page »");
                // Clic sur le lien par son gestionnaire (LinkClicked), comme un clic de l'utilisateur.
                typeof(LinkLabel).GetMethod("OnLinkClicked", Membres)
                    .Invoke(lien, new object[] { new LinkLabelLinkClickedEventArgs(lien.Links[0]) });
                _f.ActiveControl = null;
                await Pilote.Pause(600);
                string attendue = (string)typeof(MainForm).GetField(champ, BindingFlags.Static | BindingFlags.NonPublic).GetRawConstantValue();
                Verifier(VueCourante() == "Guide", "le lien d'aide de la vue " + vue + " n'ouvre pas la vue Guide");
                Verifier(AncreChapitre() == attendue, "aide de la vue " + vue + " : chapitre « " + AncreChapitre() + " » au lieu de « " + attendue + " »");
                Verifier(Position() == 0, "aide de la vue " + vue + " : le chapitre ne s'ouvre pas en haut");
                Control imprimable = Pilote.ParNomAccessible(_f, "Version imprimable");
                Verifier(imprimable.Visible, "bouton « Version imprimable » absent de l'en-tête de la vue Guide");
                Photographier("aide-" + (vue == "Settings" ? "parametres" : vue.ToLowerInvariant()),
                    "Vue Guide ouverte par « Aide sur cette page » depuis la vue " + vue + " : chapitre « " + attendue + " ».");
            }
            Noter("aide contextuelle : Imports → 3, Exports → 5, Paramètres → 6, bouton « Version imprimable » affiché");
        }

        private async Task Recherche()
        {
            TextBox zone = Pilote.Champ<TextBox>(_f, "_guideSearchBox");
            Control sommaire = Pilote.Champ<Control>(_f, "_sommaireGuide");

            zone.Text = "rejet";
            await Pilote.Pause(400);
            int trouves = Pilote.Propriete<int>(sommaire, "NombreResultats");
            Verifier(trouves > 1, "la recherche « rejet » ne trouve rien");
            Photographier("recherche", "Recherche « rejet » : sommaire filtré (" + trouves + " entrées), mots surlignés dans le chapitre.");

            zone.Text = "zzzz";
            await Pilote.Pause(400);
            Verifier(Pilote.Propriete<int>(sommaire, "NombreResultats") == 0, "la recherche « zzzz » devrait ne rien trouver");
            Photographier("recherche-vide", "Recherche sans résultat : « Aucune section ne contient « zzzz ». ».");

            zone.Text = "";
            await Pilote.Pause(400);
            Verifier(!Pilote.Propriete<bool>(sommaire, "RechercheActive"), "la recherche ne s'efface pas");
            Noter("recherche : « rejet » → " + trouves + " entrées, « zzzz » → aucune, effacement");
        }

        /// <summary>Chapitre le plus long du guide court (deux captures) : il dépasse la hauteur de la page, même en plein écran.</summary>
        private const string AncreChapitreLong = "4-lire-le-resultat-et-corriger-un-rejet";

        private async Task HautDePage()
        {
            Control page = Page();
            object document = Pilote.ChampStatique<object>(typeof(MainForm), "_documentGuide");
            Pilote.Appeler(_f, "OuvrirGuide", Pilote.Appeler(document, "ChapitreDe", AncreChapitreLong), AncreChapitreLong);
            await Pilote.Pause(500);
            Pilote.Appeler(page, "Defiler", 1200);
            await Pilote.Pause(400);
            Verifier(Position() > 300, "la page du guide ne défile pas");
            Control bouton = Pilote.ParNomAccessible(_f, "Haut de page");
            Verifier(bouton.Visible, "bouton « Haut de page » absent après défilement");
            Photographier("haut-de-page", "Chapitre défilé : bouton « Haut de page » en bas à droite, section en cours marquée dans le sommaire.");
            Pilote.Cliquer(bouton);
            await Pilote.Pause(400);
            Verifier(Position() == 0, "« Haut de page » ne ramène pas en haut du chapitre");
            Verifier(!bouton.Visible, "« Haut de page » reste affiché en haut du chapitre");
            Noter("défilement puis « Haut de page »");
        }

        private async Task Agrandissement()
        {
            // Chapitre 4, section 4.1 : une capture suit le premier paragraphe.
            Control page = Page();
            object document = Pilote.ChampStatique<object>(typeof(MainForm), "_documentGuide");
            const string ancre = "4-1-lire-le-detail";
            Pilote.Appeler(_f, "OuvrirGuide", Pilote.Appeler(document, "ChapitreDe", ancre), ancre);
            await Pilote.Pause(500);
            Rectangle image = Pilote.Propriete<Rectangle>(page, "ZonePremiereImageVisible");
            Verifier(!image.IsEmpty, "aucune image visible en section 4.1");
            Point centre = new Point(image.Left + image.Width / 2, image.Top + image.Height / 2);
            MethodInfo onMouseClick = typeof(Control).GetMethod("OnMouseClick", Membres);
            Form fenetre = await Pilote.OuvrirModale(_f,
                () => onMouseClick.Invoke(page, new object[] { new MouseEventArgs(MouseButtons.Left, 1, centre.X, centre.Y, 0) }),
                f => f.GetType().Name == "FenetreImageGuide", "image à 100 %");
            Rectangle ecran = Screen.FromControl(_f).WorkingArea;
            Verifier(fenetre.Width <= ecran.Width && fenetre.Height <= ecran.Height, "la fenêtre de l'image dépasse l'écran");
            PictureBox vue = Pilote.Unique<PictureBox>(fenetre, x => true, "image de la fenêtre");
            Verifier(vue.Image != null && vue.Width >= vue.Image.Width, "l'image n'est pas affichée à 100 %");
            Photographier("image-100", "Image ouverte à 100 % par un clic dans la page (« " + fenetre.Text + " »).", fenetre);
            await Pilote.Fermer(fenetre);
            Verifier(vue.Image != null, "image libérée à la fermeture de la fenêtre (elle reste dans le cache de la vue)");
            Noter("clic sur une image → fenêtre à 100 % (" + vue.Image.Width + " × " + vue.Image.Height + "), fermeture");
        }

        private void VersionImprimable()
        {
            _prefixe = "version-imprimable";
            Type type = typeof(MainForm).Assembly.GetType("FlorenceDore.Connecteur.App.Services.GuideImprimable", true);
            object document = Pilote.ChampStatique<object>(typeof(MainForm), "_documentGuide");
            string html = (string)type.GetMethod("Html", BindingFlags.Static | BindingFlags.Public).Invoke(null, new[] { document });
            var guide = (DocumentGuide)document;
            int chapitres = Regex.Matches(html, "<section class=\"chapitre\">").Count;
            int images = Regex.Matches(html, "src=\"data:image/png;base64,").Count;
            Verifier(chapitres == guide.Chapitres.Count, chapitres + " chapitres dans la version imprimable");
            Verifier(images == guide.Images.Count(), images + " images incorporées sur " + guide.Images.Count());
            // Le marqueur, pas le texte : le guide pourrait citer lui-même le message « Image introuvable : … ».
            Verifier(!html.Contains("<p class=\"manque\">"), "image manquante dans la version imprimable");
            Verifier(html.Contains("onclick=\"window.print()\">Imprimer</button>"), "bouton « Imprimer » absent");
            _versionImprimable = html;
            Noter(chapitres + " chapitres, " + images + " images incorporées, bouton « Imprimer » (" + html.Length / 1024 + " Ko)");
        }
    }
}
