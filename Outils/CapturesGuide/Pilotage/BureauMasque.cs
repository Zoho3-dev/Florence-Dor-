/*
 * ---------------------------------------------------------------------------
 * Fichier : Pilotage/BureauMasque.cs
 * Rôle : Exécution de l'interface sur un bureau Windows masqué.
 * Responsabilité : Créer un bureau Windows propre à l'outil et y relancer l'outil (processus enfant, commande
 *   interne) en relayant ses messages ; dans l'enfant, faire tourner la fenêtre principale sur un thread STA,
 *   attendre la fin du scénario avec un délai maximal, et décrire les fenêtres restées ouvertes en cas de blocage.
 * Utilité : Rien ne s'affiche à l'écran, aucun focus n'est pris, aucune fenêtre n'est mise au premier plan :
 *   l'utilisateur continue de travailler pendant les captures (menus déroulants et calendrier compris).
 *   Le processus entier est placé sur le bureau masqué dès sa création : un thread STA, lui, ne peut plus
 *   changer de bureau (Windows le refuse dès que COM a créé sa fenêtre cachée).
 * Interactions : Program (commandes), Captures (lancement), Scenario (déroulé sur le thread de l'interface).
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FlorenceDore.Connecteur.Outils.CapturesGuide
{
    internal static class BureauMasque
    {
        private const string NomBureau = "FlorenceDoreCapturesGuide";
        private const uint GenericAll = 0x10000000;
        private const int StartfUseStdHandles = 0x00000100;
        private const uint CreateNoWindow = 0x08000000;
        private const uint WaitTimeout = 0x00000102;
        private const int UoiName = 2;

        // ─── Côté parent : lancement de l'outil sur le bureau masqué ────────────

        /// <summary>
        /// Relance l'outil avec la commande interne sur un bureau masqué, recopie ses messages au fur et à mesure et
        /// rend son code de sortie. Au-delà du délai, décrit les fenêtres restées ouvertes et arrête le processus.
        /// </summary>
        public static int LancerSurBureauMasque(string commandeInterne, TimeSpan delai)
        {
            string outil = Path.Combine(AppContext.BaseDirectory, "CapturesGuide.exe");
            if (!File.Exists(outil))
                throw new EchecOutil("CapturesGuide.exe introuvable dans " + AppContext.BaseDirectory + ".");

            IntPtr bureau = CreateDesktop(NomBureau, IntPtr.Zero, IntPtr.Zero, 0, GenericAll, IntPtr.Zero);
            if (bureau == IntPtr.Zero)
                throw new EchecOutil("Création du bureau Windows masqué impossible (erreur Win32 " + Marshal.GetLastWin32Error() + ").");
            try
            {
                // Sortie et erreurs de l'enfant dans un tube unique (ordre des messages conservé), lues en UTF-8.
                using var tube = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.Inheritable);
                var demarrage = new STARTUPINFO
                {
                    cb = Marshal.SizeOf<STARTUPINFO>(),
                    lpDesktop = NomBureau,
                    dwFlags = StartfUseStdHandles,
                    hStdInput = IntPtr.Zero,
                    hStdOutput = tube.ClientSafePipeHandle.DangerousGetHandle(),
                    hStdError = tube.ClientSafePipeHandle.DangerousGetHandle()
                };
                var ligneDeCommande = new StringBuilder("\"" + outil + "\" " + commandeInterne);
                if (!CreateProcess(outil, ligneDeCommande, IntPtr.Zero, IntPtr.Zero, true, CreateNoWindow, IntPtr.Zero,
                                   AppContext.BaseDirectory, ref demarrage, out PROCESS_INFORMATION processus))
                    throw new EchecOutil("Lancement de l'outil sur le bureau masqué impossible (erreur Win32 " + Marshal.GetLastWin32Error() + ").");
                tube.DisposeLocalCopyOfClientHandle();

                try
                {
                    Task relais = Task.Run(() =>
                    {
                        using var lecteur = new StreamReader(tube, new UTF8Encoding(false));
                        string ligne;
                        while ((ligne = lecteur.ReadLine()) != null)
                            Console.WriteLine(ligne);
                    });

                    if (WaitForSingleObject(processus.hProcess, (uint)delai.TotalMilliseconds) == WaitTimeout)
                    {
                        string fenetres = DecrireFenetres(bureau);
                        TerminateProcess(processus.hProcess, 1);
                        WaitForSingleObject(processus.hProcess, 10000);
                        throw new EchecOutil("Délai de " + (int)delai.TotalSeconds + " s dépassé. Fenêtres ouvertes sur le bureau masqué : "
                            + fenetres);
                    }
                    relais.Wait(TimeSpan.FromSeconds(10));
                    GetExitCodeProcess(processus.hProcess, out uint code);
                    return (int)code;
                }
                finally
                {
                    CloseHandle(processus.hThread);
                    CloseHandle(processus.hProcess);
                }
            }
            finally
            {
                CloseDesktop(bureau);
            }
        }

        // ─── Côté enfant : interface sur le bureau masqué ───────────────────────

        /// <summary>
        /// Prépare la commande interne : refuse de tourner ailleurs que sur le bureau masqué (les fenêtres
        /// s'afficheraient à l'écran), puis écrit les messages en UTF-8 pour le relais du parent.
        /// </summary>
        public static void PreparerProcessusEnfant()
        {
            string bureau = NomDuBureau(GetThreadDesktop(GetCurrentThreadId()));
            if (bureau != NomBureau)
                throw new EchecOutil("Commande interne : elle ne s'exécute que sur le bureau masqué créé par --captures (bureau actuel : « "
                    + bureau + " »).");
            var flux = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true };
            Console.SetOut(flux);
            Console.SetError(flux);
        }

        /// <summary>
        /// Crée la fenêtre, joue le scénario une fois la fenêtre affichée, puis ferme tout. Une exception du
        /// scénario, ou un délai dépassé (fenêtre modale inattendue, par exemple), est rendue en EchecOutil.
        /// </summary>
        public static void Executer(Func<Form> creerFenetre, Func<Form, Task> scenario, TimeSpan delai)
        {
            Exception erreur = null;
            var fil = new Thread(() =>
            {
                try
                {
                    // Rendu à 96 ppp quel que soit l'affichage du poste : les captures sont identiques d'un poste à l'autre.
                    Application.SetHighDpiMode(HighDpiMode.DpiUnaware);
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);

                    Form fenetre = creerFenetre();
                    fenetre.Shown += async (s, e) =>
                    {
                        try
                        {
                            await scenario(fenetre);
                        }
                        catch (Exception ex)
                        {
                            erreur = ex;
                        }
                        finally
                        {
                            foreach (Form ouverte in Application.OpenForms.Cast<Form>().Where(f => f != fenetre).ToList())
                                ouverte.Close();
                            fenetre.Close();
                        }
                    };
                    Application.Run(fenetre);
                }
                catch (Exception ex)
                {
                    erreur ??= ex;
                }
            });
            fil.SetApartmentState(ApartmentState.STA);
            fil.IsBackground = true;
            fil.Start();

            if (!fil.Join(delai))
            {
                // Le thread reste bloqué (fenêtre modale inattendue) : il s'arrêtera avec le processus.
                throw new EchecOutil("Délai de " + (int)delai.TotalSeconds + " s dépassé. Fenêtres ouvertes sur le bureau masqué : "
                    + DecrireFenetres(GetThreadDesktop(GetCurrentThreadId())));
            }

            if (erreur is EchecOutil)
                throw erreur;
            if (erreur != null)
                throw new EchecOutil("Erreur pendant le pilotage de l'interface : " + erreur, erreur);
        }

        // ─── Diagnostic ─────────────────────────────────────────────────────────

        /// <summary>Titre et textes des fenêtres visibles du bureau masqué (une MessageBox inattendue est ainsi citée).</summary>
        private static string DecrireFenetres(IntPtr bureau)
        {
            var descriptions = new List<string>();
            EnumDesktopWindows(bureau, (hwnd, _) =>
            {
                if (!IsWindowVisible(hwnd)) return true;
                var textes = new List<string> { Texte(hwnd) };
                EnumChildWindows(hwnd, (enfant, __) =>
                {
                    string t = Texte(enfant);
                    if (t.Length > 0) textes.Add(t);
                    return true;
                }, IntPtr.Zero);
                descriptions.Add("[" + Classe(hwnd) + "] " + string.Join(" | ", textes.Where(t => t.Length > 0)));
                return true;
            }, IntPtr.Zero);
            return descriptions.Count == 0 ? "aucune" : string.Join(" ; ", descriptions);
        }

        private static string NomDuBureau(IntPtr bureau)
        {
            var nom = new StringBuilder(256);
            return GetUserObjectInformation(bureau, UoiName, nom, nom.Capacity * 2, out _) ? nom.ToString() : "inconnu";
        }

        private static string Texte(IntPtr hwnd)
        {
            var sb = new StringBuilder(1024);
            GetWindowText(hwnd, sb, sb.Capacity);
            return sb.ToString().Trim();
        }

        private static string Classe(IntPtr hwnd)
        {
            var sb = new StringBuilder(256);
            GetClassName(hwnd, sb, sb.Capacity);
            return sb.ToString();
        }

        // ─── Windows ────────────────────────────────────────────────────────────

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct STARTUPINFO
        {
            public int cb;
            public string lpReserved;
            public string lpDesktop;
            public string lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute;
            public int dwFlags;
            public short wShowWindow;
            public short cbReserved2;
            public IntPtr lpReserved2;
            public IntPtr hStdInput, hStdOutput, hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_INFORMATION
        {
            public IntPtr hProcess, hThread;
            public int dwProcessId, dwThreadId;
        }

        private delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateDesktop(string nom, IntPtr peripherique, IntPtr mode, int options, uint acces, IntPtr securite);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool CloseDesktop(IntPtr bureau);

        [DllImport("user32.dll")]
        private static extern IntPtr GetThreadDesktop(uint fil);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetUserObjectInformation(IntPtr objet, int index, StringBuilder valeur, int taille, out int requis);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CreateProcess(string application, StringBuilder ligneDeCommande, IntPtr attributsProcessus,
            IntPtr attributsThread, bool heriterHandles, uint options, IntPtr environnement, string dossier,
            ref STARTUPINFO demarrage, out PROCESS_INFORMATION processus);

        [DllImport("kernel32.dll")]
        private static extern uint WaitForSingleObject(IntPtr objet, uint millisecondes);

        [DllImport("kernel32.dll")]
        private static extern bool GetExitCodeProcess(IntPtr processus, out uint code);

        [DllImport("kernel32.dll")]
        private static extern bool TerminateProcess(IntPtr processus, uint code);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr objet);

        [DllImport("user32.dll")]
        private static extern bool EnumDesktopWindows(IntPtr bureau, EnumProc rappel, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumChildWindows(IntPtr parent, EnumProc rappel, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hwnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hwnd, StringBuilder texte, int taille);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hwnd, StringBuilder classe, int taille);
    }
}
