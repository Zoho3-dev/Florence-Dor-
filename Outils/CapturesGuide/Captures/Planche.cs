/*
 * ---------------------------------------------------------------------------
 * Fichier : Captures/Planche.cs
 * Rôle : Planche de contrôle des captures.
 * Responsabilité : Écrire une page HTML autonome (images intégrées) : pour chaque capture, son nom, l'état montré,
 *   sa taille, l'image avec ses repères et la légende numérotée.
 * Utilité : Relire toutes les captures d'un coup d'œil avant de les citer dans le guide.
 * Interactions : Captures (appel), Capture (contenu).
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Text;

namespace FlorenceDore.Connecteur.Outils.CapturesGuide
{
    internal static class Planche
    {
        public static void Ecrire(IReadOnlyList<Capture> captures, string chemin, string contexte)
        {
            var html = new StringBuilder();
            html.AppendLine("<!DOCTYPE html>");
            html.AppendLine("<html lang=\"fr\"><head><meta charset=\"utf-8\">");
            html.AppendLine("<title>Planche de contrôle — captures du guide</title>");
            html.AppendLine("<style>");
            html.AppendLine("body{font-family:'Segoe UI',sans-serif;margin:24px 32px;color:#1f2430;background:#f4f5f8}");
            html.AppendLine("h1{font-size:22px;margin:0 0 4px}h2{font-size:17px;margin:0 0 4px;font-family:Consolas,monospace}");
            html.AppendLine(".contexte{color:#5b6270;margin:0 0 20px}");
            html.AppendLine("table{border-collapse:collapse;margin:0 0 28px;background:#fff}td,th{border:1px solid #dfe2e8;padding:4px 10px;text-align:left;font-size:13px}");
            html.AppendLine("section{background:#fff;border:1px solid #dfe2e8;border-radius:10px;padding:18px 20px;margin:0 0 28px}");
            html.AppendLine(".etat{color:#5b6270;margin:0 0 10px}.taille{color:#8a909c;font-size:12px}");
            html.AppendLine("img{max-width:100%;height:auto;border:1px solid #c9ced8;display:block;margin:6px 0 12px}");
            html.AppendLine("ol{margin:0;padding-left:28px}li{margin:2px 0}");
            html.AppendLine("</style></head><body>");
            html.AppendLine("<h1>Planche de contrôle — captures du guide d'utilisation</h1>");
            html.AppendLine("<p class=\"contexte\">" + Texte(contexte) + "</p>");

            html.AppendLine("<table><tr><th>Capture</th><th>Taille (px)</th><th>Repères</th><th>État montré</th></tr>");
            foreach (Capture c in captures)
                html.AppendLine("<tr><td><a href=\"#" + Texte(c.Nom) + "\">" + Texte(c.Nom) + "</a></td><td>" + c.Image.Width + " × " + c.Image.Height
                    + "</td><td>" + c.Reperes.Count + "</td><td>" + Texte(c.Description) + "</td></tr>");
            html.AppendLine("</table>");

            foreach (Capture c in captures)
            {
                html.AppendLine("<section id=\"" + Texte(c.Nom) + "\">");
                html.AppendLine("<h2>" + Texte(c.Nom) + "</h2>");
                html.AppendLine("<p class=\"etat\">" + Texte(c.Description) + " <span class=\"taille\">" + c.Image.Width + " × " + c.Image.Height + " px</span></p>");
                html.AppendLine("<img alt=\"" + Texte(c.Nom) + "\" width=\"" + c.Image.Width + "\" height=\"" + c.Image.Height
                    + "\" src=\"data:image/png;base64," + Base64(c) + "\">");
                html.AppendLine("<ol>");
                foreach (Repere r in c.Reperes)
                    html.AppendLine("<li>" + Texte(r.Legende) + "</li>");
                html.AppendLine("</ol></section>");
            }
            html.AppendLine("</body></html>");
            File.WriteAllText(chemin, html.ToString(), new UTF8Encoding(false));
        }

        private static string Texte(string s) => WebUtility.HtmlEncode(s ?? "");

        private static string Base64(Capture c)
        {
            using var flux = new MemoryStream();
            c.Image.Save(flux, ImageFormat.Png);
            return Convert.ToBase64String(flux.ToArray());
        }
    }
}
