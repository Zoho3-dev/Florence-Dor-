/*
 * ---------------------------------------------------------------------------
 * Fichier : Verification/Verificateur.cs
 * Rôle : Commande --verifier de l'outil : contrôle automatique du guide d'utilisation.
 * Responsabilité : Lire FlorenceDore.Connecteur.App/Guide/guide.md du dépôt et vérifier : syntaxe Markdown admise,
 *   structure (7 chapitres ouverts par « En bref », version et date du préambule), images citées présentes et toutes
 *   citées, légendes identiques aux repères des captures, ancres des liens et de l'aide contextuelle, libellés en gras
 *   présents mot pour mot dans le code de l'interface, règles de l'inventaire tournées vers des sections existantes
 *   (l'inventaire lui-même est informatif : le guide court ne décrit pas tous les textes de l'interface), aucune
 *   donnée personnelle, guide incorporé à l'application identique à celui du dépôt.
 * Utilité : Une seule commande dit si le guide est juste par rapport au code ; à relancer après toute modification
 *   du guide ou de l'interface.
 * Interactions : LecteurGuide et DocumentGuide de l'application, Inventaire, reperes.json (écrit par --captures),
 *   MainForm (ancres de l'aide contextuelle, version).
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FlorenceDore.Connecteur.App;
using FlorenceDore.Connecteur.App.Models;
using FlorenceDore.Connecteur.App.Services;

namespace FlorenceDore.Connecteur.Outils.CapturesGuide
{
    internal static class Verificateur
    {
        private const int NombreDeChapitres = 7;

        private sealed class Controle
        {
            public string Titre;
            public string Bilan;
            public readonly List<string> Erreurs = new List<string>();
        }

        private static readonly List<Controle> Controles = new List<Controle>();

        /// <summary>Fichier des repères des captures (dossier de l'outil dans le dépôt), écrit par --captures.</summary>
        public static string FichierReperes(string depot) => Path.Combine(depot, "Outils", "CapturesGuide", "reperes.json");

        public static int Executer()
        {
            string depot = Captures.TrouverDepot();
            string dossierApp = Path.Combine(depot, "FlorenceDore.Connecteur.App");
            string fichierGuide = Path.Combine(dossierApp, "Guide", "guide.md");
            string dossierImages = Path.Combine(dossierApp, "Guide", "images");
            if (!File.Exists(fichierGuide))
                throw new EchecOutil("Guide introuvable : " + fichierGuide + ".");

            Console.WriteLine("Vérification de " + Path.GetRelativePath(depot, fichierGuide));
            byte[] octets = File.ReadAllBytes(fichierGuide);
            string texte = new UTF8Encoding(false, true).GetString(octets);
            DocumentGuide document = LecteurGuide.Lire(texte);
            // Gras : textes de l'interface (App) et textes du moteur qu'elle affiche (Core : noms d'imports, statuts, messages).
            List<Litteral> litteraux = Inventaire.Litteraux(dossierApp)
                .Concat(Inventaire.Litteraux(Path.Combine(depot, "FlorenceDore.Connecteur.Core"))).ToList();

            Syntaxe(document, texte);
            Structure(document);
            Images(document, dossierImages);
            Legendes(document, FichierReperes(depot));
            Ancres(document);
            Gras(document, litteraux);
            Couverture(document, Inventaire.Textes(dossierApp));
            DonneesPersonnelles(texte);
            Incorporation(octets, dossierImages);

            Console.WriteLine();
            int echecs = 0;
            foreach (Controle c in Controles)
            {
                bool ok = c.Erreurs.Count == 0;
                Console.WriteLine((ok ? "OK      " : "ÉCHEC   ") + c.Titre + (c.Bilan != null ? " — " + c.Bilan : ""));
                foreach (string erreur in c.Erreurs)
                    Console.WriteLine("          " + erreur);
                if (!ok) echecs++;
            }
            Console.WriteLine();
            Console.WriteLine(echecs == 0
                ? "Guide vérifié : aucun écart."
                : echecs + " contrôle(s) en échec sur " + Controles.Count + ".");
            return echecs == 0 ? 0 : 1;
        }

        private static Controle Nouveau(string titre)
        {
            var c = new Controle { Titre = titre };
            Controles.Add(c);
            return c;
        }

        // ─── Syntaxe et structure ───────────────────────────────────────────────

        private static void Syntaxe(DocumentGuide document, string texte)
        {
            Controle c = Nouveau("Syntaxe Markdown admise");
            c.Erreurs.AddRange(document.Anomalies.Select(a => a.ToString()));
            if (Regex.IsMatch(texte, "(?<!\r)\n"))
                c.Erreurs.Add("guide.md : fins de ligne LF trouvées (CRLF attendu, comme les fichiers voisins).");
            c.Bilan = texte.Split('\n').Length + " lignes";
        }

        private static void Structure(DocumentGuide document)
        {
            Controle c = Nouveau("Structure : " + NombreDeChapitres + " chapitres, « En bref » en tête, version et date");
            if (document.Chapitres.Count != NombreDeChapitres)
                c.Erreurs.Add(document.Chapitres.Count + " chapitres trouvés, " + NombreDeChapitres + " attendus.");
            foreach (ChapitreGuide chapitre in document.Chapitres)
                if (!(chapitre.Blocs.FirstOrDefault() is EncadreGuide { Nature: NatureEncadre.EnBref }))
                    c.Erreurs.Add("guide.md, ligne " + chapitre.Titre.Ligne + " : le chapitre « " + chapitre.Titre.Texte
                                  + " » ne commence pas par l'encadré « En bref ».");

            string preambule = string.Concat(document.Preambule.Select(s => s.Texte));
            Version version = typeof(MainForm).Assembly.GetName().Version;
            string attendu = "version " + version.Major + "." + version.Minor + " de l'application";
            if (!preambule.Contains(attendu, StringComparison.Ordinal))
                c.Erreurs.Add("Préambule : « " + attendu + " » attendu (version de l'application compilée).");
            if (!Regex.IsMatch(preambule, @"mis à jour le \d{2}/\d{2}/\d{4}"))
                c.Erreurs.Add("Préambule : date de mise à jour « mis à jour le JJ/MM/AAAA » attendue.");
            c.Bilan = document.Chapitres.Count + " chapitres, " + document.Chapitres.Sum(x => x.Sections.Count) + " sections";
        }

        // ─── Images et légendes ─────────────────────────────────────────────────

        private static void Images(DocumentGuide document, string dossierImages)
        {
            Controle c = Nouveau("Images : toutes présentes, toutes citées, PNG 96 ppp");
            List<ImageGuide> citees = document.Images.ToList();
            var fichiers = Directory.Exists(dossierImages)
                ? Directory.GetFiles(dossierImages).Select(Path.GetFileName).ToList()
                : new List<string>();
            foreach (ImageGuide image in citees.Where(i => !fichiers.Contains(i.NomFichier)))
                c.Erreurs.Add("guide.md, ligne " + image.Ligne + " : image absente du dossier Guide/images : " + image.NomFichier + ".");
            foreach (string fichier in fichiers.Where(f => citees.All(i => i.NomFichier != f)))
                c.Erreurs.Add("Image jamais citée dans le guide : " + fichier + ".");
            foreach (var doublon in citees.GroupBy(i => i.NomFichier).Where(g => g.Count() > 1))
                c.Erreurs.Add("Image citée " + doublon.Count() + " fois : " + doublon.Key + ".");
            foreach (string fichier in fichiers)
            {
                if (!Regex.IsMatch(fichier, @"^\d{2}-[a-z0-9]+(-[a-z0-9]+)*\.png$"))
                {
                    c.Erreurs.Add("Nom non conforme (NN-vue-sujet.png) : " + fichier + ".");
                    continue;
                }
                using Image image = Image.FromFile(Path.Combine(dossierImages, fichier));
                if (Math.Abs(image.HorizontalResolution - 96) > 0.5 || Math.Abs(image.VerticalResolution - 96) > 0.5)
                    c.Erreurs.Add(fichier + " : résolution " + image.HorizontalResolution + " ppp (96 attendu).");
                if (image.Width > Scenario.TailleFenetre.Width || image.Height > Scenario.TailleFenetre.Height)
                    c.Erreurs.Add(fichier + " : " + image.Width + " × " + image.Height + " dépasse la fenêtre des captures.");
            }
            c.Bilan = citees.Count + " images citées, " + fichiers.Count + " fichiers";
        }

        private static void Legendes(DocumentGuide document, string fichierReperes)
        {
            Controle c = Nouveau("Légendes : identiques aux repères des captures (reperes.json)");
            if (!File.Exists(fichierReperes))
            {
                c.Erreurs.Add("reperes.json absent : lancer CapturesGuide.exe --captures.");
                return;
            }
            var reperes = JsonSerializer.Deserialize<Dictionary<string, List<string>>>(File.ReadAllText(fichierReperes));
            int controlees = 0;
            foreach (ChapitreGuide chapitre in document.Chapitres)
            {
                for (int i = 0; i < chapitre.Blocs.Count; i++)
                {
                    if (!(chapitre.Blocs[i] is ImageGuide image)) continue;
                    if (!reperes.TryGetValue(image.NomFichier, out List<string> attendues))
                    {
                        c.Erreurs.Add("guide.md, ligne " + image.Ligne + " : " + image.NomFichier + " absente de reperes.json (capture non produite par l'outil ?).");
                        continue;
                    }
                    controlees++;
                    var liste = i + 1 < chapitre.Blocs.Count ? chapitre.Blocs[i + 1] as ListeGuide : null;
                    if (attendues.Count == 0) continue;
                    if (liste == null || !liste.Numerotee)
                    {
                        c.Erreurs.Add("guide.md, ligne " + image.Ligne + " : la capture doit être suivie de la liste numérotée de ses " + attendues.Count + " repères.");
                        continue;
                    }
                    List<string> ecrites = liste.Elements.Select(e => string.Concat(e.Segments.Select(s => s.Texte)).Trim()).ToList();
                    for (int k = 0; k < Math.Max(ecrites.Count, attendues.Count); k++)
                    {
                        string ecrite = k < ecrites.Count ? ecrites[k] : "(absente)";
                        string attendue = k < attendues.Count ? attendues[k] : "(aucun repère)";
                        if (ecrite != attendue)
                            c.Erreurs.Add("guide.md, ligne " + (k < liste.Elements.Count ? liste.Elements[k].Ligne : liste.Ligne)
                                          + " : légende " + (k + 1) + " de " + image.NomFichier + " « " + ecrite + " », repère « " + attendue + " ».");
                    }
                }
            }
            foreach (string nom in reperes.Keys.Where(n => document.Images.All(i => i.NomFichier != n)))
                c.Erreurs.Add("Capture de reperes.json jamais citée : " + nom + ".");
            c.Bilan = controlees + " captures contrôlées";
        }

        // ─── Ancres ─────────────────────────────────────────────────────────────

        private static void Ancres(DocumentGuide document)
        {
            Controle c = Nouveau("Ancres : liens internes et aide contextuelle");
            // Les liens vers une ancre inconnue sont déjà signalés par le lecteur (contrôle de syntaxe).
            foreach (var doublon in document.TousLesBlocs().OfType<TitreGuide>().GroupBy(t => t.Ancre).Where(g => g.Count() > 1))
                c.Erreurs.Add("Ancre en double « " + doublon.Key + " » : lignes " + string.Join(", ", doublon.Select(t => t.Ligne)) + ".");
            List<FieldInfo> aides = typeof(MainForm).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                .Where(f => f.IsLiteral && f.Name.StartsWith("AncreAide", StringComparison.Ordinal)).ToList();
            if (aides.Count < 3)
                c.Erreurs.Add("Ancres de l'aide contextuelle introuvables dans MainForm (AncreAide…).");
            foreach (FieldInfo champ in aides)
            {
                string ancre = (string)champ.GetRawConstantValue();
                if (!document.Ancres.ContainsKey(ancre))
                    c.Erreurs.Add("MainForm." + champ.Name + " : ancre « " + ancre + " » absente du guide.");
            }
            int liens = document.TousLesSegments().Count(s => s.Nature == NatureSegment.Lien);
            c.Bilan = document.Ancres.Count + " ancres, " + liens + " liens, " + aides.Count + " liens d'aide contextuelle";
        }

        // ─── Libellés en gras ───────────────────────────────────────────────────

        private static string Leger(string texte) =>
            (texte ?? "").Replace("\\u00A0", " ").Replace("\\u202F", " ").Replace(' ', ' ').Replace(' ', ' ').Replace('’', '\'');

        private static void Gras(DocumentGuide document, List<Litteral> litteraux)
        {
            Controle c = Nouveau("Libellés en gras présents mot pour mot dans le code (interface et textes du moteur qu'elle affiche)");
            var fragments = new List<string>();
            var modeles = new List<Regex>();
            foreach (Litteral l in litteraux)
            {
                string t = Leger(l.Texte);
                fragments.AddRange(Regex.Split(t, @"\{[^{}]*\}|\n"));
                if (t.Contains('{'))
                    modeles.Add(new Regex("^" + string.Join(".+?", Regex.Split(t, @"\{[^{}]*\}").Select(Regex.Escape)) + "$", RegexOptions.Singleline));
            }
            List<SegmentGuide> gras = document.TousLesSegments().Where(s => s.Nature == NatureSegment.Gras).ToList();
            foreach (string libelle in gras.Select(s => s.Texte).Distinct())
            {
                string l = Leger(libelle);
                if (!fragments.Any(f => f.Contains(l, StringComparison.Ordinal)) && !modeles.Any(m => m.IsMatch(l)))
                    c.Erreurs.Add("« " + libelle + " » introuvable dans les textes de FlorenceDore.Connecteur.App et .Core.");
            }
            c.Bilan = gras.Count + " passages en gras, " + gras.Select(s => s.Texte).Distinct().Count() + " libellés distincts";
        }

        // ─── Inventaire de l'interface ──────────────────────────────────────────

        /// <summary>
        /// Inventaire informatif : le guide court ne décrit pas tous les textes de l'interface. Les textes non décrits
        /// ou non classés sont listés dans inventaire.md sans faire échouer le contrôle ; seule une règle qui renvoie à
        /// une section absente du guide est une erreur (renvoi « § x.y » à mettre à jour dans Inventaire.cs).
        /// </summary>
        private static void Couverture(DocumentGuide document, List<Litteral> textes)
        {
            Controle c = Nouveau("Inventaire des textes de l'interface (informatif) : règles tournées vers des sections du guide");
            string preambule = string.Concat(document.Preambule.Select(s => s.Texte));
            string guide = Inventaire.Normaliser(preambule + " " + string.Join(" ", document.TousLesBlocs().Select(b => b.TexteBrut)));

            var sections = new Dictionary<string, string>();
            foreach (ChapitreGuide chapitre in document.Chapitres)
            {
                string numero = Regex.Match(chapitre.Titre.Texte, @"^\d+").Value;
                sections[numero] = Inventaire.Normaliser(chapitre.TexteIntroduction + " " + string.Join(" ", chapitre.Sections.Select(s => s.TexteBrut)));
                foreach (SectionGuide section in chapitre.Sections)
                    sections[Regex.Match(section.Titre.Texte, @"^\d+\.\d+").Value] = Inventaire.Normaliser(section.TexteBrut);
            }

            var table = new StringBuilder();
            var nonDecrits = new List<string>();
            int couverts = 0, exclus = 0, nonClasses = 0;
            foreach (Litteral l in textes)
            {
                string cible = Inventaire.Classer(l);
                string etat;
                if (cible == null)
                {
                    etat = "non classé";
                    nonClasses++;
                    nonDecrits.Add("- " + l + " : « " + Court(l.Texte) + " » (aucune règle dans Verification/Inventaire.cs)");
                }
                else if (cible.StartsWith(Inventaire.Exclu, StringComparison.Ordinal))
                {
                    etat = "exclu";
                    exclus++;
                }
                else
                {
                    List<string> numeros = Inventaire.Sections(cible);
                    List<string> absentes = numeros.Where(n => !sections.ContainsKey(n)).ToList();
                    if (numeros.Count == 0 || absentes.Count > 0)
                    {
                        etat = "SECTION ABSENTE";
                        c.Erreurs.Add(l + " : règle vers une section absente du guide (« " + cible + " »).");
                    }
                    else if (Inventaire.Couvert(Inventaire.TexteVisible(l), guide, string.Join(" ", numeros.Select(n => sections[n]))))
                    {
                        etat = "décrit";
                        couverts++;
                    }
                    else
                    {
                        etat = "non décrit";
                        nonDecrits.Add("- " + l + " : « " + Court(l.Texte) + " » (rattaché à " + cible + ")");
                    }
                }
                table.Append("| ").Append(l).Append(" | ").Append(Court(l.Texte).Replace("|", "\\|"))
                     .Append(" | ").Append(cible ?? "").Append(" | ").Append(etat).Append(" |\r\n");
            }
            var rapportTexte = new StringBuilder();
            rapportTexte.Append("# Inventaire des textes de l'interface (CapturesGuide --verifier)\r\n\r\n")
                .Append("Inventaire informatif : le guide court ne décrit pas tous les textes de l'interface.\r\n\r\n")
                .Append("## Textes non décrits dans le guide (").Append(nonDecrits.Count).Append(")\r\n\r\n")
                .Append(string.Join("\r\n", nonDecrits)).Append(nonDecrits.Count > 0 ? "\r\n\r\n" : "")
                .Append("## Tous les textes\r\n\r\n")
                .Append("| Fichier:ligne | Texte | Section du guide | État |\r\n| --- | --- | --- | --- |\r\n")
                .Append(table);
            string rapport = Path.Combine(AppContext.BaseDirectory, "inventaire.md");
            File.WriteAllText(rapport, rapportTexte.ToString(), new UTF8Encoding(false));
            c.Bilan = textes.Count + " textes : " + couverts + " décrits, " + exclus + " exclus avec leur raison, "
                      + (nonDecrits.Count - nonClasses) + " non décrits, " + nonClasses + " non classés (liste : " + rapport + ")";
        }

        private static string Court(string texte)
        {
            string t = texte.Replace("\n", "⏎");
            return t.Length > 110 ? t.Substring(0, 107) + "…" : t;
        }

        // ─── Données personnelles et incorporation ──────────────────────────────

        private static void DonneesPersonnelles(string texte)
        {
            Controle c = Nouveau("Aucune donnée personnelle (compte, poste, dossier utilisateur)");
            var interdits = new List<string> { @"\Users\", "/Users/" };
            if (Environment.UserName.Length >= 3) interdits.Add(Environment.UserName);
            if (Environment.MachineName.Length >= 3) interdits.Add(Environment.MachineName);
            foreach (string interdit in interdits)
                if (texte.Contains(interdit, StringComparison.OrdinalIgnoreCase))
                    c.Erreurs.Add("guide.md contient une donnée du poste ou du compte Windows (« " + (interdit.Contains('\\') || interdit.Contains('/') ? interdit : "…") + " »).");
        }

        private static void Incorporation(byte[] guideDepot, string dossierImages)
        {
            Controle c = Nouveau("Guide incorporé à l'application identique au dépôt");
            Assembly app = typeof(MainForm).Assembly;
            using (Stream flux = app.GetManifestResourceStream(LecteurGuide.RessourceGuide))
            {
                if (flux == null)
                    c.Erreurs.Add("Ressource « " + LecteurGuide.RessourceGuide + " » absente de l'application compilée.");
                else if (!Empreinte(flux).SequenceEqual(SHA256.HashData(guideDepot)))
                    c.Erreurs.Add("guide.md a changé depuis la dernière compilation : recompiler la solution.");
            }
            var incorporees = LecteurGuide.ImagesIncorporees().ToList();
            var fichiers = Directory.Exists(dossierImages) ? Directory.GetFiles(dossierImages, "*.png").ToList() : new List<string>();
            foreach (string fichier in fichiers)
            {
                string nom = Path.GetFileName(fichier);
                using Stream flux = LecteurGuide.OuvrirImage(nom);
                if (flux == null || !Empreinte(flux).SequenceEqual(SHA256.HashData(File.ReadAllBytes(fichier))))
                    c.Erreurs.Add("Image " + nom + " absente ou différente dans l'application compilée : recompiler la solution.");
            }
            foreach (string nom in incorporees.Where(n => fichiers.All(f => Path.GetFileName(f) != n)))
                c.Erreurs.Add("Image " + nom + " incorporée mais absente du dépôt : recompiler la solution.");
            c.Bilan = incorporees.Count + " images incorporées";
        }

        private static byte[] Empreinte(Stream flux)
        {
            using var copie = new MemoryStream();
            flux.CopyTo(copie);
            return SHA256.HashData(copie.ToArray());
        }
    }
}
