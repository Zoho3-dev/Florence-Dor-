using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace FlorenceDore.Connecteur.Config
{
    /// <summary>
    /// Noms propres au client, réglés dans Paramètres, carte « Client et ERP » (parametres.json) : nom du client, nom
    /// de son ERP, information libre Sage qui reçoit l'identifiant du client.
    /// Les textes de l'interface, des messages et du guide les citent par des repères, remplacés à l'affichage :
    ///   {Client}      Florence Doré
    ///   {CLIENT}      FLORENCE DORÉ
    ///   {de Client}   de Florence Doré (d'… devant une voyelle : « d'Altaïs Démo »)
    ///   {ERP}         nom de l'ERP, repris tel quel : « fichier {ERP} », « renvoyés à {ERP} » → Flowork
    ///   {ID ERP}      information libre Sage de l'identifiant du client → ID FLOWORK
    ///   {PREFIXE}     préfixe des noms de fichiers, tiré du nom du client → FLORENCE_DORE
    /// Les autres accolades ({0}, {1}…) sont laissées telles quelles : remplacer les repères avant string.Format.
    /// </summary>
    public sealed class Appellations
    {
        public const string ClientParDefaut = "Florence Doré";
        public const string ErpParDefaut = "Flowork";

        private static readonly CultureInfo Francais = CultureInfo.GetCultureInfo("fr-FR");
        private static readonly Regex Reperes = new Regex(@"\{(Client|CLIENT|de Client|ERP|ID ERP|PREFIXE)\}");

        /// <summary>Noms par défaut (ceux du client Florence Doré).</summary>
        public static readonly Appellations ParDefaut = new Appellations(null, null, null);

        /// <summary>
        /// Noms en vigueur : ceux du dernier fichier de paramètres lu ou enregistré (Parametres.Charger, Enregistrer),
        /// les noms par défaut avant toute lecture.
        /// </summary>
        public static Appellations Courantes { get; private set; } = ParDefaut;

        /// <param name="client">Nom du client ; vide = Florence Doré.</param>
        /// <param name="erp">Nom de l'ERP, repris tel quel dans les phrases ; vide = Flowork.</param>
        /// <param name="idErp">Information libre Sage de l'identifiant du client ; vide = ID FLOWORK.</param>
        public Appellations(string client, string erp, string idErp)
        {
            Client = Nettoyer(client) ?? ClientParDefaut;
            Erp = Nettoyer(erp) ?? ErpParDefaut;
            IdErp = Nettoyer(idErp) ?? IntitulesSage.IdErpParDefaut;
            Prefixe = PrefixeDe(Client);
        }

        public string Client { get; }
        public string Erp { get; }
        public string IdErp { get; }

        /// <summary>Préfixe des noms de fichiers : nom du client en majuscules, sans accents, « _ » entre les mots.</summary>
        public string Prefixe { get; }

        /// <summary>« de Florence Doré », ou « d'Altaïs Démo » devant une voyelle.</summary>
        public string DeClient => (CommenceParUneVoyelle(Client) ? "d'" : "de ") + Client;

        /// <summary>Rend ces noms courants (appelé à la lecture et à l'enregistrement des paramètres).</summary>
        public static void Definir(Appellations appellations) => Courantes = appellations ?? ParDefaut;

        /// <summary>Texte dont les repères sont remplacés par les noms courants.</summary>
        public static string Texte(string modele) => Courantes.Appliquer(modele);

        /// <summary>Remplace les repères ({Client}, {ERP}…) par ces noms ; le reste du texte est inchangé.</summary>
        public string Appliquer(string modele)
        {
            if (string.IsNullOrEmpty(modele) || modele.IndexOf('{') < 0) return modele;
            return Reperes.Replace(modele, m =>
            {
                switch (m.Groups[1].Value)
                {
                    case "Client": return Client;
                    case "CLIENT": return Client.ToUpper(Francais);
                    case "de Client": return DeClient;
                    case "ERP": return Erp;
                    case "ID ERP": return IdErp;
                    default: return Prefixe;
                }
            });
        }

        /// <summary>Message d'erreur si un nom saisi n'est pas utilisable (accolades), sinon null.</summary>
        public static string Refus(string nom, string libelle) =>
            nom != null && (nom.IndexOf('{') >= 0 || nom.IndexOf('}') >= 0)
                ? "« " + libelle + " » ne doit pas contenir d'accolades { }."
                : null;

        /// <summary>Nom utilisable : accolades retirées (un fichier modifié à la main ne doit pas casser un string.Format).</summary>
        private static string Nettoyer(string nom)
        {
            string sansAccolades = (nom ?? "").Replace("{", "").Replace("}", "").Trim();
            return sansAccolades.Length == 0 ? null : sansAccolades;
        }

        private static bool CommenceParUneVoyelle(string texte)
        {
            string sansAccents = SansAccents(texte);
            return sansAccents.Length > 0 && "aeiouyAEIOUY".IndexOf(sansAccents[0]) >= 0;
        }

        private static string PrefixeDe(string client)
        {
            var prefixe = new StringBuilder();
            foreach (char c in SansAccents(client).ToUpperInvariant())
            {
                if (c < 128 && char.IsLetterOrDigit(c))
                    prefixe.Append(c);
                else if (prefixe.Length > 0 && prefixe[prefixe.Length - 1] != '_')
                    prefixe.Append('_');
            }
            string resultat = prefixe.ToString().TrimEnd('_');
            return resultat.Length > 0 ? resultat : "CONNECTEUR";
        }

        private static string SansAccents(string texte)
        {
            string decompose = (texte ?? "").Normalize(NormalizationForm.FormD);
            var sortie = new StringBuilder(decompose.Length);
            foreach (char c in decompose)
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    sortie.Append(c);
            return sortie.ToString().Normalize(NormalizationForm.FormC);
        }
    }
}
