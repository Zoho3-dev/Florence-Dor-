using System;
using System.Collections.Generic;
using FlorenceDore.Connecteur.Excel;
using FlorenceDore.Connecteur.Sage;
using Objets100cLib;

namespace FlorenceDore.Connecteur.Import
{
    /// <summary>
    /// Onglet « Client Lieu Livraison » → lieux de livraison. Clé : CT_Num + LI_Intitule.
    /// LI_No est attribué par Sage ; N_Expedition et N_Condition prennent la valeur par défaut de Sage ;
    /// LI_Commentaire est écrit (IBOClientLivraison3.LI_Commentaire ; il était à tort noté « non exposé » avant le 01/12/2026).
    /// </summary>
    public sealed class LieuLivraisonImport : IImportOnglet
    {
        private static readonly ChampSpec[] Colonnes =
        {
            ChampSpec.Entier("LI_No"),
            ChampSpec.Texte("CT_Num", 17, obligatoire: true, majuscules: true),
            ChampSpec.Texte("LI_Intitule", 69, obligatoire: true),
            ChampSpec.Texte("LI_Adresse", 35),
            ChampSpec.Texte("LI_Complement", 35),
            ChampSpec.Texte("LI_CodePostal", 9),
            ChampSpec.Texte("LI_Ville", 35),
            ChampSpec.Texte("LI_CodeRegion", 25),
            ChampSpec.Texte("LI_Pays", 35),
            ChampSpec.Texte("LI_Contact", 35),
            ChampSpec.Entier("N_Expedition"),
            ChampSpec.Entier("N_Condition"),
            ChampSpec.Entier("LI_Principal", false, 0, 1),
            ChampSpec.Texte("LI_Telephone", 21),
            ChampSpec.Texte("LI_Telecopie", 21),
            ChampSpec.Texte("LI_EMail", 69),
            ChampSpec.Texte("LI_Commentaire", 69)
        };

        private static readonly string[] Cle = { "CT_Num", "LI_Intitule" };

        public string NomOnglet { get { return Onglets.LieuxLivraison; } }
        public string Libelle { get { return "Lieux de livraison"; } }
        public IReadOnlyList<string> ChampsCle { get { return Cle; } }
        public IReadOnlyList<ChampSpec> Champs { get { return Colonnes; } }

        public bool Importer(LigneExcel ligne, SageConnexion sage)
        {
            var compta = sage.Compta;
            string numero = ligne.Texte("CT_Num");
            if (!compta.FactoryClient.ExistNumero(numero))
                throw new InvalidOperationException("Client " + numero + " inexistant dans Sage.");

            IBOClient3 client = compta.FactoryClient.ReadNumero(numero);
            string intitule = ligne.Texte("LI_Intitule");
            bool principal = ligne.Entier("LI_Principal") == 1;

            IBOClientLivraison3 lieu = Trouver(client, intitule);
            // À la création du client, Sage crée déjà un lieu principal à partir de sa fiche :
            // on le met à jour au lieu d'en créer un second (seulement celui-là, voir LieuCreeParSage).
            if (lieu == null && principal) lieu = LieuCreeParSage(client);
            bool existe = lieu != null;
            if (!existe) lieu = (IBOClientLivraison3)client.FactoryClientLivraison.Create();

            try
            {
                lieu.LI_Intitule = intitule;
                lieu.LI_Contact = ligne.TexteOuVide("LI_Contact");
                lieu.LI_Commentaire = ligne.TexteOuVide("LI_Commentaire");
                lieu.Adresse.Adresse = ligne.TexteOuVide("LI_Adresse");
                lieu.Adresse.Complement = ligne.TexteOuVide("LI_Complement");
                lieu.Adresse.CodePostal = ligne.TexteOuVide("LI_CodePostal");
                lieu.Adresse.Ville = ligne.TexteOuVide("LI_Ville");
                lieu.Adresse.CodeRegion = ligne.TexteOuVide("LI_CodeRegion");
                lieu.Adresse.Pays = ligne.TexteOuVide("LI_Pays");
                lieu.Telecom.Telephone = ligne.TexteOuVide("LI_Telephone");
                lieu.Telecom.Telecopie = ligne.TexteOuVide("LI_Telecopie");
                lieu.Telecom.EMail = ligne.TexteOuVide("LI_EMail");

                if (existe)
                {
                    lieu.Write();
                }
                else
                {
                    lieu.SetDefault();
                    lieu.WriteDefault();
                }
            }
            catch
            {
                if (lieu.IsPersistant) lieu.Read();
                throw;
            }

            if (principal)
            {
                try
                {
                    client.LivraisonPrincipal = lieu;
                    client.Write();
                }
                catch (Exception ex)
                {
                    // Le lieu est enregistré : le client est relu pour ne pas garder en mémoire une désignation refusée.
                    client.Read();
                    throw new InvalidOperationException("Lieu enregistré, mais désignation comme lieu principal refusée par Sage ("
                        + ex.Message.Trim() + ").", ex);
                }
            }
            return !existe;
        }

        /// <summary>
        /// Lieu principal créé par Sage avec le client, reconnu à son intitulé (celui du client) ; null sinon.
        /// Un autre lieu principal (déjà importé, peut-être utilisé par des documents) n'est jamais renommé ni
        /// réécrit : le lieu reçu est créé à côté, puis désigné principal.
        /// </summary>
        private static IBOClientLivraison3 LieuCreeParSage(IBOClient3 client)
        {
            IBOClientLivraison3 lieu;
            try { lieu = client.LivraisonPrincipal; }
            catch { return null; } // client sans lieu de livraison
            return lieu != null && string.Equals((lieu.LI_Intitule ?? string.Empty).Trim(), (client.CT_Intitule ?? string.Empty).Trim(),
                                                 StringComparison.OrdinalIgnoreCase)
                ? lieu
                : null;
        }

        /// <summary>Lieu de livraison du client portant cet intitulé (sans tenir compte des majuscules), null sinon.</summary>
        internal static IBOClientLivraison3 Trouver(IBOClient3 client, string intitule)
        {
            foreach (IBOClientLivraison3 lieu in client.FactoryClientLivraison.List)
            {
                if (string.Equals(lieu.LI_Intitule, intitule, StringComparison.OrdinalIgnoreCase))
                    return lieu;
            }
            return null;
        }
    }
}
