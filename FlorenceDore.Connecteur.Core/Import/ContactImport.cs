using System;
using System.Collections.Generic;
using FlorenceDore.Connecteur.Excel;
using FlorenceDore.Connecteur.Sage;
using Objets100cLib;

namespace FlorenceDore.Connecteur.Import
{
    /// <summary>
    /// Onglet F_CONTACT CLIENT → contacts du client. Clé : CT_Num + CT_Nom + CT_Prenom.
    /// CT_No (numéro interne Sage) n'est pas importé.
    /// </summary>
    public sealed class ContactImport : IImportOnglet
    {
        private static readonly ChampSpec[] Colonnes =
        {
            ChampSpec.Texte("CT_Num", 17, obligatoire: true, majuscules: true),
            ChampSpec.Texte("CT_Nom", 35, obligatoire: true),
            ChampSpec.Texte("CT_Prenom", 35),
            ChampSpec.Entier("N_Service", true, 1, 2, 3),
            ChampSpec.Texte("CT_Fonction", 35),
            ChampSpec.Texte("CT_Telephone", 21),
            ChampSpec.Texte("CT_TelPortable", 21),
            ChampSpec.Texte("CT_EMail", 69),
            ChampSpec.Entier("CT_Civilite", false, 0, 1, 2),
            ChampSpec.Entier("N_Contact", true, 1, 2, 3),
            ChampSpec.Entier("CT_No")
        };

        private static readonly string[] Cle = { "CT_Num", "CT_Nom", "CT_Prenom" };

        public string NomOnglet { get { return Onglets.Contacts; } }
        public string Libelle { get { return "Contacts"; } }
        public IReadOnlyList<string> ChampsCle { get { return Cle; } }
        public IReadOnlyList<ChampSpec> Champs { get { return Colonnes; } }

        public bool Importer(LigneExcel ligne, SageConnexion sage)
        {
            var compta = sage.Compta;
            string numero = ligne.Texte("CT_Num");
            if (!compta.FactoryClient.ExistNumero(numero))
                throw new InvalidOperationException("Client " + numero + " inexistant dans Sage.");

            IBOClient3 client = compta.FactoryClient.ReadNumero(numero);
            string nom = ligne.Texte("CT_Nom");
            string prenom = ligne.TexteOuVide("CT_Prenom");

            IBOTiersContact3 contact = Trouver(client, nom, prenom);
            bool existe = contact != null;
            if (!existe) contact = (IBOTiersContact3)client.FactoryTiersContact.Create();

            try
            {
                contact.Nom = nom;
                contact.Prenom = prenom;
                contact.Fonction = ligne.TexteOuVide("CT_Fonction");
                contact.Telecom.Telephone = ligne.TexteOuVide("CT_Telephone");
                contact.Telecom.Portable = ligne.TexteOuVide("CT_TelPortable");
                contact.Telecom.EMail = ligne.TexteOuVide("CT_EMail");

                int? civilite = ligne.Entier("CT_Civilite");
                if (civilite.HasValue) contact.Civilite = (ContactCivilite)civilite.Value; // 0 M., 1 Mme, 2 Mlle

                // N_Service / N_Contact = rang dans les paramètres Sage (P_SERVICECPTA / P_CONTACT).
                // À VÉRIFIER sur la base de test : 1 Facturation, 2 Comptabilité, 3 Autre.
                contact.ServiceContact = (IBPServiceContact)compta.FactoryServiceContact.List[ligne.Entier("N_Service").Value];
                contact.TypeContact = (IBPContact)compta.FactoryTypeContacts.List[ligne.Entier("N_Contact").Value];

                if (existe)
                {
                    contact.Write();
                }
                else
                {
                    contact.SetDefault();
                    contact.WriteDefault();
                }
            }
            catch
            {
                if (contact.IsPersistant) contact.Read();
                throw;
            }
            return !existe;
        }

        private static IBOTiersContact3 Trouver(IBOClient3 client, string nom, string prenom)
        {
            foreach (IBOTiersContact3 contact in client.FactoryTiersContact.List)
            {
                if (string.Equals(contact.Nom, nom, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(contact.Prenom ?? string.Empty, prenom, StringComparison.OrdinalIgnoreCase))
                    return contact;
            }
            return null;
        }
    }
}
