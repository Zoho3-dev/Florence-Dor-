/*
 * ---------------------------------------------------------------------------
 * Fichier : Services/GuideImprimable.cs
 * Rôle : Version imprimable du guide d'utilisation (bouton « Version imprimable » de la vue Guide).
 * Responsabilité : Produire une page HTML autonome (sommaire, un chapitre par page imprimée, encadrés, captures
 *   incorporées en base 64, bouton « Imprimer » masqué à l'impression), l'écrire dans le dossier temporaire de
 *   l'utilisateur et renvoyer son chemin.
 * Utilité : Imprimer le guide ou l'enregistrer en PDF depuis le navigateur, sans paquet ni fichier à installer.
 * Interactions : DocumentGuide (contenu), LecteurGuide (captures incorporées), AppPalette (couleurs du thème clair),
 *   MainForm.Guide (ouverture dans le navigateur par défaut).
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Text;
using FlorenceDore.Connecteur.App.Models;
using FlorenceDore.Connecteur.App.UI;
using FlorenceDore.Connecteur.Config;

namespace FlorenceDore.Connecteur.App.Services
{
    internal static class GuideImprimable
    {
        /// <summary>Nom du fichier écrit dans le dossier temporaire (remplacé à chaque demande) : « Guide- » et le préfixe du client.</summary>
        public static string NomFichier => Appellations.Texte("Guide-{PREFIXE}.html");

        /// <summary>Écrit la version imprimable dans le dossier temporaire et renvoie son chemin.</summary>
        public static string Ecrire(DocumentGuide document)
        {
            string chemin = Path.Combine(Path.GetTempPath(), NomFichier);
            File.WriteAllText(chemin, Html(document), new UTF8Encoding(false));
            return chemin;
        }

        /// <summary>Page HTML complète du guide (captures incluses).</summary>
        public static string Html(DocumentGuide document)
        {
            var html = new StringBuilder(4 * 1024 * 1024);
            html.Append("<!DOCTYPE html>\r\n<html lang=\"fr\">\r\n<head>\r\n<meta charset=\"utf-8\">\r\n")
                .Append("<title>").Append(Texte(Appellations.Texte("Guide d'utilisation du connecteur {Client}"))).Append("</title>\r\n<style>\r\n")
                .Append(Style(AppPalette.For(false)))
                .Append("</style>\r\n</head>\r\n<body>\r\n")
                .Append("<button class=\"imprimer\" type=\"button\" onclick=\"window.print()\">Imprimer</button>\r\n");

            html.Append("<p class=\"preambule\">");
            Segments(html, document.Preambule);
            html.Append("</p>\r\n");

            html.Append("<nav class=\"sommaire\">\r\n<h2>Sommaire</h2>\r\n<ul>\r\n");
            foreach (ChapitreGuide chapitre in document.Chapitres)
            {
                html.Append("<li>").Append(Lien(chapitre.Titre));
                if (chapitre.Sections.Count > 0)
                {
                    html.Append("\r\n<ul>\r\n");
                    foreach (SectionGuide section in chapitre.Sections)
                        html.Append("<li>").Append(Lien(section.Titre)).Append("</li>\r\n");
                    html.Append("</ul>\r\n");
                }
                html.Append("</li>\r\n");
            }
            html.Append("</ul>\r\n</nav>\r\n");

            foreach (ChapitreGuide chapitre in document.Chapitres)
            {
                html.Append("<section class=\"chapitre\">\r\n");
                Titre(html, chapitre.Titre);
                foreach (BlocGuide bloc in chapitre.Blocs)
                    Bloc(html, bloc);
                html.Append("</section>\r\n");
            }

            html.Append("</body>\r\n</html>\r\n");
            return html.ToString();
        }

        private static void Bloc(StringBuilder html, BlocGuide bloc)
        {
            switch (bloc)
            {
                case TitreGuide titre:
                    Titre(html, titre);
                    break;
                case ParagrapheGuide paragraphe:
                    html.Append("<p>");
                    Segments(html, paragraphe.Segments);
                    html.Append("</p>\r\n");
                    break;
                case ListeGuide liste:
                    Liste(html, liste);
                    break;
                case EncadreGuide encadre:
                    string classe = encadre.Nature switch
                    {
                        NatureEncadre.EnBref => "en-bref",
                        NatureEncadre.Attention => "attention",
                        _ => "bon-a-savoir"
                    };
                    html.Append("<div class=\"encadre ").Append(classe).Append("\">\r\n<p class=\"titre-encadre\">")
                        .Append(Texte(encadre.Titre)).Append("</p>\r\n");
                    foreach (BlocGuide interne in encadre.Contenu)
                        Bloc(html, interne);
                    html.Append("</div>\r\n");
                    break;
                case ImageGuide image:
                    Image(html, image);
                    break;
            }
        }

        private static void Titre(StringBuilder html, TitreGuide titre)
        {
            string balise = "h" + Math.Min(Math.Max(titre.Niveau, 1), 3);
            html.Append('<').Append(balise).Append(" id=\"").Append(titre.Ancre).Append("\">")
                .Append(Texte(titre.Texte)).Append("</").Append(balise).Append(">\r\n");
        }

        private static void Liste(StringBuilder html, ListeGuide liste)
        {
            string balise = liste.Numerotee ? "ol" : "ul";
            html.Append('<').Append(balise).Append(">\r\n");
            foreach (ElementListe element in liste.Elements)
            {
                html.Append("<li>");
                Segments(html, element.Segments);
                if (element.SousElements.Count > 0)
                {
                    html.Append("\r\n<ul>\r\n");
                    foreach (ElementListe sous in element.SousElements)
                    {
                        html.Append("<li>");
                        Segments(html, sous.Segments);
                        html.Append("</li>\r\n");
                    }
                    html.Append("</ul>\r\n");
                }
                html.Append("</li>\r\n");
            }
            html.Append("</").Append(balise).Append(">\r\n");
        }

        private static void Image(StringBuilder html, ImageGuide image)
        {
            byte[] octets = null;
            using (Stream flux = LecteurGuide.OuvrirImage(image.NomFichier))
            {
                if (flux != null)
                {
                    using var copie = new MemoryStream();
                    flux.CopyTo(copie);
                    octets = copie.ToArray();
                }
            }
            html.Append("<figure>\r\n");
            if (octets == null)
                html.Append("<p class=\"manque\">Image introuvable : ").Append(Texte(image.NomFichier)).Append("</p>\r\n");
            else
                html.Append("<img src=\"data:image/png;base64,").Append(Convert.ToBase64String(octets))
                    .Append("\" alt=\"").Append(Texte(image.Legende)).Append("\">\r\n");
            html.Append("<figcaption>").Append(Texte(image.Legende)).Append("</figcaption>\r\n</figure>\r\n");
        }

        private static void Segments(StringBuilder html, IEnumerable<SegmentGuide> segments)
        {
            foreach (SegmentGuide s in segments)
            {
                switch (s.Nature)
                {
                    case NatureSegment.Gras:
                        html.Append("<strong>").Append(Texte(s.Texte)).Append("</strong>");
                        break;
                    case NatureSegment.Lien:
                        html.Append("<a href=\"#").Append(s.Ancre).Append("\">").Append(Texte(s.Texte)).Append("</a>");
                        break;
                    default:
                        html.Append(Texte(s.Texte));
                        break;
                }
            }
        }

        private static string Lien(TitreGuide titre) => "<a href=\"#" + titre.Ancre + "\">" + Texte(titre.Texte) + "</a>";

        private static string Texte(string texte) => WebUtility.HtmlEncode(texte ?? "");

        private static string Hex(Color c) => "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");

        /// <summary>Feuille de style : couleurs du thème clair de l'application, un chapitre par page imprimée.</summary>
        private static string Style(AppPalette p)
        {
            var css = new StringBuilder();
            css.Append(":root{color-scheme:light}\r\n")
               .Append("body{font-family:\"Segoe UI\",Arial,sans-serif;font-size:10.5pt;line-height:1.5;color:").Append(Hex(p.TextDark))
               .Append(";background:#fff;max-width:860px;margin:32px auto 64px;padding:0 28px}\r\n")
               .Append("a{color:").Append(Hex(p.Primary)).Append("}\r\n")
               .Append("h1{font-size:19pt;font-weight:600;margin:0 0 18px;padding-bottom:8px;border-bottom:3px solid ").Append(Hex(p.Brand)).Append("}\r\n")
               .Append("h2{font-size:14pt;font-weight:600;margin:28px 0 8px}\r\n")
               .Append("h3{font-size:11pt;font-weight:600;margin:20px 0 6px}\r\n")
               .Append("p{margin:0 0 10px}\r\n")
               .Append("ol,ul{margin:0 0 10px;padding-left:26px}\r\nli{margin:0 0 4px}\r\nli ul{margin:4px 0 0}\r\n")
               .Append(".preambule{font-size:12pt;color:").Append(Hex(p.TextMuted)).Append(";margin:8px 0 28px}\r\n")
               .Append(".sommaire h2{margin-top:0}\r\n.sommaire ul{list-style:none;padding-left:0}\r\n")
               .Append(".sommaire ul ul{padding-left:22px;margin:2px 0 8px}\r\n.sommaire a{text-decoration:none}\r\n")
               .Append(".chapitre{break-before:page;padding-top:12px}\r\n")
               .Append(".encadre{border-left:4px solid;border-radius:6px;padding:10px 14px 2px;margin:12px 0 16px;break-inside:avoid}\r\n")
               .Append(".titre-encadre{font-weight:600;margin-bottom:6px}\r\n")
               .Append(".en-bref{background:").Append(Hex(p.AccentSoft)).Append(";border-color:").Append(Hex(p.Indigo)).Append("}\r\n")
               .Append(".en-bref .titre-encadre{color:").Append(Hex(p.Indigo)).Append("}\r\n")
               .Append(".bon-a-savoir{background:").Append(Hex(p.GreenBg)).Append(";border-color:").Append(Hex(p.Green)).Append("}\r\n")
               .Append(".bon-a-savoir .titre-encadre{color:").Append(Hex(p.Green)).Append("}\r\n")
               .Append(".attention{background:").Append(Hex(p.OrangeBg)).Append(";border-color:").Append(Hex(p.Orange)).Append("}\r\n")
               .Append(".attention .titre-encadre{color:").Append(Hex(p.Orange)).Append("}\r\n")
               .Append("figure{margin:12px 0 16px;break-inside:avoid}\r\n")
               .Append("figure img{display:block;max-width:100%;height:auto;border:1px solid ").Append(Hex(p.BorderLight)).Append("}\r\n")
               .Append("figcaption{font-size:9pt;color:").Append(Hex(p.TextMuted)).Append(";margin-top:4px}\r\n")
               .Append(".manque{color:").Append(Hex(p.TextMuted)).Append("}\r\n")
               .Append(".imprimer{position:fixed;top:16px;right:16px;padding:8px 18px;border:0;border-radius:6px;background:")
               .Append(Hex(p.Primary)).Append(";color:#fff;font:600 10pt \"Segoe UI\",Arial,sans-serif;cursor:pointer}\r\n")
               .Append("@media print{.imprimer{display:none}body{max-width:none;margin:0;padding:0}a{color:inherit;text-decoration:none}}\r\n")
               .Append("@page{margin:16mm 14mm}\r\n");
            return css.ToString();
        }
    }
}
