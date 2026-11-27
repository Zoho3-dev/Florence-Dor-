using System;
using System.Collections.Generic;
using FlorenceDore.Connecteur.Commun;
using FlorenceDore.Connecteur.Excel;
using FlorenceDore.Connecteur.Sage;
using Objets100cLib;

namespace FlorenceDore.Connecteur.Import
{
    /// <summary>
    /// Onglet F_COMPTETCLIENTS → clients.
    /// Non importés (dictionnaire « NON » ou réservés au retour) : CT_DateMAJ, CT_FE*, infos libres 02 à 04.
    /// </summary>
    public sealed class ClientImport : IImportOnglet
    {
        private static readonly ChampSpec[] Colonnes =
        {
            ChampSpec.Texte("CT_Num", 17, obligatoire: true, majuscules: true),
            ChampSpec.Texte("CT_Intitule", 69, obligatoire: true),
            ChampSpec.Entier("CT_Type", false, 0),
            ChampSpec.Texte("CG_NumPrinc", 13, obligatoire: true, majuscules: true),
            ChampSpec.Texte("CT_Classement", 17),
            ChampSpec.Texte("CT_Contact", 35),
            ChampSpec.Texte("CT_Adresse", 35),
            ChampSpec.Texte("CT_Complement", 35),
            ChampSpec.Texte("CT_CodePostal", 9),
            ChampSpec.Texte("CT_Ville", 35),
            ChampSpec.Texte("CT_CodeRegion", 25),
            ChampSpec.Texte("CT_Pays", 35),
            ChampSpec.Texte("CT_Identifiant", 25),
            ChampSpec.Texte("CT_Siret", 14),
            ChampSpec.Texte("CT_InformationLibre01", 21),
            ChampSpec.Texte("CT_InformationLibre02", 21),
            ChampSpec.Texte("CT_InformationLibre03", 21),
            ChampSpec.Texte("CT_InformationLibre04", 21),
            ChampSpec.Texte("CT_Telephone", 21),
            ChampSpec.Texte("CT_EMail", 69),
            ChampSpec.Date("CT_DateMAJ"),
            ChampSpec.Entier("CT_FEAssujetti", false, 0, 1),
            ChampSpec.Entier("CT_FEAutreIdentifType", false, 0, 1, 2, 3, 4, 5, 6),
            ChampSpec.Entier("CT_FEEntiteType", false, 0, 1, 2),
            ChampSpec.Entier("CT_FEEmission", false, 0, 1, 2, 3, 4),
            ChampSpec.Date("CT_FEDateSynchro"),
            ChampSpec.Texte("CT_NumPayeur", 17, majuscules: true),
            // Ajout du 26/11/2026 (hors dictionnaire du 16/11) : famille du client, code de l'onglet F_FAMILLE_CLIENTS,
            // écrit dans la statistique client « Famille client ». Facultative : les fichiers sans cette colonne restent conformes.
            ChampSpec.Texte("FA_CodeFamille", 10, majuscules: true, facultative: true)
        };

        private readonly string _infoLibreIdFlowork;
        private readonly string _statistiqueFamille;

        public ClientImport(string infoLibreIdFlowork, string statistiqueFamille)
        {
            _infoLibreIdFlowork = infoLibreIdFlowork;
            _statistiqueFamille = statistiqueFamille;
        }

        private static readonly string[] Cle = { "CT_Num" };

        public string NomOnglet { get { return Onglets.Clients; } }
        public string Libelle { get { return "Clients"; } }
        public IReadOnlyList<string> ChampsCle { get { return Cle; } }
        public IReadOnlyList<ChampSpec> Champs { get { return Colonnes; } }

        public bool Importer(LigneExcel ligne, SageConnexion sage)
        {
            var compta = sage.Compta;
            string numero = ligne.Texte("CT_Num");
            string collectif = ligne.Texte("CG_NumPrinc");
            string pays = ligne.Texte("CT_Pays");
            string payeur = ligne.Texte("CT_NumPayeur");
            bool payeurExterne = payeur != null && payeur != numero;

            bool existe = compta.FactoryClient.ExistNumero(numero);
            if (!existe && compta.FactoryTiers.ExistNumero(numero))
                throw new InvalidOperationException("Le numéro " + numero + " est déjà utilisé par un tiers qui n'est pas un client.");
            if (!compta.FactoryCompteG.ExistNumero(collectif))
                throw new InvalidOperationException("Compte collectif " + collectif + " inexistant dans Sage.");
            if (pays != null && !sage.PaysExiste(pays))
                throw new InvalidOperationException("Pays « " + pays + " » absent de la table des pays Sage.");
            if (payeurExterne && !compta.FactoryClient.ExistNumero(payeur))
                throw new DependanceAbsenteException("Compte payeur " + payeur + " inexistant dans Sage.");

            // Famille client (colonne facultative) : absente du fichier = fiche inchangée ; vide = statistique effacée.
            bool avecFamille = ligne.AColonne("FA_CodeFamille");
            string famille = ligne.Texte("FA_CodeFamille");
            short indexStatistique = 0;
            if (avecFamille)
            {
                indexStatistique = sage.IndexStatistiqueTiers(_statistiqueFamille);
                if (famille != null)
                {
                    if (indexStatistique == 0)
                        throw new InvalidOperationException("Statistique client « " + _statistiqueFamille + " » absente de Sage "
                            + "(Paramètres société > Tiers > Statistiques) : famille " + famille + " non attribuable.");
                    if (!sage.Gescom.FactoryFamille.ExistCode(FamilleType.FamilleTypeDetail, famille))
                        throw new InvalidOperationException("Famille client " + famille + " inexistante dans Sage.");
                    try
                    {
                        sage.AssurerValeurStatistiqueTiers(_statistiqueFamille, famille);
                    }
                    catch (Exception ex)
                    {
                        throw new InvalidOperationException("Statistique client « " + _statistiqueFamille + " » : ajout de la valeur "
                            + famille + " à sa liste refusé par Sage (" + ex.Message.Trim() + ").", ex);
                    }
                }
            }

            IBOClient3 client = existe ? compta.FactoryClient.ReadNumero(numero) : (IBOClient3)compta.FactoryClient.Create();
            try
            {
                if (!existe) client.CT_Num = numero;
                client.CT_Intitule = ligne.Texte("CT_Intitule");
                client.CompteGPrinc = compta.FactoryCompteG.ReadNumero(collectif);
                client.CT_Classement = ligne.TexteOuVide("CT_Classement");
                client.CT_Contact = ligne.TexteOuVide("CT_Contact");
                client.CT_Identifiant = ligne.TexteOuVide("CT_Identifiant");
                client.CT_Siret = ligne.TexteOuVide("CT_Siret");

                client.Adresse.Adresse = ligne.TexteOuVide("CT_Adresse");
                client.Adresse.Complement = ligne.TexteOuVide("CT_Complement");
                client.Adresse.CodePostal = ligne.TexteOuVide("CT_CodePostal");
                client.Adresse.Ville = ligne.TexteOuVide("CT_Ville");
                client.Adresse.CodeRegion = ligne.TexteOuVide("CT_CodeRegion");
                client.Adresse.Pays = ligne.TexteOuVide("CT_Pays");

                client.Telecom.Telephone = ligne.TexteOuVide("CT_Telephone");
                client.Telecom.EMail = ligne.TexteOuVide("CT_EMail");

                // Payeur vide ou égal au client : Sage garde le client comme payeur.
                if (payeurExterne) client.TiersPayeur = compta.FactoryClient.ReadNumero(payeur);

                if (indexStatistique > 0)
                {
                    try
                    {
                        client.CT_Stat[indexStatistique] = famille ?? string.Empty;
                    }
                    catch (Exception ex)
                    {
                        throw new InvalidOperationException("Statistique client « " + _statistiqueFamille + " » (n° " + indexStatistique
                            + " dans Sage) : famille " + famille + " refusée (" + ex.Message.Trim() + ").", ex);
                    }
                }

                if (existe)
                {
                    client.Write();
                }
                else
                {
                    client.SetDefault();
                    client.WriteDefault(); // crée aussi le lieu de livraison principal à partir de l'adresse
                }

                // Info libre écrite après la création, comme dans le Synchroniseur Altaïs.
                string idFlowork = ligne.Texte("CT_InformationLibre01");
                if (idFlowork != null)
                {
                    try
                    {
                        client.InfoLibre[_infoLibreIdFlowork] = idFlowork;
                        client.Write();
                    }
                    catch (Exception ex)
                    {
                        throw new InvalidOperationException("Client " + (existe ? "mis à jour" : "créé") + ", mais information libre « "
                            + _infoLibreIdFlowork + " » refusée par Sage (" + ex.Message.Trim() + ") : vérifier qu'elle existe sous ce nom "
                            + "(Paramètres société > Tiers > Informations libres).", ex);
                    }
                }
            }
            catch
            {
                if (client.IsPersistant) client.Read();
                throw;
            }
            return !existe;
        }
    }
}
