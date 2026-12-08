/*
 * ---------------------------------------------------------------------------
 * Fichier : Services/LecteurGuide.cs
 * Rôle : Lecture du guide d'utilisation (Guide/guide.md, ressource incorporée) en un DocumentGuide.
 * Responsabilité : Reconnaître la syntaxe Markdown restreinte du guide, relever tout écart avec sa ligne, calculer
 *   les ancres des titres et fournir les images incorporées.
 * Utilité : Le guide s'écrit en Markdown lisible ; l'application l'affiche sans navigateur ni paquet.
 * Interactions : DocumentGuide (modèle produit), MainForm.Guide (affichage), GuideImprimable (HTML),
 *   outil CapturesGuide (commande --verifier, qui refuse tout écart).
 *
 * Syntaxe permise (tout le reste est signalé dans DocumentGuide.Anomalies) :
 *   - Préambule : un paragraphe avant le premier titre (version de l'application et date de mise à jour).
 *   - Titres : « # 3. Chapitre », « ## 3.2 Section » (numérotation suivie), « ### Sous-section ». Texte simple.
 *   - Paragraphes : lignes consécutives, réunies en un paragraphe ; une ligne vide les sépare.
 *   - Listes : « - élément » ou « 1. étape » (numéros suivis à partir de 1), un élément par ligne ;
 *     sous-puces « - » en retrait de deux espaces. Une ligne vide termine la liste. Deux listes numérotées
 *     ne se suivent pas : une phrase les sépare.
 *   - Encadrés : première ligne « > **En bref** », « > **Bon à savoir** » ou « > **Attention** », puis des lignes
 *     « > texte » ou « > - élément ».
 *   - Images : « ![légende](images/nom-en-minuscules.png) » seule sur sa ligne.
 *   - Dans le texte : **libellé de l'interface** (gras) et [texte](#ancre) (lien vers un titre du guide).
 *     Ancre = titre en minuscules, sans accents, chaque suite de caractères autres que lettres et chiffres
 *     remplacée par un tiret : « ## 3.5 Règles d'import » → #3-5-regles-d-import.
 *   - Noms du client et de l'ERP : repères {Client}, {CLIENT}, {de Client}, {ERP}, {ID ERP} et
 *     {PREFIXE} (voir Appellations), remplacés à l'affichage par les noms des Paramètres. Les ancres sont calculées
 *     sur le texte écrit, repères compris : elles ne changent pas avec les noms.
 *   - Chemins Windows : barre oblique inverse permise seulement devant une lettre ou un chiffre
 *     (%ProgramData%\Altais) ; ailleurs, Markdown la lirait comme un échappement.
 *   - Interdits : tableaux, code, italique, HTML, liens externes, tabulations.
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FlorenceDore.Connecteur.App.Models;
using FlorenceDore.Connecteur.Config;

namespace FlorenceDore.Connecteur.App.Services
{
    public static class LecteurGuide
    {
        /// <summary>Nom de la ressource du texte du guide (LogicalName du projet).</summary>
        public const string RessourceGuide = "Guide/guide.md";

        /// <summary>Préfixe des ressources des images : Guide/images/NN-vue-sujet.png.</summary>
        public const string PrefixeImages = "Guide/images/";

        private static readonly Assembly Assemblage = typeof(LecteurGuide).Assembly;

        /// <summary>
        /// Lit le guide incorporé à l'application ; une ressource absente est signalée comme anomalie.
        /// <paramref name="noms"/> : noms qui remplacent les repères dans les textes affichés ; null = repères laissés tels quels.
        /// </summary>
        public static DocumentGuide LireRessource(Appellations noms = null)
        {
            using Stream flux = Assemblage.GetManifestResourceStream(RessourceGuide);
            if (flux == null)
            {
                var vide = new DocumentGuide();
                vide.Anomalies.Add(new AnomalieGuide(0, "ressource « " + RessourceGuide + " » absente de l'application."));
                return vide;
            }
            using var lecteur = new StreamReader(flux, Encoding.UTF8);
            return Lire(lecteur.ReadToEnd(), noms);
        }

        /// <summary>Image incorporée (nom de fichier seul) ; null si elle est absente.</summary>
        public static Stream OuvrirImage(string nomFichier) =>
            Assemblage.GetManifestResourceStream(PrefixeImages + nomFichier);

        /// <summary>Noms des images incorporées (contrôle : aucune image orpheline).</summary>
        public static IEnumerable<string> ImagesIncorporees() =>
            Assemblage.GetManifestResourceNames()
                .Where(n => n.StartsWith(PrefixeImages, StringComparison.Ordinal))
                .Select(n => n.Substring(PrefixeImages.Length));

        /// <summary>Lit un guide ; <paramref name="noms"/> null = repères laissés tels quels (vérification du guide).</summary>
        public static DocumentGuide Lire(string texte, Appellations noms = null)
        {
            var document = new DocumentGuide();
            string[] brutes = (texte ?? "").Replace("\r\n", "\n").Split('\n');
            var lignes = new List<(int, string)>(brutes.Length);
            for (int i = 0; i < brutes.Length; i++)
                lignes.Add((i + 1, brutes[i]));

            var lecture = new Lecture(document, lignes, niveauDocument: true, noms);
            lecture.LireDocument();
            foreach ((int ligne, string ancre) in lecture.Liens)
                if (!document.Ancres.ContainsKey(ancre))
                    document.Anomalies.Add(new AnomalieGuide(ligne, "lien vers une ancre inconnue : #" + ancre + "."));
            if (document.Chapitres.Count == 0)
                document.Anomalies.Add(new AnomalieGuide(0, "aucun chapitre (titre « # 1. … »)."));
            return document;
        }

        /// <summary>Ancre d'un titre : minuscules sans accents, suites de caractères non alphanumériques → un tiret.</summary>
        public static string Ancre(string titre)
        {
            string s = SansAccents(titre ?? "").ToLowerInvariant().Replace("œ", "oe").Replace("æ", "ae");
            var ancre = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (c < 128 && char.IsLetterOrDigit(c))
                    ancre.Append(c);
                else if (ancre.Length > 0 && ancre[ancre.Length - 1] != '-')
                    ancre.Append('-');
            }
            return ancre.ToString().TrimEnd('-');
        }

        public static string SansAccents(string texte)
        {
            string decompose = (texte ?? "").Normalize(NormalizationForm.FormD);
            var sortie = new StringBuilder(decompose.Length);
            foreach (char c in decompose)
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    sortie.Append(c);
            return sortie.ToString().Normalize(NormalizationForm.FormC);
        }

        /// <summary>Forme de comparaison de la recherche : sans accents, minuscules, apostrophes et espaces unifiées.</summary>
        public static string PourRecherche(string texte) =>
            SansAccents(texte ?? "").ToLowerInvariant().Replace('’', '\'').Replace(' ', ' ').Replace(' ', ' ');

        /// <summary>Lecture d'une suite de lignes : le document entier, ou le contenu d'un encadré.</summary>
        private sealed class Lecture
        {
            private static readonly Regex Titre = new Regex(@"^(#{1,3}) (\S.*)$");
            private static readonly Regex Image = new Regex(@"^!\[([^\]]+)\]\((images/[a-z0-9-]+\.png)\)$");
            private static readonly Regex Puce = new Regex(@"^- (\S.*)$");
            private static readonly Regex SousPuce = new Regex(@"^  - (\S.*)$");
            private static readonly Regex Numero = new Regex(@"^(\d+)\. (\S.*)$");
            private static readonly Regex DebutNumero = new Regex(@"^\d+\. ");
            private static readonly Regex Lien = new Regex(@"^\[([^\]\*\[]+)\]\(#([a-z0-9-]+)\)");
            private static readonly Regex Encadre = new Regex(@"^> \*\*(En bref|Bon à savoir|Attention)\*\*\s*$");

            private readonly DocumentGuide _document;
            private readonly List<(int Numero, string Texte)> _lignes;
            private readonly bool _niveauDocument;
            private readonly Appellations _noms;
            private int _i;

            private ChapitreGuide _chapitre;
            private SectionGuide _section;
            private int _numeroSection;
            private bool _preambuleLu;

            public Lecture(DocumentGuide document, List<(int, string)> lignes, bool niveauDocument, Appellations noms,
                List<(int, string)> liens = null)
            {
                _document = document;
                _lignes = lignes;
                _niveauDocument = niveauDocument;
                _noms = noms;
                Liens = liens ?? new List<(int, string)>();
            }

            /// <summary>Liens rencontrés (ligne, ancre), contrôlés une fois toutes les ancres connues.</summary>
            public List<(int Ligne, string Ancre)> Liens { get; }

            private bool Fini => _i >= _lignes.Count;
            private string Courante => _lignes[_i].Texte;
            private int NumeroCourant => _lignes[_i].Numero;

            private void Anomalie(int ligne, string message) => _document.Anomalies.Add(new AnomalieGuide(ligne, message));

            /// <summary>Texte affiché : repères des noms du client et de l'ERP remplacés (sauf lecture sans noms).</summary>
            private string Afficher(string texte) => _noms == null ? texte : _noms.Appliquer(texte);

            public void LireDocument()
            {
                while (!Fini)
                {
                    BlocGuide bloc = LireBlocSuivant();
                    if (bloc == null) continue;
                    if (bloc is TitreGuide titre)
                        AjouterTitre(titre);
                    else
                        AjouterAuChapitre(bloc);
                }
            }

            /// <summary>Contenu d'un encadré : paragraphes et listes seulement.</summary>
            public List<BlocGuide> LireContenu()
            {
                var blocs = new List<BlocGuide>();
                while (!Fini)
                {
                    BlocGuide bloc = LireBlocSuivant();
                    if (bloc != null) blocs.Add(bloc);
                }
                return blocs;
            }

            /// <summary>Bloc suivant ; null pour une ligne vide ou une ligne refusée (anomalie relevée).</summary>
            private BlocGuide LireBlocSuivant()
            {
                string ligne = Courante;
                int numero = NumeroCourant;
                if (ligne.Trim().Length == 0)
                {
                    _i++;
                    return null;
                }
                if (ligne.Contains('\t'))
                    Anomalie(numero, "tabulation : utiliser des espaces.");
                if (ligne.Length > 0 && char.IsWhiteSpace(ligne[ligne.Length - 1]))
                    Anomalie(numero, "espace en fin de ligne.");

                if (ligne.StartsWith("#", StringComparison.Ordinal))
                    return _niveauDocument ? LireTitre() : Refuser("titre non permis dans un encadré.");
                if (ligne.StartsWith(">", StringComparison.Ordinal))
                    return _niveauDocument ? LireEncadre() : Refuser("encadré dans un encadré.");
                if (ligne.StartsWith("![", StringComparison.Ordinal))
                    return _niveauDocument ? LireImage() : Refuser("image non permise dans un encadré.");
                if (Puce.IsMatch(ligne))
                    return LireListe(numerotee: false);
                if (DebutNumero.IsMatch(ligne))
                    return LireListe(numerotee: true);
                if (ligne.StartsWith(" ", StringComparison.Ordinal))
                    return Refuser("ligne en retrait hors d'une liste (code ou suite d'élément non permis).");
                return LireParagraphe();
            }

            private BlocGuide Refuser(string message)
            {
                Anomalie(NumeroCourant, message);
                _i++;
                return null;
            }

            private BlocGuide LireTitre()
            {
                int numero = NumeroCourant;
                Match m = Titre.Match(Courante);
                _i++;
                if (!m.Success)
                {
                    Anomalie(numero, "titre mal formé : #, ## ou ###, une espace, puis le texte.");
                    return null;
                }
                string texte = m.Groups[2].Value.Trim();
                if (texte.IndexOfAny(new[] { '*', '[', ']', '`', '<' }) >= 0)
                    Anomalie(numero, "titre : texte simple, sans gras, lien ni code.");
                string ancre = Ancre(texte);
                if (ancre.Length == 0)
                    Anomalie(numero, "titre sans lettre ni chiffre.");
                var titre = new TitreGuide(numero, m.Groups[1].Value.Length, Afficher(texte), ancre);
                if (_document.Ancres.ContainsKey(ancre))
                    Anomalie(numero, "titre en double : l'ancre #" + ancre + " existe déjà.");
                else
                    _document.Ancres[ancre] = titre;
                return titre;
            }

            private void AjouterTitre(TitreGuide titre)
            {
                if (titre.Niveau == 1)
                {
                    _chapitre = new ChapitreGuide(_document.Chapitres.Count, titre);
                    _document.Chapitres.Add(_chapitre);
                    _section = null;
                    _numeroSection = 0;
                    string attendu = _document.Chapitres.Count + ". ";
                    if (!titre.Texte.StartsWith(attendu, StringComparison.Ordinal))
                        Anomalie(titre.Ligne, "numéro de chapitre : le titre doit commencer par « " + attendu + "».");
                    return;
                }
                if (_chapitre == null)
                {
                    Anomalie(titre.Ligne, "section avant le premier chapitre.");
                    return;
                }
                if (titre.Niveau == 2)
                {
                    _numeroSection++;
                    string attendu = _document.Chapitres.Count + "." + _numeroSection + " ";
                    if (!titre.Texte.StartsWith(attendu, StringComparison.Ordinal))
                        Anomalie(titre.Ligne, "numéro de section : le titre doit commencer par « " + attendu + "».");
                    _section = new SectionGuide(_chapitre, titre);
                    _chapitre.Sections.Add(_section);
                    _chapitre.Blocs.Add(titre);
                    return;
                }
                if (_section == null)
                    Anomalie(titre.Ligne, "sous-section (###) hors d'une section (##).");
                AjouterAuChapitre(titre);
            }

            private void AjouterAuChapitre(BlocGuide bloc)
            {
                if (_chapitre == null)
                {
                    if (bloc is ParagrapheGuide p && !_preambuleLu)
                    {
                        _document.Preambule.AddRange(p.Segments);
                        _preambuleLu = true;
                    }
                    else
                        Anomalie(bloc.Ligne, "avant le premier chapitre, seul le préambule (un paragraphe) est permis.");
                    return;
                }
                BlocGuide precedent = _chapitre.Blocs.Count > 0 ? _chapitre.Blocs[_chapitre.Blocs.Count - 1] : null;
                if (bloc is ListeGuide l && l.Numerotee && precedent is ListeGuide lp && lp.Numerotee)
                    Anomalie(bloc.Ligne, "deux listes numérotées se suivent : les séparer par une phrase.");
                _chapitre.Blocs.Add(bloc);
                _section?.Blocs.Add(bloc);
            }

            private BlocGuide LireEncadre()
            {
                int numero = NumeroCourant;
                Match m = Encadre.Match(Courante);
                if (!m.Success)
                    Anomalie(numero, "encadré : la première ligne est « > **En bref** », « > **Bon à savoir** » ou « > **Attention** ».");
                _i++;

                // Lignes suivantes de l'encadré, sans le « > » (et l'espace qui le suit).
                var contenu = new List<(int, string)>();
                while (!Fini && Courante.StartsWith(">", StringComparison.Ordinal))
                {
                    string l = Courante.Substring(1);
                    if (l.Length > 0 && l[0] != ' ')
                        Anomalie(NumeroCourant, "encadré : une espace après « > ».");
                    contenu.Add((NumeroCourant, l.StartsWith(" ", StringComparison.Ordinal) ? l.Substring(1) : l));
                    _i++;
                }
                if (!m.Success) return null;

                string titre = m.Groups[1].Value;
                NatureEncadre nature = titre == "En bref" ? NatureEncadre.EnBref
                    : titre == "Attention" ? NatureEncadre.Attention : NatureEncadre.BonASavoir;
                var encadre = new EncadreGuide(numero, nature, titre);
                encadre.Contenu.AddRange(new Lecture(_document, contenu, niveauDocument: false, _noms, Liens).LireContenu());
                if (encadre.Contenu.Count == 0)
                    Anomalie(numero, "encadré vide.");
                return encadre;
            }

            private BlocGuide LireImage()
            {
                int numero = NumeroCourant;
                Match m = Image.Match(Courante);
                _i++;
                if (!m.Success)
                {
                    Anomalie(numero, "image : « ![légende](images/nom.png) » seule sur sa ligne, nom en minuscules, chiffres et tirets.");
                    return null;
                }
                return new ImageGuide(numero, Afficher(m.Groups[1].Value.Trim()), m.Groups[2].Value);
            }

            private BlocGuide LireListe(bool numerotee)
            {
                var liste = new ListeGuide(NumeroCourant, numerotee);
                int attendu = 1;
                while (!Fini)
                {
                    string ligne = Courante;
                    int numero = NumeroCourant;
                    if (ligne.Trim().Length == 0) break;

                    Match sous = SousPuce.Match(ligne);
                    if (sous.Success)
                    {
                        if (liste.Elements.Count == 0)
                            Anomalie(numero, "sous-puce sans élément parent.");
                        else
                            liste.Elements[liste.Elements.Count - 1].SousElements.Add(
                                new ElementListe(numero, 0, Segmenter(sous.Groups[1].Value, numero)));
                        _i++;
                        continue;
                    }

                    Match m = numerotee ? Numero.Match(ligne) : Puce.Match(ligne);
                    if (!m.Success)
                    {
                        if (Puce.IsMatch(ligne) || DebutNumero.IsMatch(ligne))
                        {
                            // Autre sorte de liste sans ligne vide entre les deux.
                            Anomalie(numero, "listes accolées : les séparer par une ligne vide.");
                            break;
                        }
                        if (ligne.StartsWith("#", StringComparison.Ordinal) || ligne.StartsWith(">", StringComparison.Ordinal)
                            || ligne.StartsWith("![", StringComparison.Ordinal))
                        {
                            Anomalie(numero, "bloc collé à une liste : ajouter une ligne vide avant.");
                            break;
                        }
                        Anomalie(numero, "suite d'élément de liste sur une autre ligne : écrire l'élément sur une seule ligne"
                            + " (sous-puce : deux espaces puis « - »).");
                        _i++;
                        continue;
                    }

                    int numeroElement = 0;
                    string texte = m.Groups[numerotee ? 2 : 1].Value;
                    if (numerotee)
                    {
                        numeroElement = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                        if (numeroElement != attendu)
                            Anomalie(numero, "numérotation : " + attendu + " attendu.");
                        attendu++;
                    }
                    liste.Elements.Add(new ElementListe(numero, numeroElement, Segmenter(texte, numero)));
                    _i++;
                }
                return liste;
            }

            private BlocGuide LireParagraphe()
            {
                int numero = NumeroCourant;
                var texte = new StringBuilder();
                while (!Fini)
                {
                    string ligne = Courante;
                    if (ligne.Trim().Length == 0 || ligne.StartsWith("#", StringComparison.Ordinal)
                        || ligne.StartsWith(">", StringComparison.Ordinal) || ligne.StartsWith("![", StringComparison.Ordinal)
                        || Puce.IsMatch(ligne) || DebutNumero.IsMatch(ligne) || ligne.StartsWith(" ", StringComparison.Ordinal))
                        break;
                    string debut = ligne.TrimStart();
                    if (debut.StartsWith("|", StringComparison.Ordinal))
                        Anomalie(NumeroCourant, "tableau non permis.");
                    else if (debut.StartsWith("```", StringComparison.Ordinal) || debut.StartsWith("~~~", StringComparison.Ordinal))
                        Anomalie(NumeroCourant, "bloc de code non permis.");
                    else if (debut.StartsWith("* ", StringComparison.Ordinal) || debut.StartsWith("+ ", StringComparison.Ordinal))
                        Anomalie(NumeroCourant, "puce : écrire « - ».");
                    else if (Regex.IsMatch(debut, @"^(-{3,}|={3,}|\*{3,}|_{3,})$"))
                        Anomalie(NumeroCourant, "ligne de séparation ou titre souligné non permis.");
                    if (texte.Length > 0) texte.Append(' ');
                    texte.Append(ligne.Trim());
                    _i++;
                }
                return new ParagrapheGuide(numero, Segmenter(texte.ToString(), numero));
            }

            /// <summary>Découpe un texte en segments : texte, **gras**, [lien](#ancre). Relève les marques non permises.</summary>
            private List<SegmentGuide> Segmenter(string texte, int numero)
            {
                var segments = new List<SegmentGuide>();
                var courant = new StringBuilder();
                bool gras = false;

                void Vider()
                {
                    if (courant.Length > 0)
                        segments.Add(new SegmentGuide(gras ? NatureSegment.Gras : NatureSegment.Texte, Afficher(courant.ToString())));
                    courant.Clear();
                }

                for (int i = 0; i < texte.Length; i++)
                {
                    char c = texte[i];
                    char avant = i > 0 ? texte[i - 1] : ' ';
                    char apres = i + 1 < texte.Length ? texte[i + 1] : ' ';

                    if (c == '*' && apres == '*')
                    {
                        Vider();
                        gras = !gras;
                        i++;
                        continue;
                    }
                    if (c == '[')
                    {
                        Match m = Lien.Match(texte.Substring(i));
                        if (m.Success && !gras)
                        {
                            Vider();
                            segments.Add(new SegmentGuide(NatureSegment.Lien, Afficher(m.Groups[1].Value), m.Groups[2].Value));
                            Liens.Add((numero, m.Groups[2].Value));
                            i += m.Length - 1;
                            continue;
                        }
                        Anomalie(numero, "lien mal formé : [texte](#ancre), hors du gras ; liens externes non permis.");
                    }
                    else if (c == '`')
                        Anomalie(numero, "code (`) non permis.");
                    else if (c == '*')
                        Anomalie(numero, "astérisque seul : le gras s'écrit **texte**, l'italique n'est pas permis.");
                    // « } » d'un repère compte comme une lettre : {PREFIXE}_EXPORT_FACTURES.
                    else if (c == '_' && (!(char.IsLetterOrDigit(avant) || avant == '}') || !char.IsLetterOrDigit(apres)))
                        Anomalie(numero, "« _ » en début ou en fin de mot (italique) non permis.");
                    else if (c == '<' && (char.IsLetter(apres) || apres == '/' || apres == '!'))
                        Anomalie(numero, "balise HTML non permise.");
                    else if (c == '\\' && !char.IsLetterOrDigit(apres))
                        Anomalie(numero, "barre oblique inverse non permise ici (échappement Markdown) : seulement devant une lettre ou un chiffre, dans un chemin.");
                    courant.Append(c);
                }
                if (gras)
                    Anomalie(numero, "gras non fermé (**).");
                Vider();
                return segments;
            }
        }
    }
}
