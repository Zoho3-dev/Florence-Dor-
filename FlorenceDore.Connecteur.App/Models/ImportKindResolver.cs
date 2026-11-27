/*
 * ---------------------------------------------------------------------------
 * Fichier : Models/ImportKindResolver.cs
 * Rôle : Correspondance entre type d'import, onglet Flowork, libellé affiché et glyphe.
 * Responsabilité : Source unique des libellés et icônes des cartes et des lignes d'historique.
 * Utilité : Harmoniser l'iconographie (Segoe MDL2 Assets) entre tableau de bord, historique et détail.
 * Interactions : ImportKind, Onglets (moteur) ; consommé par MainForm.Dashboard, HistoryRowBuilder,
 *   ImportHistoryStore et RunDrawer (via ImportRowColumns).
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Linq;
using FlorenceDore.Connecteur.Import;

namespace FlorenceDore.Connecteur.App.Models
{
    /// <summary>
    /// Utilitaire de classification des imports et de sélection de leur icône.
    /// </summary>
    internal static class ImportKindResolver
    {
        /// <summary>Libellé de l'import complet (historique et carte).</summary>
        public const string LibelleComplet = "Import complet";

        /// <summary>Libellé des traitements d'export (historique).</summary>
        public const string LibelleExportRetour = "Export fichier retour";

        private static readonly (ImportKind Kind, string Onglet, string Libelle, string Glyphe)[] Table =
        {
            (ImportKind.Complet, null, LibelleComplet, ""),
            (ImportKind.FamillesClients, Onglets.FamillesClients, "Familles clients", ""),
            (ImportKind.Clients, Onglets.Clients, "Comptes clients", ""),
            (ImportKind.Contacts, Onglets.Contacts, "Contacts", ""),
            (ImportKind.LieuxLivraison, Onglets.LieuxLivraison, "Lieux de livraison", ""),
            (ImportKind.FamillesArticles, Onglets.FamillesArticles, "Familles articles", ""),
            (ImportKind.Articles, Onglets.Articles, "Articles", "")
        };

        /// <summary>Documents de vente : deux onglets (entêtes et lignes) traités ensemble, sous l'onglet des entêtes.</summary>
        private static readonly (ImportKind Kind, string Onglet, string Libelle, string Glyphe)[] TableDocuments =
        {
            (ImportKind.DocumentsVente, Onglets.DocumentsVente, DocumentVenteImport.Libelle, GlypheDocuments),
            (ImportKind.DocumentsVente, Onglets.LignesVente, DocumentVenteImport.Libelle, GlypheDocuments)
        };

        private static IEnumerable<(ImportKind Kind, string Onglet, string Libelle, string Glyphe)> Toutes => Table.Concat(TableDocuments);

        /// <summary>Glyphe des documents de vente.</summary>
        public const string GlypheDocuments = "";

        /// <summary>Libellé affiché d'un type d'import.</summary>
        public static string Libelle(ImportKind kind) => Toutes.First(t => t.Kind == kind).Libelle;

        /// <summary>Nom de l'onglet Flowork d'un type d'import (null pour l'import complet ; F_DOCENTETE pour les documents).</summary>
        public static string Onglet(ImportKind kind) => Toutes.First(t => t.Kind == kind).Onglet;

        /// <summary>Type d'import d'un onglet Flowork.</summary>
        public static ImportKind FromOnglet(string onglet)
        {
            foreach (var t in Toutes)
                if (string.Equals(t.Onglet, onglet, StringComparison.OrdinalIgnoreCase))
                    return t.Kind;
            return ImportKind.Complet;
        }

        /// <summary>
        /// Type d'import d'un traitement : tous les onglets traités relèvent du même type (un onglet, ou les deux
        /// onglets des documents de vente) → ce type, sinon import complet.
        /// </summary>
        public static ImportKind FromOnglets(IList<string> onglets)
        {
            if (onglets == null || onglets.Count == 0) return ImportKind.Complet;
            List<ImportKind> kinds = onglets.Select(FromOnglet).Distinct().ToList();
            return kinds.Count == 1 ? kinds[0] : ImportKind.Complet;
        }

        /// <summary>
        /// Détermine le type d'import à partir du libellé affiché.
        /// </summary>
        /// <param name="importName">Libellé de l'import tel qu'enregistré ou affiché.</param>
        /// <returns>Catégorie métier correspondante (import complet par défaut).</returns>
        public static ImportKind Resolve(string importName)
        {
            foreach (var t in Toutes)
                if (string.Equals(t.Libelle, importName, StringComparison.OrdinalIgnoreCase))
                    return t.Kind;
            return ImportKind.Complet;
        }

        /// <summary>
        /// Retourne le caractère glyphe Segoe MDL2 Assets associé au type d'import.
        /// </summary>
        public static string Glyph(ImportKind kind) => Toutes.First(t => t.Kind == kind).Glyphe;

        /// <summary>Glyphe selon le libellé (Export → icône téléchargement).</summary>
        public static string GlyphFor(string importName)
        {
            if (!string.IsNullOrEmpty(importName)
                && importName.Contains("Export", StringComparison.OrdinalIgnoreCase))
                return "";
            return Glyph(Resolve(importName));
        }
    }
}
