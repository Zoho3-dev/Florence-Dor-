using FlorenceDore.Connecteur.Sage;
using Objets100cLib;

namespace FlorenceDore.Connecteur.Import
{
    /// <summary>
    /// Famille Sage de type Détail (table F_FAMILLE), commune aux familles d'articles et aux familles clients :
    /// un code déjà présent (ex. INTERCO, dans les deux onglets du fichier Flowork) est la même fiche Sage.
    /// </summary>
    internal static class FamilleDetail
    {
        /// <summary>
        /// Crée la famille ou met à jour son intitulé. <paramref name="sansSuiviStock"/> : suivi de stock « Aucun »
        /// écrit à la création (familles d'articles) ; sinon valeur par défaut de Sage. Retourne vrai si créée.
        /// </summary>
        public static bool Enregistrer(SageConnexion sage, string code, string intitule, bool sansSuiviStock)
        {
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
                    if (sansSuiviStock) famille.FA_SuiviStock = SuiviStockType.SuiviStockTypeAucun;
                }
                famille.FA_Intitule = intitule;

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
                // Une fiche existante n'est pas laissée modifiée en mémoire.
                if (famille.IsPersistant) famille.Read();
                throw;
            }
            return !existe;
        }
    }
}
