/*
 * ImportRowResult.cs — Modèle de résultat et énumérations associées à l'import ligne à ligne.
 *
 * Rôle : décrire le statut et le contenu cellulaire de chaque ligne traitée.
 * Responsabilité : typer les catégories d'import, les filtres statistiques et les états de ligne.
 * Utilité : alimente le tableau de détail, l'export CSV et les badges de statut dans l'UI.
 * Interactions : ImportResult, ImportRowColumns, ImportHistoryStore ; consommé par les vues UI.
 */
using System.Collections.Generic;

namespace FlorenceDore.Connecteur.App.Models
{
    /// <summary>État de traitement d'une ligne importée.</summary>
    public enum ImportRowStatus
    {
        /// <summary>Ligne ayant entraîné une création d'enregistrement.</summary>
        Created,

        /// <summary>Ligne ayant entraîné une mise à jour d'enregistrement existant.</summary>
        Updated,

        /// <summary>Ligne rejetée ou en échec de traitement.</summary>
        Error,

        /// <summary>Document déjà présent dans Sage (anti-doublon) : ni créé ni modifié, ce n'est pas une erreur.</summary>
        AlreadyImported
    }

    /// <summary>Catégorie métier d'un import (détermine colonnes et icône).</summary>
    public enum ImportKind
    {
        /// <summary>Import complet : tous les onglets du fichier Flowork, dans l'ordre imposé.</summary>
        Complet,

        /// <summary>Onglet F_FAMILLE_CLIENTS.</summary>
        FamillesClients,

        /// <summary>Onglet F_COMPTETCLIENTS.</summary>
        Clients,

        /// <summary>Onglet F_CONTACT CLIENT.</summary>
        Contacts,

        /// <summary>Onglet Client Lieu Livraison.</summary>
        LieuxLivraison,

        /// <summary>Onglet F_FAMILLE_ARTICLES.</summary>
        FamillesArticles,

        /// <summary>Onglet F_ARTICLE.</summary>
        Articles,

        /// <summary>Onglets F_DOCENTETE et F_DOC_LIGNES VENTES : documents de vente importés en bons de livraison (3) ou factures (6).</summary>
        DocumentsVente
    }

    /// <summary>Filtre appliqué sur les statistiques ligne à ligne dans le dialogue de détail.</summary>
    public enum StatFilter
    {
        /// <summary>Toutes les lignes, sans filtre.</summary>
        All,

        /// <summary>Uniquement les lignes créées.</summary>
        Created,

        /// <summary>Uniquement les lignes mises à jour.</summary>
        Updated,

        /// <summary>Uniquement les lignes en erreur.</summary>
        Error
    }

    /// <summary>
    /// Résultat d'une ligne importée, affiché dans le dialogue de détail des statistiques.
    /// </summary>
    public class ImportRowResult
    {
        /// <summary>Numéro de ligne dans le fichier source.</summary>
        public int LineNumber { get; set; }

        /// <summary>Statut de traitement de la ligne.</summary>
        public ImportRowStatus Status { get; set; }

        /// <summary>Onglet d'origine de la ligne : il détermine ce que le double-clic ouvre dans Sage (document, client, article).</summary>
        public ImportKind Kind { get; set; }

        /// <summary>Valeurs des colonnes indexées par leur nom technique.</summary>
        public Dictionary<string, string> Cells { get; set; } = new Dictionary<string, string>();

        /// <summary>Message d'erreur associé, vide si la ligne a réussi.</summary>
        public string Error { get; set; } = "";
    }
}
