using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;

namespace FlorenceDore.Connecteur.Commun
{
    /// <summary>
    /// Lecture / écriture JSON sans dépendance externe (DataContractJsonSerializer du framework).
    /// </summary>
    public static class Json
    {
        public static T Lire<T>(string fichier)
        {
            // File.ReadAllText retire un éventuel BOM UTF-8 (fichier modifié au Bloc-notes),
            // que DataContractJsonSerializer refuse.
            byte[] octets = new UTF8Encoding(false).GetBytes(File.ReadAllText(fichier));
            using (var flux = new MemoryStream(octets))
                return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(flux);
        }

        /// <summary>
        /// Écrit d'abord un fichier temporaire, puis le met à la place de l'ancien : une coupure ou un disque plein
        /// pendant l'écriture ne laisse jamais un fichier tronqué, et un lecteur (interface, console) voit l'ancien
        /// ou le nouveau contenu, jamais un mélange.
        /// </summary>
        /// <param name="indente">false pour les fichiers volumineux lus uniquement par programme (détail des lignes).</param>
        public static void Ecrire<T>(string fichier, T objet, bool indente = true)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(fichier));
            string temporaire = fichier + ".tmp";
            using (FileStream flux = File.Create(temporaire))
            using (var ecrivain = JsonReaderWriterFactory.CreateJsonWriter(flux, Encoding.UTF8, false, indente))
            {
                new DataContractJsonSerializer(typeof(T)).WriteObject(ecrivain, objet);
                ecrivain.Flush();
            }
            File.Move(temporaire, fichier, overwrite: true);
        }
    }
}
