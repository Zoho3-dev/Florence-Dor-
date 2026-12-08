/*
 * ---------------------------------------------------------------------------
 * Fichier : Program.cs
 * Rôle : Point d'entrée de l'application WinForms du connecteur Florence Doré.
 * Responsabilité : Initialiser le runtime Windows Forms et lancer la fenêtre principale.
 * Utilité : Démarrage de l'interface d'import Flowork → Sage 100 V12 (imports manuels, historique, paramètres).
 * Interactions : Instancie MainForm, seul point d'accès utilisateur. Les imports automatiques
 *   passent par la console FlorenceDore.Connecteur.exe (Planificateur de tâches), même moteur.
 * ---------------------------------------------------------------------------
 */
using System;
using System.Windows.Forms;
using FlorenceDore.Connecteur.Config;

namespace FlorenceDore.Connecteur.App
{
    /// <summary>
    /// Classe statique contenant la méthode Main, point d'entrée du processus.
    /// </summary>
    static class Program
    {
        /// <summary>
        /// Point d'entrée de l'application. Active les styles visuels Windows et lance <see cref="MainForm"/>.
        /// </summary>
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Dernier filet : une erreur imprévue de l'interface s'affiche en français, l'application reste ouverte.
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => MessageBox.Show(
                "Une erreur inattendue est survenue :\n\n" + e.Exception.Message + "\n\nL'application reste ouverte.",
                Appellations.Texte("{Client} — Connecteur"), MessageBoxButtons.OK, MessageBoxIcon.Error);

            Application.Run(new MainForm());
        }
    }
}
