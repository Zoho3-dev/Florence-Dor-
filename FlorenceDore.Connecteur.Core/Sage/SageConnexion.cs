using System;
using System.Collections.Generic;
using FlorenceDore.Connecteur.Config;
using Objets100cLib;

namespace FlorenceDore.Connecteur.Sage
{
    /// <summary>
    /// Ouvre la base commerciale et la base comptable liée une seule fois, et les referme à la fin.
    /// </summary>
    public sealed class SageConnexion : IDisposable
    {
        private HashSet<string> _pays;

        public BSCPTAApplication100c Compta { get; private set; }
        public BSCIALApplication100c Gescom { get; private set; }

        private SageConnexion() { }

        public static SageConnexion Ouvrir(Parametres p)
        {
            var compta = new BSCPTAApplication100c();
            compta.Name = p.SageFichierMae;
            compta.Loggable.UserName = p.SageUtilisateur ?? string.Empty;
            compta.Loggable.UserPwd = p.SageMotDePasse;

            var gescom = new BSCIALApplication100c();
            gescom.CptaApplication = compta;
            gescom.Name = p.SageFichierGcm;
            gescom.Loggable.UserName = p.SageUtilisateur ?? string.Empty;
            gescom.Loggable.UserPwd = p.SageMotDePasse;

            // Ouvre la base commerciale ET la base comptable liée (doc Objets Métiers).
            try
            {
                gescom.Open();
            }
            catch (Exception ex)
            {
                // La comptabilité a pu s'ouvrir avant l'échec : refermée, sinon le .mae reste verrouillé
                // tant que l'interface est ouverte (« Tester la connexion » répété, par exemple).
                if (compta.IsOpen) compta.Close();
                if (EstFichierOccupe(ex))
                    throw new InvalidOperationException(
                        "Sage refuse l'ouverture de la base : elle est utilisée en exclusif (« " + ex.Message.Trim() + " »). "
                        + "Fermez Sage et les Paramètres société sur le serveur, puis relancez le traitement.", ex);
                throw;
            }
            return new SageConnexion { Compta = compta, Gescom = gescom };
        }

        /// <summary>Message Sage « Ce fichier est en cours d'utilisation ! » (Sage ou Paramètres société ouverts).</summary>
        private static bool EstFichierOccupe(Exception ex)
        {
            string message = ex.Message ?? string.Empty;
            return message.IndexOf("en cours d'utilisation", StringComparison.OrdinalIgnoreCase) >= 0
                || message.IndexOf("en cours d’utilisation", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Ouvre puis referme les bases : lève une exception si la connexion échoue.</summary>
        public static void Tester(Parametres p)
        {
            using (Ouvrir(p)) { }
        }

        /// <summary>
        /// Le pays doit être identique à un intitulé de la table des pays Sage (dictionnaire, CT_Pays).
        /// </summary>
        public bool PaysExiste(string pays)
        {
            if (_pays == null)
            {
                _pays = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (IBOPays element in Compta.FactoryPays.List)
                    _pays.Add(element.Intitule);
            }
            return _pays.Contains(pays);
        }

        /// <summary>
        /// Numéro (1 à 10) de la statistique client portant cet intitulé (Paramètres société > Tiers > Statistiques),
        /// dans l'ordre des statistiques de Sage ; 0 si elle n'existe pas. Sert à IBOClient3.CT_Stat(n).
        /// </summary>
        public short IndexStatistiqueTiers(string intitule)
        {
            if (string.IsNullOrWhiteSpace(intitule)) return 0;
            short index = 0;
            foreach (IBPTiersStat statistique in Compta.FactoryTiersStat.List)
            {
                index++;
                if (string.Equals((statistique.Intitule ?? string.Empty).Trim(), intitule.Trim(), StringComparison.OrdinalIgnoreCase))
                    return index;
            }
            return 0;
        }

        /// <summary>
        /// Élément de rang <paramref name="rang"/> d'une liste de Sage, en comptant à partir de 1 dans l'ordre de la
        /// liste (ex. catégorie comptable 1 = France, périodicité 1 = première) ; null s'il n'existe pas.
        /// </summary>
        public static T ElementDeRang<T>(System.Collections.IEnumerable liste, int rang) where T : class
        {
            int position = 0;
            foreach (object element in liste)
                if (++position == rang) return (T)element;
            return null;
        }

        /// <summary>Ajoute la valeur à la liste (énumérés) de la statistique client si elle n'y figure pas.</summary>
        public void AssurerValeurStatistiqueTiers(string intitule, string valeur)
        {
            IBPTiersStat statistique = Compta.FactoryTiersStat.ReadIntitule(intitule);
            foreach (object existante in statistique.Enums)
                if (string.Equals(Convert.ToString(existante), valeur, StringComparison.OrdinalIgnoreCase)) return;
            statistique.Enums.Add(valeur);
            statistique.Write();
        }

        public void Dispose()
        {
            try
            {
                if (Gescom != null && Gescom.IsOpen) Gescom.Close();
            }
            finally
            {
                // Refermée même si la fermeture de la gestion commerciale a échoué.
                if (Compta != null && Compta.IsOpen) Compta.Close();
            }
        }
    }
}
