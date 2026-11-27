/*
 * ---------------------------------------------------------------------------
 * Fichier : Services/ExecuteurSage.cs
 * Rôle : Exécution des traitements Sage hors du thread d'interface.
 * Responsabilité : Lancer chaque traitement (import, test de connexion) sur un thread STA dédié.
 * Utilité : Les Objets Métiers sont des composants COM 32 bits ; un thread STA dédié évite de figer
 *   l'interface pendant un import tout en respectant le modèle d'appartement COM.
 * Interactions : Appelé par MainForm.Import (RunImportAsync) et MainForm.Settings (test de connexion).
 * ---------------------------------------------------------------------------
 */
using System;
using System.Threading;
using System.Threading.Tasks;

namespace FlorenceDore.Connecteur.App.Services
{
    /// <summary>Exécute un travail sur un thread STA d'arrière-plan et rend une tâche attendable.</summary>
    internal static class ExecuteurSage
    {
        /// <summary>Exécute <paramref name="travail"/> sur un thread STA et renvoie son résultat.</summary>
        public static Task<T> ExecuterAsync<T>(Func<T> travail)
        {
            var resultat = new TaskCompletionSource<T>();
            var thread = new Thread(() =>
            {
                try { resultat.SetResult(travail()); }
                catch (Exception ex) { resultat.SetException(ex); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            return resultat.Task;
        }

        /// <summary>Exécute <paramref name="travail"/> sur un thread STA.</summary>
        public static Task ExecuterAsync(Action travail) =>
            ExecuterAsync(() => { travail(); return true; });
    }
}
