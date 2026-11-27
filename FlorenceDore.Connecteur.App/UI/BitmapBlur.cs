/*
 * BitmapBlur.cs — Capture et flou léger d'un contrôle WinForms.
 *
 * Rôle : produire un arrière-plan flouté à partir du rendu actuel d'un contrôle.
 * Responsabilité : capturer le bitmap d'un contrôle et appliquer un flou par réduction/agrandissement.
 * Utilité : effet visuel de profondeur lors de l'ouverture de panneaux modaux ou de tiroirs.
 * Interactions : consommé par les vues affichant un overlay ou un drawer par-dessus le contenu principal.
 */
using System;
using System.Drawing;
using System.Windows.Forms;

namespace FlorenceDore.Connecteur.App.UI
{
    /// <summary>
    /// Utilitaire de capture d'écran et de flou léger pour les effets d'arrière-plan.
    /// </summary>
    internal static class BitmapBlur
    {
        /// <summary>
        /// Capture le rendu visuel actuel d'un contrôle dans un bitmap.
        /// </summary>
        /// <param name="control">Contrôle source à capturer.</param>
        /// <returns>Bitmap de la taille du contrôle, ou 1×1 si les dimensions sont nulles.</returns>
        public static Bitmap Capture(Control control)
        {
            if (control.Width <= 0 || control.Height <= 0)
                return new Bitmap(1, 1);

            var bmp = new Bitmap(control.Width, control.Height);
            control.DrawToBitmap(bmp, new Rectangle(0, 0, control.Width, control.Height));
            return bmp;
        }

        /// <summary>
        /// Applique un flou léger par sous-échantillonnage puis remise à l'échelle.
        /// </summary>
        /// <param name="source">Image source.</param>
        /// <returns>Nouveau bitmap flouté aux dimensions d'origine.</returns>
        public static Bitmap BlurLight(Bitmap source)
        {
            int w = Math.Max(source.Width / 2, 1);
            int h = Math.Max(source.Height / 2, 1);
            using Bitmap small = new Bitmap(source, w, h);
            return new Bitmap(small, source.Width, source.Height);
        }
    }
}
