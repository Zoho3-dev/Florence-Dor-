/*
 * ---------------------------------------------------------------------------
 * Fichier : Models/DocumentGuide.cs
 * Rôle : Modèle du guide d'utilisation, tel que LecteurGuide le lit dans Guide/guide.md.
 * Responsabilité : Décrire le préambule, les chapitres, leurs sections et leurs blocs (titres, paragraphes, listes,
 *   encadrés, images). Un texte est une suite de segments : normal, gras (libellé de l'interface) ou lien interne.
 * Utilité : Une seule lecture du Markdown sert à l'affichage dans l'application (vue Guide), à la version
 *   imprimable et à la vérification du guide par l'outil CapturesGuide (--verifier).
 * Interactions : LecteurGuide (construction), PageGuide et SommaireGuide (affichage), GuideImprimable (HTML).
 * ---------------------------------------------------------------------------
 */
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace FlorenceDore.Connecteur.App.Models
{
    /// <summary>Nature d'un segment de texte.</summary>
    public enum NatureSegment
    {
        Texte,
        /// <summary>Libellé de l'interface, copié à l'identique (écrit **ainsi** dans guide.md).</summary>
        Gras,
        /// <summary>Lien vers un titre du guide (écrit [texte](#ancre) dans guide.md).</summary>
        Lien
    }

    /// <summary>Morceau de texte d'une même nature.</summary>
    public sealed class SegmentGuide
    {
        public SegmentGuide(NatureSegment nature, string texte, string ancre = null)
        {
            Nature = nature;
            Texte = texte;
            Ancre = ancre;
        }

        public NatureSegment Nature { get; }
        public string Texte { get; }

        /// <summary>Ancre visée par un lien (sans le #) ; null pour un texte ou un gras.</summary>
        public string Ancre { get; }
    }

    /// <summary>Bloc du guide ; <see cref="Ligne"/> est sa première ligne dans guide.md (messages de vérification).</summary>
    public abstract class BlocGuide
    {
        protected BlocGuide(int ligne) => Ligne = ligne;

        public int Ligne { get; }

        /// <summary>Texte brut du bloc (recherche, contrôles).</summary>
        public abstract string TexteBrut { get; }

        internal static string Brut(IEnumerable<SegmentGuide> segments) => string.Concat(segments.Select(s => s.Texte));
    }

    /// <summary>Titre : niveau 1 (chapitre), 2 (section) ou 3 (sous-section).</summary>
    public sealed class TitreGuide : BlocGuide
    {
        public TitreGuide(int ligne, int niveau, string texte, string ancre) : base(ligne)
        {
            Niveau = niveau;
            Texte = texte;
            Ancre = ancre;
        }

        public int Niveau { get; }
        public string Texte { get; }

        /// <summary>Ancre calculée depuis le texte (voir <c>LecteurGuide.Ancre</c>).</summary>
        public string Ancre { get; }

        public override string TexteBrut => Texte;
    }

    public sealed class ParagrapheGuide : BlocGuide
    {
        public ParagrapheGuide(int ligne, List<SegmentGuide> segments) : base(ligne) => Segments = segments;

        public List<SegmentGuide> Segments { get; }

        public override string TexteBrut => Brut(Segments);
    }

    /// <summary>Élément de liste ; un élément de premier niveau peut porter des sous-éléments à puces.</summary>
    public sealed class ElementListe
    {
        public ElementListe(int ligne, int numero, List<SegmentGuide> segments)
        {
            Ligne = ligne;
            Numero = numero;
            Segments = segments;
        }

        public int Ligne { get; }

        /// <summary>Numéro écrit dans guide.md (liste numérotée) ; 0 pour une puce.</summary>
        public int Numero { get; }

        public List<SegmentGuide> Segments { get; }
        public List<ElementListe> SousElements { get; } = new List<ElementListe>();
    }

    public sealed class ListeGuide : BlocGuide
    {
        public ListeGuide(int ligne, bool numerotee) : base(ligne) => Numerotee = numerotee;

        public bool Numerotee { get; }
        public List<ElementListe> Elements { get; } = new List<ElementListe>();

        public override string TexteBrut
        {
            get
            {
                var texte = new StringBuilder();
                foreach (ElementListe e in Elements)
                {
                    texte.Append(Brut(e.Segments)).Append(' ');
                    foreach (ElementListe s in e.SousElements)
                        texte.Append(Brut(s.Segments)).Append(' ');
                }
                return texte.ToString();
            }
        }
    }

    public enum NatureEncadre
    {
        EnBref,
        BonASavoir,
        Attention
    }

    /// <summary>Encadré : « En bref », « Bon à savoir » ou « Attention » ; il contient des paragraphes et des listes.</summary>
    public sealed class EncadreGuide : BlocGuide
    {
        public EncadreGuide(int ligne, NatureEncadre nature, string titre) : base(ligne)
        {
            Nature = nature;
            Titre = titre;
        }

        public NatureEncadre Nature { get; }

        /// <summary>Titre affiché, tel qu'écrit dans guide.md (« En bref », « Bon à savoir », « Attention »).</summary>
        public string Titre { get; }

        public List<BlocGuide> Contenu { get; } = new List<BlocGuide>();

        public override string TexteBrut => Titre + " " + string.Join(" ", Contenu.Select(b => b.TexteBrut));
    }

    /// <summary>Capture d'écran : fichier du dossier images (ressource incorporée) et légende courte.</summary>
    public sealed class ImageGuide : BlocGuide
    {
        public ImageGuide(int ligne, string legende, string chemin) : base(ligne)
        {
            Legende = legende;
            Chemin = chemin;
        }

        public string Legende { get; }

        /// <summary>Chemin écrit dans guide.md, relatif au fichier : images/NN-vue-sujet.png.</summary>
        public string Chemin { get; }

        public string NomFichier => Chemin.Substring(Chemin.LastIndexOf('/') + 1);

        public override string TexteBrut => Legende;
    }

    /// <summary>Section (titre de niveau 2) d'un chapitre ; ses sous-sections (niveau 3) en font partie.</summary>
    public sealed class SectionGuide
    {
        public SectionGuide(ChapitreGuide chapitre, TitreGuide titre)
        {
            Chapitre = chapitre;
            Titre = titre;
        }

        public ChapitreGuide Chapitre { get; }
        public TitreGuide Titre { get; }
        public List<BlocGuide> Blocs { get; } = new List<BlocGuide>();

        /// <summary>Texte de la section, titre compris (recherche).</summary>
        public string TexteBrut => Titre.Texte + " " + string.Join(" ", Blocs.Select(b => b.TexteBrut));
    }

    /// <summary>Chapitre (titre de niveau 1) : son introduction puis ses sections.</summary>
    public sealed class ChapitreGuide
    {
        public ChapitreGuide(int index, TitreGuide titre)
        {
            Index = index;
            Titre = titre;
        }

        /// <summary>Rang du chapitre dans le guide, à partir de 0.</summary>
        public int Index { get; }

        public TitreGuide Titre { get; }

        /// <summary>Tous les blocs du chapitre, dans l'ordre, titres des sections compris (titre du chapitre exclu).</summary>
        public List<BlocGuide> Blocs { get; } = new List<BlocGuide>();

        public List<SectionGuide> Sections { get; } = new List<SectionGuide>();

        /// <summary>Texte de l'introduction (blocs avant la première section), titre compris (recherche).</summary>
        public string TexteIntroduction
        {
            get
            {
                IEnumerable<BlocGuide> intro = Blocs.TakeWhile(b => !(b is TitreGuide t && t.Niveau == 2));
                return Titre.Texte + " " + string.Join(" ", intro.Select(b => b.TexteBrut));
            }
        }
    }

    /// <summary>Écart à la syntaxe permise, signalé avec sa ligne dans guide.md.</summary>
    public sealed class AnomalieGuide
    {
        public AnomalieGuide(int ligne, string message)
        {
            Ligne = ligne;
            Message = message;
        }

        public int Ligne { get; }
        public string Message { get; }

        public override string ToString() => "guide.md, ligne " + Ligne + " : " + Message;
    }

    /// <summary>Guide complet : préambule (version et date), chapitres et écarts de syntaxe relevés à la lecture.</summary>
    public sealed class DocumentGuide
    {
        public List<SegmentGuide> Preambule { get; } = new List<SegmentGuide>();
        public List<ChapitreGuide> Chapitres { get; } = new List<ChapitreGuide>();
        public List<AnomalieGuide> Anomalies { get; } = new List<AnomalieGuide>();

        /// <summary>Titres par ancre (chapitres, sections et sous-sections).</summary>
        public Dictionary<string, TitreGuide> Ancres { get; } = new Dictionary<string, TitreGuide>();

        /// <summary>Chapitre qui contient le titre de cette ancre ; null si l'ancre est inconnue.</summary>
        public ChapitreGuide ChapitreDe(string ancre)
        {
            if (string.IsNullOrEmpty(ancre) || !Ancres.TryGetValue(ancre, out TitreGuide titre)) return null;
            return Chapitres.FirstOrDefault(c => c.Titre == titre || c.Blocs.Contains(titre));
        }

        /// <summary>Tous les blocs, encadrés ouverts (contrôles).</summary>
        public IEnumerable<BlocGuide> TousLesBlocs()
        {
            foreach (ChapitreGuide c in Chapitres)
            {
                yield return c.Titre;
                foreach (BlocGuide b in c.Blocs)
                {
                    yield return b;
                    if (b is EncadreGuide e)
                        foreach (BlocGuide interne in e.Contenu)
                            yield return interne;
                }
            }
        }

        public IEnumerable<ImageGuide> Images => TousLesBlocs().OfType<ImageGuide>();

        /// <summary>Tous les segments du guide (préambule, paragraphes, listes, encadrés).</summary>
        public IEnumerable<SegmentGuide> TousLesSegments()
        {
            foreach (SegmentGuide s in Preambule) yield return s;
            foreach (BlocGuide b in TousLesBlocs())
            {
                switch (b)
                {
                    case ParagrapheGuide p:
                        foreach (SegmentGuide s in p.Segments) yield return s;
                        break;
                    case ListeGuide l:
                        foreach (ElementListe e in l.Elements)
                        {
                            foreach (SegmentGuide s in e.Segments) yield return s;
                            foreach (ElementListe sous in e.SousElements)
                                foreach (SegmentGuide s in sous.Segments) yield return s;
                        }
                        break;
                }
            }
        }
    }
}
