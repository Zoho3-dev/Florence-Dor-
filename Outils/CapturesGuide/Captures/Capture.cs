/*
 * ---------------------------------------------------------------------------
 * Fichier : Captures/Capture.cs
 * Rôle : Une capture du guide et ses repères numérotés.
 * Responsabilité : Porter le nom du fichier, la description de l'état montré, l'image finale (repères dessinés)
 *   et la légende de chaque repère ; enregistrer l'image en PNG à 96 ppp.
 * Utilité : Même description pour le fichier PNG, la planche de contrôle et la rédaction du guide.
 * Interactions : Photographe (production), Scenario (déroulé), Planche (contrôle), Captures (enregistrement).
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace FlorenceDore.Connecteur.Outils.CapturesGuide
{
    /// <summary>Repère numéroté : pastille dessinée sur la capture, légende reprise dans le guide.</summary>
    internal sealed class Repere
    {
        public Repere(int numero, string legende, Point centre)
        {
            Numero = numero;
            Legende = legende;
            Centre = centre;
        }

        public int Numero { get; }
        public string Legende { get; }

        /// <summary>Centre de la pastille, dans les coordonnées de l'image finale.</summary>
        public Point Centre { get; }
    }

    internal sealed class Capture : IDisposable
    {
        public Capture(string nom, string description, Bitmap image, IReadOnlyList<Repere> reperes)
        {
            Nom = nom;
            Description = description;
            Image = image;
            Reperes = reperes;
        }

        /// <summary>Nom du fichier : NN-vue-sujet.png (NN = chapitre du guide).</summary>
        public string Nom { get; }

        /// <summary>Vue ou fenêtre, et état montré.</summary>
        public string Description { get; }

        public Bitmap Image { get; }
        public IReadOnlyList<Repere> Reperes { get; }

        public void Enregistrer(string dossier)
        {
            // Sans couche de transparence (inutile pour une capture opaque) : fichier plus léger.
            using Bitmap opaque = Image.Clone(new Rectangle(Point.Empty, Image.Size), PixelFormat.Format24bppRgb);
            opaque.SetResolution(96, 96);
            opaque.Save(Path.Combine(dossier, Nom), ImageFormat.Png);
        }

        public void Dispose() => Image.Dispose();
    }
}
