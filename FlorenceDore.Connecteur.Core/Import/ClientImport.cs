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
    /// Réunion du 01/12/2026 : infos libres 02 à 04 et champs de facture électronique (CT_FE*) importés s'ils sont
    /// renseignés, sans contrôle ; catégorie France / CEE / Export (colonne N_CatTarif du dictionnaire) écrite dans la
    /// catégorie comptable du client, celle qui détermine la TVA des documents. CT_DateMAJ reste réservée au retour.
    /// </summary>
    public sealed class ClientImport : IImportOnglet, IRemarqueImport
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
            // Ajouts au dictionnaire (26/11 et 01/12/2026), en fin d'onglet et facultatifs : les fichiers qui ne les ont
            // pas restent conformes. FA_CodeFamille → statistique client « Famille client ».
            ChampSpec.Texte("FA_CodeFamille", 10, majuscules: true, facultative: true),
            // 1 = France, 2 = CEE, 3 = Export : rang de la catégorie comptable de vente dans Sage. Nommée « catégorie
            // tarifaire » (N_CatTarif) dans le dictionnaire, mais c'est la catégorie comptable qui porte la TVA.
            ChampSpec.EntierFacultatif("N_CatTarif", true, 1, 2, 3)
        };

        private static readonly string[] ChampsFactureElectronique =
            { "CT_FEAssujetti", "CT_FEAutreIdentifType", "CT_FEEntiteType", "CT_FEEmission" };

        private readonly string _infoLibreIdFlowork;
        private readonly string[] _infosLibres;
        private readonly string _statistiqueFamille;

        /// <param name="infosLibres">Intitulés Sage des informations libres qui reçoivent CT_InformationLibre02 à 04.</param>
        public ClientImport(string infoLibreIdFlowork, string[] infosLibres, string statistiqueFamille)
        {
            _infoLibreIdFlowork = infoLibreIdFlowork;
            _infosLibres = infosLibres;
            _statistiqueFamille = statistiqueFamille;
        }

        private static readonly string[] Cle = { "CT_Num" };

        public string NomOnglet { get { return Onglets.Clients; } }
        public string Libelle { get { return "Clients"; } }
        public IReadOnlyList<string> ChampsCle { get { return Cle; } }
        public IReadOnlyList<ChampSpec> Champs { get { return Colonnes; } }

        /// <summary>Informations non bloquantes sur la dernière ligne importée (info libre ou champ FE non écrit).</summary>
        public string DerniereRemarque { get; private set; }

        public bool Importer(LigneExcel ligne, SageConnexion sage)
        {
            DerniereRemarque = null;
            var compta = sage.Compta;
            string numero = ligne.Texte("CT_Num");
            string collectif = ligne.Texte("CG_NumPrinc");
            string pays = ligne.Texte("CT_Pays");
            string payeur = ligne.Texte("CT_NumPayeur");
            bool payeurExterne = payeur != null && payeur != numero;

            bool existe = ControlerReferences(sage, numero, collectif, pays, payeur, payeurExterne);

            // Famille client (colonne facultative) : absente du fichier = fiche inchangée ; vide = statistique effacée.
            bool avecFamille = ligne.AColonne("FA_CodeFamille");
            string famille = ligne.Texte("FA_CodeFamille");
            short indexStatistique = 0;
            if (avecFamille) indexStatistique = PreparerFamille(sage, famille);

            // Catégorie France / CEE / Export (colonne facultative, obligatoire si présente) : contrôlée avant toute écriture.
            IBPCategorieComptaVente categorie = null;
            if (ligne.AColonne("N_CatTarif"))
                categorie = CategorieComptable(sage, ligne.Entier("N_CatTarif").Value);

            IBOClient3 client = existe ? compta.FactoryClient.ReadNumero(numero) : (IBOClient3)compta.FactoryClient.Create();
            try
            {
                RemplirFiche(client, ligne, compta, existe, numero, collectif);

                // Payeur vide ou égal au client : Sage garde le client comme payeur.
                if (payeurExterne) client.TiersPayeur = compta.FactoryClient.ReadNumero(payeur);

                EcrireStatistiqueFamille(client, indexStatistique, famille);

                if (existe)
                {
                    client.Write();
                }
                else
                {
                    client.SetDefault();
                    client.WriteDefault(); // crée aussi le lieu de livraison principal à partir de l'adresse
                }

                // Compléments écrits après la création (SetDefault ne les remet pas à leur valeur par défaut),
                // comme l'ID Flowork dans le Synchroniseur Altaïs.
                EcrireCategorie(client, categorie, existe);
                EcrireIdFlowork(client, ligne.Texte("CT_InformationLibre01"), existe);
                var remarques = new List<string>();
                EcrireInfosLibres(client, ligne, remarques);
                EcrireFactureElectronique(client, ligne, remarques);
                if (remarques.Count > 0) DerniereRemarque = string.Join(" ; ", remarques);
            }
            catch
            {
                if (client.IsPersistant) client.Read();
                throw;
            }
            return !existe;
        }

        /// <summary>Contrôles d'existence avant toute écriture (numéro, compte collectif, pays, payeur) ; true si le client existe déjà.</summary>
        private static bool ControlerReferences(SageConnexion sage, string numero, string collectif, string pays, string payeur, bool payeurExterne)
        {
            var compta = sage.Compta;
            bool existe = compta.FactoryClient.ExistNumero(numero);
            if (!existe && compta.FactoryTiers.ExistNumero(numero))
                throw new InvalidOperationException("Le numéro " + numero + " est déjà utilisé par un tiers qui n'est pas un client.");
            if (!compta.FactoryCompteG.ExistNumero(collectif))
                throw new InvalidOperationException("Compte collectif " + collectif + " inexistant dans Sage.");
            if (pays != null && !sage.PaysExiste(pays))
                throw new InvalidOperationException("Pays « " + pays + " » absent de la table des pays Sage.");
            if (payeurExterne && !compta.FactoryClient.ExistNumero(payeur))
                throw new DependanceAbsenteException("Compte payeur " + payeur + " inexistant dans Sage.");
            return existe;
        }

        /// <summary>Index de la statistique « Famille client » ; famille renseignée : contrôlée et ajoutée à la liste de la statistique.</summary>
        private short PreparerFamille(SageConnexion sage, string famille)
        {
            short indexStatistique = sage.IndexStatistiqueTiers(_statistiqueFamille);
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
            return indexStatistique;
        }

        /// <summary>Recopie la ligne sur la fiche : numéro (création), intitulé, compte collectif, identification, adresse, téléphone et e-mail.</summary>
        private static void RemplirFiche(IBOClient3 client, LigneExcel ligne, BSCPTAApplication100c compta, bool existe, string numero, string collectif)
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
        }

        /// <summary>Famille dans la statistique « Famille client » de la fiche (vide = effacée) ; rien si l'index est 0.</summary>
        private void EcrireStatistiqueFamille(IBOClient3 client, short indexStatistique, string famille)
        {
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
        }

        /// <summary>Catégorie comptable de vente de rang 1, 2 ou 3 dans Sage (France, CEE, Export).</summary>
        private static IBPCategorieComptaVente CategorieComptable(SageConnexion sage, int rang)
        {
            return SageConnexion.ElementDeRang<IBPCategorieComptaVente>(sage.Gescom.FactoryCategorieComptaVente.List, rang)
                ?? throw new InvalidOperationException("Catégorie comptable de vente n° " + rang
                    + " inexistante dans Sage (Paramètres société > Comptabilité > Catégories comptables).");
        }

        private static void EcrireCategorie(IBOClient3 client, IBPCategorieComptaVente categorie, bool existe)
        {
            if (categorie == null) return;
            try
            {
                client.CategorieCompta = (IBICategorieCompta)categorie;
                client.Write();
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("Client " + (existe ? "mis à jour" : "créé") + ", mais catégorie comptable « "
                    + categorie.Intitule + " » refusée par Sage (" + ex.Message.Trim() + ").", ex);
            }
        }

        private void EcrireIdFlowork(IBOClient3 client, string idFlowork, bool existe)
        {
            if (idFlowork == null) return;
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

        /// <summary>
        /// CT_InformationLibre02 à 04, écrites seulement si elles sont renseignées (une cellule vide ne les efface pas).
        /// Une info libre absente de Sage ou refusée n'empêche pas l'import du client : remarque sur la ligne.
        /// </summary>
        private void EcrireInfosLibres(IBOClient3 client, LigneExcel ligne, List<string> remarques)
        {
            for (int i = 0; i < _infosLibres.Length; i++)
            {
                string champ = "CT_InformationLibre0" + (i + 2);
                string valeur = ligne.Texte(champ);
                if (valeur == null) continue;
                try
                {
                    client.InfoLibre[_infosLibres[i]] = valeur;
                    client.Write();
                }
                catch (Exception ex)
                {
                    client.Read();
                    remarques.Add(champ + " non importée : information libre « " + _infosLibres[i] + " » refusée par Sage ("
                        + ex.Message.Trim() + ")");
                }
            }
        }

        /// <summary>
        /// Champs de facture électronique, importés tels quels quand Flowork les renseigne (pas de contrôle de cohérence :
        /// Florence Doré les fiabilise avec Sage Data Clean Control). CT_FEDateSynchro n'est pas écrite : les Objets
        /// Métiers l'exposent en lecture seule, c'est Sage qui la date. Refus de Sage : remarque, le client reste importé.
        /// </summary>
        private static void EcrireFactureElectronique(IBOClient3 client, LigneExcel ligne, List<string> remarques)
        {
            bool renseigne = false;
            foreach (string champ in ChampsFactureElectronique)
                if (ligne.Texte(champ) != null) renseigne = true;
            if (!renseigne) return;

            try
            {
                int? valeur;
                if ((valeur = ligne.Entier("CT_FEAssujetti")).HasValue) client.CT_FEAssujetti = (AssujettissementType)valeur.Value;
                if ((valeur = ligne.Entier("CT_FEAutreIdentifType")).HasValue) client.CT_FEAutreIdentifType = (IdentifiantType)valeur.Value;
                if ((valeur = ligne.Entier("CT_FEEntiteType")).HasValue) client.CT_FEEntiteType = (EntiteType)valeur.Value;
                if ((valeur = ligne.Entier("CT_FEEmission")).HasValue) client.CT_FEEmission = (EmissionType)valeur.Value;
                client.Write();
            }
            catch (Exception ex)
            {
                client.Read();
                remarques.Add("Champs de facture électronique non importés : refusés par Sage (" + ex.Message.Trim() + ")");
            }
        }
    }
}
