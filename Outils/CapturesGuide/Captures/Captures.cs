/*
 * ---------------------------------------------------------------------------
 * Fichier : Captures/Captures.cs
 * Rôle : Commande --captures de l'outil.
 * Responsabilité : Recréer l'environnement de démonstration et son historique fictif, jouer le scénario des captures
 *   sur un bureau Windows masqué, remplacer les images du guide, écrire la planche de contrôle et les repères de
 *   chaque capture (reperes.json, lu par --verifier pour contrôler les légendes du guide).
 * Utilité : Une seule commande refait toutes les captures du guide à l'identique.
 * Interactions : EnvironnementDemo, DonneesDemo, BureauMasque, Scenario, Planche ; dossier
 *   FlorenceDore.Connecteur.App/Guide/images du dépôt.
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Windows.Forms;
using FlorenceDore.Connecteur.App;
using FlorenceDore.Connecteur.Config;

namespace FlorenceDore.Connecteur.Outils.CapturesGuide
{
    internal static class Captures
    {
        /// <summary>Fichiers de l'application lus par l'interface (logo, icônes) : sans eux, les captures seraient fausses.</summary>
        private static readonly string[] RessourcesRequises =
        {
            Path.Combine("Fichiers", "logo.png"),
            Path.Combine("Fichiers", "altais.ico"),
            Path.Combine("UI", "Assets", "excel.png")
        };

        public static void Produire()
        {
            string depot = TrouverDepot();
            string dossierImages = Path.Combine(depot, "FlorenceDore.Connecteur.App", "Guide", "images");
            foreach (string ressource in RessourcesRequises)
                if (!File.Exists(Path.Combine(AppContext.BaseDirectory, ressource)))
                    throw new EchecOutil("Ressource de l'application absente à côté de l'outil : " + ressource + " (recompiler la solution).");

            Etape("Environnement de démonstration : " + EnvironnementDemo.Racine);
            Parametres p = EnvironnementDemo.Creer();

            Etape("Historique fictif (simulations du moteur, Sage n'est jamais ouvert)");
            HistoriqueDemo ids = DonneesDemo.Generer(p);
            EnvironnementDemo.ForcerThemeClair();

            Etape("Captures de l'interface sur un bureau Windows masqué");
            var captures = new List<Capture>();
            try
            {
                BureauMasque.Executer(CreerFenetre, f => Scenario.Jouer((MainForm)f, ids, captures), TimeSpan.FromMinutes(5));
                VerifierNoms(captures);

                Etape("Images du guide : " + dossierImages);
                string temporaire = Path.Combine(Path.GetTempPath(), "CapturesGuide-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                Directory.CreateDirectory(temporaire);
                foreach (Capture c in captures)
                    c.Enregistrer(temporaire);
                Directory.CreateDirectory(dossierImages);
                foreach (string ancienne in Directory.GetFiles(dossierImages, "*.png"))
                    File.Delete(ancienne);
                foreach (string nouvelle in Directory.GetFiles(temporaire, "*.png"))
                    File.Copy(nouvelle, Path.Combine(dossierImages, Path.GetFileName(nouvelle)));
                Directory.Delete(temporaire, true);
                EcrireReperes(captures, Verificateur.FichierReperes(depot));

                string planche = Path.Combine(AppContext.BaseDirectory, "planche.html");
                Planche.Ecrire(captures, planche,
                    captures.Count + " captures produites le " + DateTime.Now.ToString("dd/MM/yyyy à HH:mm") + " par CapturesGuide.exe "
                    + "(thème clair, fenêtre " + Scenario.TailleFenetre.Width + " × " + Scenario.TailleFenetre.Height + " à 96 ppp, zone cliente). "
                    + "Données 100 % fictives ; environnement de démonstration " + EnvironnementDemo.Racine + " ; Sage n'a pas été ouvert.");
                Etape("Planche de contrôle : " + planche);
                Console.WriteLine();
                Console.WriteLine(captures.Count + " captures produites.");
            }
            finally
            {
                foreach (Capture c in captures)
                    c.Dispose();
            }
        }

        /// <summary>Fenêtre principale réelle, placée à l'écart du coin de l'écran (position lue du pointeur : 0, 0).</summary>
        private static Form CreerFenetre()
        {
            var fenetre = new MainForm { StartPosition = FormStartPosition.Manual };
            fenetre.Location = new Point(40, 40);
            return fenetre;
        }

        /// <summary>Légendes des repères de chaque capture, dans l'ordre des numéros (fichier du dépôt, CRLF).</summary>
        private static void EcrireReperes(List<Capture> captures, string fichier)
        {
            var reperes = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (Capture c in captures)
                reperes[c.Nom] = c.Reperes.OrderBy(r => r.Numero).Select(r => r.Legende).ToList();
            var options = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
            string json = JsonSerializer.Serialize(reperes, options).Replace("\r\n", "\n").Replace("\n", "\r\n") + "\r\n";
            File.WriteAllText(fichier, json, new UTF8Encoding(false));
            Etape("Repères des captures : " + fichier);
        }

        private static void VerifierNoms(List<Capture> captures)
        {
            foreach (Capture c in captures)
                if (!System.Text.RegularExpressions.Regex.IsMatch(c.Nom, @"^\d{2}-[a-z0-9]+(-[a-z0-9]+)*\.png$"))
                    throw new EchecOutil("Nom de capture non conforme (NN-vue-sujet.png) : " + c.Nom);
            string doublon = captures.GroupBy(c => c.Nom).FirstOrDefault(g => g.Count() > 1)?.Key;
            if (doublon != null)
                throw new EchecOutil("Capture en double : " + doublon);
        }

        /// <summary>Racine du dépôt : premier dossier parent de l'outil qui contient la solution.</summary>
        public static string TrouverDepot()
        {
            for (DirectoryInfo d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "FlorenceDore.Connecteur.sln")))
                    return d.FullName;
            throw new EchecOutil("Solution FlorenceDore.Connecteur.sln introuvable au-dessus de " + AppContext.BaseDirectory + ".");
        }

        private static void Etape(string texte) => Console.WriteLine("- " + texte);
    }
}
