using System;
using System.Collections.Generic;
using FlorenceDore.Connecteur.Excel;
using FlorenceDore.Connecteur.Sage;
using Objets100cLib;

namespace FlorenceDore.Connecteur.Import
{
    /// <summary>
    /// Onglet F_FAMILLE_CLIENTS → table F_FAMILLE de Sage, famille de type Détail, comme le prévoit le dictionnaire
    /// du 16/11/2026 (FA_CodeFamille, FA_Type, FA_Intitule). Le suivi de stock n'est pas envoyé : valeur par défaut Sage.
    /// F_FAMILLE est la table des familles d'articles : une famille client dont le code existe déjà (ex. INTERCO,
    /// présent dans les deux onglets du fichier Flowork) est la même fiche Sage et voit son intitulé mis à jour.
    /// Le rattachement d'un client à sa famille passe par la statistique client « Famille client » (ClientImport).
    /// </summary>
    public sealed class FamilleClientImport : IImportOnglet, IAvertissementOnglet
    {
        private static readonly ChampSpec[] Colonnes =
        {
            ChampSpec.Texte("FA_CodeFamille", 10, obligatoire: true, majuscules: true),
            ChampSpec.Entier("FA_Type", false, 0),
            ChampSpec.Texte("FA_Intitule", 69, obligatoire: true)
        };

        private static readonly string[] Cle = { "FA_CodeFamille" };

        private readonly string _statistiqueFamille;

        /// <param name="statistiqueFamille">Statistique client « Famille client » : chaque code y est ajouté comme valeur, si elle existe dans Sage.</param>
        public FamilleClientImport(string statistiqueFamille)
        {
            _statistiqueFamille = statistiqueFamille;
        }

        public string NomOnglet { get { return Onglets.FamillesClients; } }
        public string Libelle { get { return "Familles clients"; } }
        public IReadOnlyList<string> ChampsCle { get { return Cle; } }
        public IReadOnlyList<ChampSpec> Champs { get { return Colonnes; } }

        public bool Importer(LigneExcel ligne, SageConnexion sage)
        {
            string code = ligne.Texte("FA_CodeFamille");
            var fabrique = sage.Gescom.FactoryFamille;

            bool existe = fabrique.ExistCode(FamilleType.FamilleTypeDetail, code);
            IBOFamille3 famille = existe
                ? fabrique.ReadCode(FamilleType.FamilleTypeDetail, code)
                : (IBOFamille3)fabrique.Create();

            try
            {
                if (!existe)
                {
                    famille.FA_CodeFamille = code;
                    famille.FA_Type = FamilleType.FamilleTypeDetail;
                }
                famille.FA_Intitule = ligne.Texte("FA_Intitule");

                if (existe)
                {
                    famille.Write();
                }
                else
                {
                    famille.SetDefault();
                    famille.WriteDefault();
                }
            }
            catch
            {
                if (famille.IsPersistant) famille.Read();
                throw;
            }

            // La famille devient aussi une valeur de la statistique client « Famille client » (liste de la fiche client).
            if (sage.IndexStatistiqueTiers(_statistiqueFamille) > 0)
            {
                try
                {
                    sage.AssurerValeurStatistiqueTiers(_statistiqueFamille, code);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException("Famille enregistrée, mais ajout à la statistique client « " + _statistiqueFamille
                        + " » refusé par Sage (" + ex.Message.Trim() + ").", ex);
                }
            }
            return !existe;
        }

        /// <summary>
        /// Sans la statistique client, les familles sont créées mais ne peuvent être attribuées à aucun client :
        /// avertissement (sans rejet) plutôt qu'un « OK » trompeur (constaté sur la base de test le 30/11/2026).
        /// </summary>
        public string Avertissement(SageConnexion sage)
        {
            if (string.IsNullOrWhiteSpace(_statistiqueFamille))
                return "Statistique « Famille client » non définie dans le connecteur (Config/IntitulesSage.cs) : familles créées, mais non attribuables aux clients.";
            if (sage.IndexStatistiqueTiers(_statistiqueFamille) > 0) return null;
            return "Statistique client « " + _statistiqueFamille + " » absente de Sage : familles créées, mais non attribuables aux clients. "
                + "La créer dans Paramètres société > Tiers > Statistiques, puis relancer l'import.";
        }
    }
}
