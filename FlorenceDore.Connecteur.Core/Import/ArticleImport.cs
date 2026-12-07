using System;
using System.Collections.Generic;
using FlorenceDore.Connecteur.Excel;
using FlorenceDore.Connecteur.Sage;
using Objets100cLib;

namespace FlorenceDore.Connecteur.Import
{
    /// <summary>
    /// Onglet F_ARTICLE → articles. La clé commune Flowork / Sage est AR_Ref.
    /// Unité de vente et nature : valeurs par défaut de Sage (héritées de la famille).
    /// </summary>
    public sealed class ArticleImport : IImportOnglet
    {
        private static readonly ChampSpec[] Colonnes =
        {
            ChampSpec.Texte("AR_Ref", 18, obligatoire: true, majuscules: true),
            ChampSpec.Texte("AR_Design", 69, obligatoire: true),
            ChampSpec.Texte("FA_CodeFamille", 10, obligatoire: true, majuscules: true),
            ChampSpec.Entier("AR_UniteVen", false, 1),
            ChampSpec.Decimal("AR_PrixVen"),
            ChampSpec.Entier("AR_PrixTTC", false, 0, 1),
            ChampSpec.Entier("AR_SuiviStock", false, 0),
            ChampSpec.Texte("AR_Langue1", 69),
            ChampSpec.Texte("AR_Langue2", 69),
            ChampSpec.Entier("AR_Nature", false, 2),
            // Le dictionnaire du 16/11 indique smallint, mais un code taxe Sage est un texte (ex. « V20 »).
            ChampSpec.Texte("AR_CodeTaxe", 5, majuscules: true),
            ChampSpec.Decimal("AR_TauxTaxe"),
            ChampSpec.Texte("AR_CompteComptableVente", 13)
        };

        private readonly string _compteVenteDefaut;
        private readonly string _categorieComptaVente;
        private readonly Func<string, string> _codeTaxeSage;
        private IBPCategorieComptaVente _categorie;
        private bool _categorieCherchee;

        /// <param name="categorieComptaVente">Catégorie comptable de vente écrite sur l'article ; vide = « Vente France ».</param>
        /// <param name="codeTaxeSage">Code taxe Sage d'un code Flowork (paramètre CorrespondanceCodesTaxe, ex. V20 → 4).</param>
        public ArticleImport(string compteVenteDefaut, string categorieComptaVente, Func<string, string> codeTaxeSage)
        {
            _compteVenteDefaut = compteVenteDefaut;
            _categorieComptaVente = string.IsNullOrWhiteSpace(categorieComptaVente)
                ? Config.Parametres.CategorieComptaVenteParDefaut
                : categorieComptaVente.Trim();
            _codeTaxeSage = codeTaxeSage;
        }

        private static readonly string[] Cle = { "AR_Ref" };

        public string NomOnglet { get { return Onglets.Articles; } }
        public string Libelle { get { return "Articles"; } }
        public IReadOnlyList<string> ChampsCle { get { return Cle; } }
        public IReadOnlyList<ChampSpec> Champs { get { return Colonnes; } }

        public bool Importer(LigneExcel ligne, SageConnexion sage)
        {
            string reference = ligne.Texte("AR_Ref");
            string codeFamille = ligne.Texte("FA_CodeFamille");

            if (!sage.Gescom.FactoryFamille.ExistCode(FamilleType.FamilleTypeDetail, codeFamille))
                throw new InvalidOperationException("Famille " + codeFamille + " inexistante dans Sage.");

            // Contrôlés avant toute écriture (comme ClientImport) : une ligne rejetée ne laisse pas d'article créé.
            string compte = ligne.Texte("AR_CompteComptableVente") ?? _compteVenteDefaut;
            string codeTaxe = ControlerParamComptaVente(ligne, compte, sage);

            var fabrique = sage.Gescom.FactoryArticle;
            bool existe = fabrique.ExistReference(reference);
            IBOArticle3 article = existe ? fabrique.ReadReference(reference) : (IBOArticle3)fabrique.Create();

            try
            {
                if (!existe)
                {
                    article.AR_Ref = reference;
                    // Le mode de suivi de stock ne peut plus être modifié une fois l'article créé.
                    article.AR_SuiviStock = SuiviStockType.SuiviStockTypeAucun;
                }
                article.Famille = sage.Gescom.FactoryFamille.ReadCode(FamilleType.FamilleTypeDetail, codeFamille);
                article.AR_Design = ligne.Texte("AR_Design");
                article.AR_PrixTTC = ligne.Entier("AR_PrixTTC") == 1;
                article.AR_Langue1 = ligne.TexteOuVide("AR_Langue1");
                article.AR_Langue2 = ligne.TexteOuVide("AR_Langue2");
                double? prix = ligne.Decimal("AR_PrixVen");
                if (prix.HasValue) article.AR_PrixVen = prix.Value;

                if (existe)
                {
                    article.Write();
                }
                else
                {
                    article.SetDefault();
                    article.WriteDefault();
                }
            }
            catch
            {
                if (article.IsPersistant) article.Read();
                throw;
            }

            try
            {
                EcrireParamComptaVente(article, compte, codeTaxe, sage);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("Article enregistré, mais paramétrage comptable en erreur : " + ex.Message, ex);
            }
            return !existe;
        }

        /// <summary>
        /// Compte de vente, code taxe et catégorie comptable de vente : contrôlés avant d'écrire l'article.
        /// Retourne le code taxe Sage (null si AR_CodeTaxe est vide).
        /// </summary>
        private string ControlerParamComptaVente(LigneExcel ligne, string compte, SageConnexion sage)
        {
            string codeFlowork = ligne.Texte("AR_CodeTaxe");
            string codeTaxe = _codeTaxeSage(codeFlowork);

            if (!sage.Compta.FactoryCompteG.ExistNumero(compte))
                throw new InvalidOperationException("Compte de vente " + compte + " inexistant dans Sage.");
            if (codeTaxe != null && !sage.Compta.FactoryTaxe.ExistCode(codeTaxe))
                throw new InvalidOperationException("Code taxe " + codeTaxe
                    + (codeTaxe != codeFlowork ? " (correspondance de " + codeFlowork + ")" : string.Empty)
                    + " inexistant dans Sage : renseigner la correspondance dans Paramètres > Règles d'import et d'export (ex. " + codeFlowork + "=4).");
            if (TrouverCategorie(sage) == null)
                throw new InvalidOperationException("Catégorie comptable de vente « " + _categorieComptaVente
                    + " » inexistante dans Sage (Paramètres société > Comptabilité > Catégories comptables) : "
                    + "corriger « Catégorie comptable de vente » dans Paramètres > Règles d'import et d'export.");
            return codeTaxe;
        }

        /// <summary>
        /// Compte de vente et code taxe sur la fiche comptable de l'article (catégorie de vente configurée).
        /// Le taux (AR_TauxTaxe) n'est pas importé : il est porté par le code taxe dans Sage.
        /// </summary>
        private void EcrireParamComptaVente(IBOArticle3 article, string compte, string codeTaxe, SageConnexion sage)
        {
            IBOArticleParamCompta3 param = TrouverParamVente(article);
            bool nouveau = param == null;
            if (nouveau)
            {
                param = (IBOArticleParamCompta3)article.FactoryArticleParamCompta.Create();
                param.CategorieCompta = TrouverCategorie(sage);
            }

            try
            {
                param.CompteG = sage.Compta.FactoryCompteG.ReadNumero(compte);
                if (codeTaxe != null)
                    param.Taxe[1] = sage.Compta.FactoryTaxe.ReadCode(codeTaxe);

                if (nouveau) param.WriteDefault();
                else param.Write();
            }
            catch
            {
                // Comme pour l'article : une ligne existante n'est pas laissée modifiée en mémoire.
                if (param.IsPersistant) param.Read();
                throw;
            }
        }

        private IBOArticleParamCompta3 TrouverParamVente(IBOArticle3 article)
        {
            foreach (IBOArticleParamCompta3 param in article.FactoryArticleParamCompta.QueryVente())
            {
                if (string.Equals((param.CategorieCompta.Intitule ?? string.Empty).Trim(), _categorieComptaVente, StringComparison.OrdinalIgnoreCase))
                    return param;
            }
            return null;
        }

        /// <summary>
        /// Catégorie comptable de vente configurée, null si absente de Sage. Cherchée une fois par import (la liste
        /// des catégories ne change pas pendant le traitement) ; la même règle sert au contrôle et à l'écriture.
        /// </summary>
        private IBPCategorieComptaVente TrouverCategorie(SageConnexion sage)
        {
            if (_categorieCherchee) return _categorie;
            _categorieCherchee = true;
            foreach (IBPCategorieComptaVente categorie in sage.Gescom.FactoryCategorieComptaVente.List)
            {
                if (string.Equals((categorie.Intitule ?? string.Empty).Trim(), _categorieComptaVente, StringComparison.OrdinalIgnoreCase))
                {
                    _categorie = categorie;
                    break;
                }
            }
            return _categorie;
        }
    }
}
