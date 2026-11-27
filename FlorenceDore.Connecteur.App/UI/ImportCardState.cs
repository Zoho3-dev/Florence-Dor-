/*
 * ImportCardState.cs — États d'exécution d'une carte d'import.
 *
 * Rôle : modéliser le cycle de vie visuel d'un import depuis la page d'accueil.
 * Responsabilité : distinguer les phases Prêt, En cours et Terminé pour le badge de statut.
 * Utilité : piloter l'affichage du badge sur chaque carte d'import.
 * Interactions : consommé par ImportCardFactory pour le rendu du badge d'état.
 */
namespace FlorenceDore.Connecteur.App.UI
{
    /// <summary>État d'exécution affiché sur le badge d'une carte d'import.</summary>
    internal enum ImportCardState
    {
        /// <summary>Import prêt à être lancé.</summary>
        Ready,

        /// <summary>Import en cours d'exécution.</summary>
        Running,

        /// <summary>Import terminé avec succès.</summary>
        Done
    }
}
