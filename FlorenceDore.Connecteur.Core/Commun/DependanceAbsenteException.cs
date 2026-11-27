using System;

namespace FlorenceDore.Connecteur.Commun
{
    /// <summary>
    /// Ligne qui dépend d'un enregistrement pas encore créé (ex. compte payeur).
    /// La ligne est retentée une fois à la fin de l'onglet.
    /// </summary>
    public sealed class DependanceAbsenteException : Exception
    {
        public DependanceAbsenteException(string message) : base(message) { }
    }
}
