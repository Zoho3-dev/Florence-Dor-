namespace FlorenceDore.Connecteur.Import
{
    /// <summary>
    /// Noms des onglets du classeur Flowork (figés, dictionnaire du 16/11/2026). L'ordre d'import est celui de
    /// <see cref="TraitementClasseur.Imports"/>, puis les documents de vente.
    /// </summary>
    public static class Onglets
    {
        public const string FamillesArticles = "F_FAMILLE_ARTICLES";
        public const string Articles = "F_ARTICLE";
        /// <summary>Familles clients, importées dans F_FAMILLE (type Détail) comme le prévoit le dictionnaire.</summary>
        public const string FamillesClients = "F_FAMILLE_CLIENTS";
        public const string Clients = "F_COMPTETCLIENTS";
        public const string Contacts = "F_CONTACT CLIENT";
        public const string LieuxLivraison = "Client Lieu Livraison";
        /// <summary>Palier 2 : entêtes des documents de vente, importés en bons de livraison (3) ou factures (6), avec l'onglet des lignes.</summary>
        public const string DocumentsVente = "F_DOCENTETE";
        /// <summary>Palier 2 : lignes des documents de vente (même DO_Piece que l'entête).</summary>
        public const string LignesVente = "F_DOC_LIGNES VENTES";
    }
}
