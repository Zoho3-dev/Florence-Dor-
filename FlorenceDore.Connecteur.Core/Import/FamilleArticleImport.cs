using System.Collections.Generic;
using FlorenceDore.Connecteur.Excel;
using FlorenceDore.Connecteur.Sage;

namespace FlorenceDore.Connecteur.Import
{
    /// <summary>
    /// Onglet F_FAMILLE_ARTICLES → familles d'articles (type Détail, sans suivi de stock).
    /// </summary>
    public sealed class FamilleArticleImport : IImportOnglet
    {
        private static readonly ChampSpec[] Colonnes =
        {
            ChampSpec.Texte("FA_CodeFamille", 10, obligatoire: true, majuscules: true),
            ChampSpec.Entier("FA_Type", false, 0),
            ChampSpec.Texte("FA_Intitule", 69, obligatoire: true),
            ChampSpec.Entier("FA_SuiviStock", false, 0)
        };

        private static readonly string[] Cle = { "FA_CodeFamille" };

        public string NomOnglet { get { return Onglets.FamillesArticles; } }
        public string Libelle { get { return "Familles d'articles"; } }
        public IReadOnlyList<string> ChampsCle { get { return Cle; } }
        public IReadOnlyList<ChampSpec> Champs { get { return Colonnes; } }

        public bool Importer(LigneExcel ligne, SageConnexion sage)
        {
            return FamilleDetail.Enregistrer(sage, ligne.Texte("FA_CodeFamille"), ligne.Texte("FA_Intitule"), sansSuiviStock: true);
        }
    }
}
