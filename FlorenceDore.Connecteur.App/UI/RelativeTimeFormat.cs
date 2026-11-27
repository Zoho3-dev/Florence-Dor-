/*
 * RelativeTimeFormat.cs — Formatage de dates en temps relatif en français.
 *
 * Rôle : convertir un horodatage en libellé lisible (« Il y a 5 min », « Il y a 2 j »).
 * Responsabilité : appliquer des seuils progressifs (minutes, heures, jours) avant le format absolu.
 * Utilité : affichage concis des dates dans les lignes d'historique.
 * Interactions : consommé par HistoryRowBuilder pour la colonne date relative.
 */
using System;

namespace FlorenceDore.Connecteur.App.UI
{
    /// <summary>
    /// Formate une date en temps relatif français pour l'affichage dans l'historique.
    /// </summary>
    internal static class RelativeTimeFormat
    {
        /// <summary>
        /// Retourne un libellé de temps relatif ou une date absolue si l'événement date de plus d'une semaine.
        /// </summary>
        /// <param name="date">Date à formater (convertie en heure locale).</param>
        /// <returns>Chaîne lisible (« À l'instant », « Il y a X min », « dd/MM/yyyy »).</returns>
        public static string Format(DateTime date)
        {
            TimeSpan elapsed = DateTime.Now - date.ToLocalTime();
            if (elapsed.TotalMinutes < 1) return "À l'instant";
            if (elapsed.TotalHours < 1) return $"Il y a {(int)elapsed.TotalMinutes} min";
            if (elapsed.TotalDays < 1) return $"Il y a {(int)elapsed.TotalHours} h";
            if (elapsed.TotalDays < 7) return $"Il y a {(int)elapsed.TotalDays} j";
            return date.ToLocalTime().ToString("dd/MM/yyyy");
        }
    }
}
