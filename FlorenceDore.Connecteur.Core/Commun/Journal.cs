using System;
using System.IO;

namespace FlorenceDore.Connecteur.Commun
{
    /// <summary>
    /// Journal texte : un fichier par traitement, recopié à la console et transmis à l'interface (événement).
    /// </summary>
    public sealed class Journal
    {
        public string Fichier { get; private set; }

        /// <summary>Chaque ligne écrite (l'interface l'affiche en direct).</summary>
        public event Action<string> LigneEcrite;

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
            Action<string> abonnes = LigneEcrite;
            if (abonnes != null) abonnes(ligne);
        }
    }
}
