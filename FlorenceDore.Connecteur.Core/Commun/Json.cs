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

        /// <param name="indente">false pour les fichiers volumineux lus uniquement par programme (détail des lignes).</param>
        public static void Ecrire<T>(string fichier, T objet, bool indente = true)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(fichier));
            using (FileStream flux = File.Create(fichier))
            using (var ecrivain = JsonReaderWriterFactory.CreateJsonWriter(flux, Encoding.UTF8, false, indente))
            {
                new DataContractJsonSerializer(typeof(T)).WriteObject(ecrivain, objet);
                ecrivain.Flush();
            }
        }
    }
}
