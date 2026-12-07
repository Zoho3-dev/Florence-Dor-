using System;
using System.IO;

namespace FlorenceDore.Connecteur.Commun
{
    /// <summary>
    /// Journal texte : un fichier par traitement, recopié à la console.
    /// </summary>
    public sealed class Journal
    {
        public string Fichier { get; private set; }

        public Journal(string dossier)
        {
            Directory.CreateDirectory(dossier);
            Fichier = Path.Combine(dossier, "journal_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".txt");
        }

        public void Ecrire(string message)
        {
            string ligne = DateTime.Now.ToString("HH:mm:ss") + "  " + message;
            Console.WriteLine(ligne);
            File.AppendAllText(Fichier, DateTime.Now.ToString("yyyy-MM-dd ") + ligne + Environment.NewLine);
        }
    }
}
