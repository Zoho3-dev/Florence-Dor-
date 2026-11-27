/*
 * SafeExecution.cs — Try/catch silencieux pour chemins non critiques (UI, I/O).
 * Trace Debug uniquement ; ne remplace pas les catches COM Sage du métier.
 */
using System;
using System.Diagnostics;

namespace FlorenceDore.Connecteur.App.Services
{
    /// <summary>
    /// Exécution best-effort pour les chemins non critiques (UI, sondes I/O).
    /// Ne remplace pas les captures défensives COM Sage du code métier.
    /// </summary>
    internal static class SafeExecution
    {
        /// <summary>
        /// Exécute une action et ignore toute exception, en la traçant en Debug.
        /// </summary>
        public static void Ignore(Action action, string context = null)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[FlorenceDore] Ignored ({context ?? "n/a"}): {ex.Message}");
            }
        }

        /// <summary>
        /// Exécute une fonction et renvoie le résultat ou une valeur de repli en cas d'erreur.
        /// </summary>
        public static T Ignore<T>(Func<T> func, T fallback = default, string context = null)
        {
            try
            {
                return func();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[FlorenceDore] Ignored ({context ?? "n/a"}): {ex.Message}");
                return fallback;
            }
        }
    }
}
