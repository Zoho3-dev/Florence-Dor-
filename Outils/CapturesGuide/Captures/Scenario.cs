/*
 * ---------------------------------------------------------------------------
 * Fichier : Captures/Scenario.cs
 * Rôle : Déroulé des captures du guide dans la fenêtre principale réelle.
 * Responsabilité : Ouvrir chaque vue et chaque fenêtre par le code que déclenche l'utilisateur (navigation, ouverture
 *   du détail, clic sur une tuile ou une ligne), placer les repères sur les contrôles réels, puis tout refermer. Les
 *   8 captures sont celles que cite le guide court (une ou deux par chapitre, NN = numéro du chapitre). Jamais d'import ni d'export lancé, jamais de test de connexion, jamais d'ouverture
 *   dans Sage ; aucune boîte de message ni fenêtre Windows de fichier n'est ouverte.
 * Utilité : Une capture par état utile au guide, refaite à l'identique en une commande.
 * Interactions : MainForm, RunDrawer, ErrorDetailForm, DateField de l'application ; Pilote, Prise, Photographe ;
 *   HistoriqueDemo (exécutions de démonstration à ouvrir).
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using FlorenceDore.Connecteur.App;
using FlorenceDore.Connecteur.App.Models;
using FlorenceDore.Connecteur.App.Services;
using FlorenceDore.Connecteur.App.UI;
using FlorenceDore.Connecteur.Config;
using FlorenceDore.Connecteur.Historique;

namespace FlorenceDore.Connecteur.Outils.CapturesGuide
{
    internal sealed class Scenario
    {
        /// <summary>Taille de fenêtre des captures (taille d'ouverture de l'application), à 96 ppp.</summary>
        public static readonly Size TailleFenetre = new Size(1240, 840);

        private readonly MainForm _f;
        private readonly HistoriqueDemo _ids;
        private readonly List<Capture> _captures;

        private Scenario(MainForm f, HistoriqueDemo ids, List<Capture> captures)
        {
            _f = f;
            _ids = ids;
            _captures = captures;
        }

        public static Task Jouer(MainForm f, HistoriqueDemo ids, List<Capture> captures) =>
            new Scenario(f, ids, captures).Derouler();

        private async Task Derouler()
        {
            if (_f.Size != TailleFenetre)
                throw new EchecOutil("Taille de fenêtre inattendue : " + _f.Size + " (attendu : " + TailleFenetre + ").");
            if (_f.DeviceDpi != 96)
                throw new EchecOutil("Résolution inattendue : " + _f.DeviceDpi + " ppp (attendu : 96).");
            Console.WriteLine("  Fenêtre " + _f.Width + " × " + _f.Height + " (zone cliente " + _f.ClientSize.Width + " × "
                + _f.ClientSize.Height + "), 96 ppp, écran " + Screen.PrimaryScreen.Bounds.Size + ", pointeur lu : " + Cursor.Position);
            await Pilote.Pause(800);

            await VueImports();
            await DetailImportComplet();
            await DetailSimulation();
            await VueExports();
            await VueParametres();
        }

        private void Garder(Capture capture)
        {
            _captures.Add(capture);
            Console.WriteLine("  OK " + capture.Nom + " (" + capture.Image.Width + " × " + capture.Image.Height + ", "
                + capture.Reperes.Count + " repères)");
        }

        private async Task Naviguer(string vue)
        {
            Pilote.Appeler(_f, "Navigate", Pilote.Enumeration(typeof(MainForm), "AppView", vue));
            _f.ActiveControl = null;
            await Pilote.Pause(500);
        }

        private ImportRecord Enregistrement(string id)
        {
            var historique = Pilote.Champ<List<ImportRecord>>(_f, "_history");
            return historique.FirstOrDefault(r => r.Id == id)
                ?? throw new EchecOutil("Exécution de démonstration absente de l'historique : " + id + ".");
        }

        // ─── Vue Imports (tableau de bord) ─────────────────────────────────────

        private async Task VueImports()
        {
            await Naviguer("Imports");
            Panel vue = Pilote.Champ<Panel>(_f, "_importsView");
            vue.AutoScrollPosition = Point.Empty;
            await Pilote.Pause(300);

            // 02 — fenêtre entière
            var p = new Prise(_f);
            Rectangle nav = Rectangle.Union(p.Zone(Pilote.Champ<Control>(_f, "_navImports")), p.Zone(Pilote.Champ<Control>(_f, "_navGuide")));
            p.Repere("Barre latérale : changer de vue", new Point(nav.Right - 18, nav.Top + nav.Height / 2));
            Label version = Pilote.Unique<Label>(_f, l => l.Text.StartsWith("v") && l.Text.EndsWith("· Sage V12"), "version de l'application");
            p.Repere("Version de l'application", p.Droite(version));
            p.Repere("Titre et description de la vue affichée", p.Gauche(Pilote.Champ<Label>(_f, "_headerTitle")));
            p.Repere("Aide sur cette page : ouvre le chapitre du guide", p.Gauche(Pilote.ParNomAccessible(_f, "Aide sur cette page")));
            p.Repere("Imports disponibles : une carte par import", p.Droite(Pilote.ParTexte(vue, "Imports disponibles")));
            p.Repere("Exécutions récentes : historique des traitements", p.Droite(Pilote.ParTexte(vue, "Exécutions récentes")));
            p.Repere("Pied de page : état du connecteur", p.Droite(Pilote.Champ<Label>(_f, "statusLabel")));
            Garder(p.Prendre("02-ecran-fenetre.png", "Tableau de bord (vue Imports), fenêtre entière, avec l'historique de démonstration."));

            // 03 — cartes d'import
            IList cartes = Pilote.Champ<IList>(_f, "_cartes");
            if (cartes.Count != 8)
                throw new EchecOutil("8 cartes d'import attendues, " + cartes.Count + " trouvées.");
            Card[] c = cartes.Cast<object>().Select(x => Pilote.Propriete<Card>(x, "Card")).ToArray();
            var p5 = new Prise(_f).Cadre(Photographe.Union(c.Take(4).Select(x => Pilote.Zone(x, _f))), 14);
            List<Label> libelles = c[0].Controls.OfType<Label>().ToList();
            Label derniere = Pilote.Propriete<Label>(cartes[0], "LastRun");
            Control bouton = Pilote.Propriete<FlatButton>(cartes[0], "Button");
            Rectangle zb = p5.Zone(bouton);
            p5.Repere("Import complet : tous les onglets, dans l'ordre imposé", p5.ApresTexte(libelles[0]));
            p5.Repere("Ce que fait l'import", p5.ApresTexte(libelles[1]));
            p5.Repere("Fichier attendu (onglet lu, pour les autres cartes)", p5.ApresTexte(libelles[2]));
            p5.Repere("Dernier lancement : en vert s'il a réussi, en rouge sinon", p5.Gauche(derniere));
            p5.Repere("Lancer l'import", new Point(zb.Right - 22, zb.Top + zb.Height / 2));
            p5.Repere("Carte d'un seul onglet (ici Familles clients)", p5.ApresTexte(c[1].Controls.OfType<Label>().First()));
            Garder(p5.Prendre("03-imports-cartes.png", "Tableau de bord, première ligne des cartes d'import."));
        }

        // ─── Détail d'une exécution ────────────────────────────────────────────

        private async Task<RunDrawer> OuvrirDetail(ImportRecord rec, string description)
        {
            Form fenetre = await Pilote.OuvrirModale(_f, () => Pilote.Appeler(_f, "OpenRunDrawer", rec), x => x is RunDrawer, description);
            fenetre.ActiveControl = null;
            await Pilote.Pause(300);
            return (RunDrawer)fenetre;
        }

        private async Task DetailImportComplet()
        {
            ImportRecord rec = Enregistrement(_ids.ImportComplet);
            RunDrawer d = await OuvrirDetail(rec, "détail de l'import complet");
            var tuiles = Pilote.Champ<Dictionary<StatFilter, Panel>>(d, "_metricTiles");

            // 04 — vue d'ensemble
            var p = new Prise(d);
            p.Repere("Type d'import, fichier et date de l'exécution", p.ApresTexte(Pilote.Unique<Label>(d, l => l.Text == rec.Import, "titre du détail")));
            p.Repere("Compteurs par statut : un clic filtre la liste", Prise.DansCoin(p.Zone(tuiles[StatFilter.All])));
            TextBox recherche = Pilote.Champ<TextBox>(d, "_searchBox");
            Rectangle zr = p.Zone(recherche);
            p.Repere("Rechercher dans les lignes", new Point(zr.Left + Prise.LargeurTexte(recherche.PlaceholderText, recherche.Font) + 18, zr.Top + zr.Height / 2));
            p.Repere("Nombre de lignes affichées", p.Gauche(Pilote.Champ<Label>(d, "_countLabel"), 14));
            p.Repere("Toutes les erreurs du traitement", Prise.Coin(p.Zone(Pilote.ParNomAccessible(d, "Erreurs"))));
            p.Repere("Choisir les colonnes", Prise.Coin(p.Zone(Pilote.ParNomAccessible(d, "Colonnes"))));
            p.Repere("Exporter les lignes retenues (CSV)",Prise.Coin(p.Zone(Pilote.ParNomAccessible(d, "Exporter"))));
            p.Repere("Statut de la ligne", ApresEnTete(d, p, "Statut"));
            p.Repere("Raison d'un rejet", ApresEnTete(d, p, "Raison"));
            Panel pages = Pilote.Champ<Panel>(d, "_pagerBar");
            if (!pages.Visible)
                throw new EchecOutil("04-detail-vue-ensemble : la pagination devrait être affichée.");
            p.Repere("Pages : lignes affichées, page choisie, flèches", p.Gauche(Pilote.Champ<Label>(d, "_pageLabel"), 14));
            p.Repere("Fermer le détail (ou touche Échap)", p.Gauche(Pilote.ParNomAccessible(d, "Fermer"), 14));
            Garder(p.Prendre("04-detail-vue-ensemble.png", "Détail de l'import complet de démonstration (import réel fictif)."));

            await Pilote.Fermer(d);
        }

        private async Task DetailSimulation()
        {
            ImportRecord rec = Enregistrement(_ids.Simulation);
            RunDrawer d = await OuvrirDetail(rec, "détail de la simulation");
            var tuiles = Pilote.Champ<Dictionary<StatFilter, Panel>>(d, "_metricTiles");
            Pilote.Cliquer(tuiles[StatFilter.Error]);
            await Pilote.Pause(300);

            // 04 — erreur d'une ligne
            int index = await AmenerLigne(d, l => l.Status == ImportRowStatus.Error, "ligne en erreur");
            Form dlg = await CliquerLigne(d, index, "Erreur — ligne");
            TextBox texte = Pilote.Unique<TextBox>(dlg, t => t.Multiline, "texte de la fenêtre");
            var p = new Prise(dlg);
            p.Repere("Numéro de la ligne dans l'onglet du fichier", p.ApresTexte(dlg.Controls.OfType<Label>().First()));
            p.Repere("Raison du rejet", ApresParagraphe(p, texte, 0));
            p.Repere("Fermer", p.Gauche(Pilote.Unique<Button>(dlg, b => b.Text == "Fermer", "bouton Fermer"), 14));
            Garder(p.Prendre("04-detail-erreur-ligne.png", "Fenêtre ouverte par un clic sur une ligne en erreur (simulation de démonstration)."));
            await Pilote.Fermer(dlg);

            await Pilote.Fermer(d);
        }

        /// <summary>Position juste après le libellé (en majuscules) d'un en-tête de colonne du détail.</summary>
        private static Point ApresEnTete(RunDrawer d, Prise p, string libelle)
        {
            Panel entete = Pilote.Champ<Panel>(d, "_tableHeader");
            int[] largeurs = (int[])Pilote.Appeler(d, "GetColumnWidths", entete.ClientSize.Width);
            string[] libelles = (string[])Pilote.Appeler(d, "BuildHeaderLabels");
            int i = Array.IndexOf(libelles, libelle);
            if (i < 0)
                throw new EchecOutil("Colonne absente du détail : " + libelle + ".");
            int x = largeurs.Take(i).Sum() + Pilote.Constante(typeof(RunDrawer), "PadCol");
            Font police = Pilote.ChampStatique<Font>(typeof(RunDrawer), "LabelFont");
            Rectangle z = p.Zone(entete);
            return new Point(z.Left + x + Prise.LargeurTexte(libelle.ToUpperInvariant(), police) + 16, z.Top + z.Height / 2);
        }

        /// <summary>Affiche la page de la première ligne qui répond au critère ; renvoie sa position dans la page.</summary>
        private static async Task<int> AmenerLigne(RunDrawer d, Func<ImportRowResult, bool> critere, string description)
        {
            try
            {
                return (await AmenerLignes(d, critere))[0];
            }
            catch (EchecOutil)
            {
                throw new EchecOutil("Ligne introuvable dans le détail : " + description + ".");
            }
        }

        /// <summary>
        /// Affiche la première page où chaque critère a une ligne ; renvoie, pour chaque critère, la position de sa
        /// première ligne dans cette page.
        /// </summary>
        private static async Task<int[]> AmenerLignes(RunDrawer d, params Func<ImportRowResult, bool>[] criteres)
        {
            var lignes = Pilote.Champ<List<ImportRowResult>>(d, "_visibleRows");
            int taille = Pilote.Champ<int>(d, "_pageSize");
            int pages = (lignes.Count + taille - 1) / taille;
            for (int page = 0; page < pages; page++)
            {
                List<ImportRowResult> contenu = lignes.Skip(page * taille).Take(taille).ToList();
                int[] positions = criteres.Select(c => contenu.FindIndex(l => c(l))).ToArray();
                if (positions.All(i => i >= 0))
                {
                    if (page != Pilote.Champ<int>(d, "_currentPage"))
                    {
                        Pilote.Appeler(d, "GoToPage", page);
                        await Pilote.Pause(200);
                    }
                    return positions;
                }
            }
            throw new EchecOutil("Aucune page du détail ne contient les lignes attendues.");
        }

        /// <summary>Clic gauche sur une ligne de la page affichée (même gestionnaire que la souris) : ouvre sa fenêtre.</summary>
        private static Task<Form> CliquerLigne(RunDrawer d, int indexPage, string description)
        {
            Panel corps = Pilote.Champ<Panel>(d, "_tableBody");
            int hauteur = Pilote.Constante(typeof(RunDrawer), "RowHeight");
            var clic = new MouseEventArgs(MouseButtons.Left, 1, 24, indexPage * hauteur + hauteur / 2, 0);
            return Pilote.OuvrirModale(d, () => Pilote.Appeler(d, "TableBody_MouseClick", corps, clic),
                f => f.GetType().Name == "ErrorDetailForm", description);
        }

        /// <summary>
        /// Position juste après la fin d'un paragraphe de la zone de texte (sa dernière ligne, qui doit être visible).
        /// Si cette ligne est pleine, la pastille se place sous sa fin, sur la ligne vide qui suit : jamais sur le texte.
        /// </summary>
        private static Point ApresParagraphe(Prise p, TextBox texte, int debut)
        {
            string separateur = Environment.NewLine + Environment.NewLine;
            int fin = texte.Text.IndexOf(separateur, debut, StringComparison.Ordinal);
            if (fin < 0) fin = texte.TextLength;
            while (fin > debut && char.IsWhiteSpace(texte.Text[fin - 1])) fin--;
            int derniere = texte.GetLineFromCharIndex(fin - 1);
            int debutLigne = Math.Max(debut, texte.GetFirstCharIndexFromLine(derniere));
            string fragment = texte.Text.Substring(debutLigne, fin - debutLigne);
            Point position = texte.GetPositionFromCharIndex(debutLigne);
            int hauteur = texte.Font.Height;
            if (position.Y < 0 || position.Y > texte.ClientSize.Height - hauteur)
                throw new EchecOutil("Fin de paragraphe hors de la zone visible : « " + fragment + " ».");
            Rectangle z = p.Zone(texte);
            int maximum = z.Right - SystemInformation.VerticalScrollBarWidth - 18;
            int x = z.Left + position.X + Prise.LargeurTexte(fragment, texte.Font) + 20;
            int y = z.Top + position.Y + hauteur / 2;
            if (x <= maximum)
                return new Point(x, y);
            if (position.Y + 2 * hauteur > texte.ClientSize.Height)
                throw new EchecOutil("Pas de place pour le repère après le paragraphe « " + fragment + " ».");
            return new Point(maximum, y + hauteur);
        }

        // ─── Vue Exports ───────────────────────────────────────────────────────

        private async Task VueExports()
        {
            await Naviguer("Exports");
            Panel vue = Pilote.Champ<Panel>(_f, "_exportView");
            vue.AutoScrollPosition = Point.Empty;
            await Pilote.Pause(300);

            // 05 — carte des factures
            DateField du = Pilote.Champ<DateField>(_f, "_facturesDu");
            DateField au = Pilote.Champ<DateField>(_f, "_facturesAu");
            FlatButton generer = Pilote.Champ<FlatButton>(_f, "_facturesBouton");
            Card carte = Pilote.Ancetre<Card>(generer);
            var p = new Prise(_f).Cadre(Pilote.Zone(carte, _f), 12);
            p.Repere("Ouvrir le dossier d'export", p.Gauche(Pilote.ParNomAccessible(vue, "Ouvrir le dossier d'export")));
            p.Repere("Début de la période (Du)", Prise.Coin(p.Zone(du)));
            p.Repere("Fin de la période (au)", Prise.Coin(p.Zone(au)));
            p.Repere("Date du dernier export", p.AvantTexte(Pilote.Champ<Label>(_f, "_facturesDernier")));
            p.Repere("Période proposée par défaut", p.ApresTexte(Pilote.Champ<Label>(_f, "_facturesInfo")));
            p.Repere("Générer l'export", p.Gauche(generer));
            Garder(p.Prendre("05-exports-factures.png", "Vue Exports, carte de l'export des factures (dernier export de démonstration)."));

            // 05 — fichiers renvoyés à l'ERP
            Control section = Pilote.ParTexte(vue, "Exécutions récentes").Parent;
            await Pilote.Defiler(vue, section, 16);
            object table = Pilote.Champ<object>(_f, "_exportTable");
            FlowLayoutPanel liste = Pilote.Champ<FlowLayoutPanel>(table, "_list");
            Panel ligneAuto = LigneParFichier(liste, ImportHistoryStore.Get(_ids.Automatique));
            Panel ligneExport = LigneParFichier(liste, ImportHistoryStore.Get(_ids.ExportFactures));
            Panel premiere = liste.Controls.OfType<Panel>().First();
            if (!(premiere.Controls[LigneExcel] is Panel))
                throw new EchecOutil("05-exports-fichiers-retour : icône Excel absente (UI\\Assets\\excel.png).");
            var p3 = new Prise(_f).Cadre(Pilote.Zone(section, _f), 12);
            p3.Repere("Fichier retour d'un import", p3.ApresTexte(ligneAuto.Controls[LigneNom]));
            p3.Repere("Fichier de l'export des factures (manuel ou automatique)", p3.ApresTexte(ligneExport.Controls[LigneFichier]));
            p3.Repere("Supprimer de l'historique", Prise.Coin(p3.Zone(premiere.Controls[LigneSupprimer])));
            p3.Repere("Ouvrir le fichier dans Excel", Prise.Coin(p3.Zone(premiere.Controls[LigneExcel])));
            Garder(p3.Prendre("05-exports-fichiers-retour.png", Appellations.Texte("Vue Exports, « Exécutions récentes » : fichiers renvoyés à {ERP} (démonstration).")));

            vue.AutoScrollPosition = Point.Empty;
        }

        // Contrôles d'une ligne de la vue Exports, dans l'ordre d'ajout de HistoryRowBuilder.Create (pas de colonne
        // d'action dans cette vue) : 0 icône, 1 statut, 2 supprimer, 3 Excel, 4 nom, 5 fichier.
        private const int LigneSupprimer = 2;
        private const int LigneExcel = 3;
        private const int LigneNom = 4;
        private const int LigneFichier = 5;

        /// <summary>Ligne de l'historique des exports dont le fichier affiché est celui du traitement.</summary>
        private static Panel LigneParFichier(FlowLayoutPanel liste, EntreeHistorique entree)
        {
            if (entree == null)
                throw new EchecOutil("Traitement de démonstration absent de l'historique.");
            string nom = Path.GetFileName(string.IsNullOrEmpty(entree.FichierRetourSortie) ? entree.FichierRetour : entree.FichierRetourSortie);
            List<Panel> lignes = liste.Controls.OfType<Panel>()
                .Where(l => l.Controls.Count > LigneFichier && l.Controls[LigneFichier].Text.StartsWith(nom, StringComparison.Ordinal))
                .ToList();
            if (lignes.Count != 1)
                throw new EchecOutil("Fichier retour introuvable ou en double dans la vue Exports : " + nom + ".");
            return lignes[0];
        }

        // ─── Vue Paramètres ────────────────────────────────────────────────────

        private async Task VueParametres()
        {
            await Naviguer("Settings");
            Panel vue = Pilote.Champ<Panel>(_f, "_settingsView");

            await CarteDeChamps(vue, "Connexion Sage", "06-parametres-connexion-sage.png",
                "Paramètres, carte Connexion Sage (bases de démonstration).",
                ("Base comptable (.mae)", "Base comptable (.mae)"),
                ("Base commerciale (.gcm)", "Base commerciale (.gcm)"),
                ("Utilisateur Sage", "Utilisateur Sage"),
                ("Mot de passe", "Mot de passe (chiffré sur ce poste)"),
                ("Tester la connexion", "Tester la connexion"));

            // 07 — assistance Altaïs
            Card altais = Pilote.Ancetre<Card>(Pilote.ParTexte(vue, "Connecteur réalisé par ALTAÏS"));
            await Pilote.Defiler(vue, altais, 16);
            var p7 = new Prise(_f).Cadre(Pilote.Zone(altais, _f), 12);
            p7.Repere("Centre d'aide Altaïs", p7.Droite(Pilote.ParTexte(altais, "Centre d'aide — help.altais.fr")));
            p7.Repere("Téléphone de l'assistance", p7.Droite(Pilote.ParTexte(altais, "02 38 72 50 50")));
            Garder(p7.Prendre("07-assistance-altais.png", "Paramètres, carte Altaïs."));
        }

        /// <summary>
        /// Capture d'une carte de formulaire des paramètres : une pastille après chaque libellé de champ (ou à côté du
        /// bouton nommé). « Parcourir… » vise le bouton du premier champ.
        /// </summary>
        private async Task<Card> CarteDeChamps(Panel vue, string titre, string nom, string description, params (string Texte, string Legende)[] elements)
        {
            Card carte = Pilote.Ancetre<Card>(Pilote.ParTexte(vue, titre));
            await Pilote.Defiler(vue, carte, 16);
            var p = new Prise(_f).Cadre(Pilote.Zone(carte, _f), 12);
            foreach ((string texte, string legende) in elements)
            {
                Control cible = Pilote.Descendants(carte).Where(c => c.Visible && c.Text == texte).FirstOrDefault()
                    ?? throw new EchecOutil(nom + " : « " + texte + " » introuvable.");
                p.Repere(legende, cible is FlatButton
                    ? (texte == "Parcourir…" ? Prise.Coin(p.Zone(cible)) : p.Droite(cible, 16))
                    : p.ApresTexte(cible));
            }
            Garder(p.Prendre(nom, description));
            return carte;
        }
    }
}
