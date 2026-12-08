using System;
using System.IO;
using System.Linq;
using FlorenceDore.Connecteur.Commun;
using FlorenceDore.Connecteur.Config;
using FlorenceDore.Connecteur.Export;
using FlorenceDore.Connecteur.Historique;
using FlorenceDore.Connecteur.Import;

namespace FlorenceDore.Connecteur
{
    /// <summary>
    /// Lancement sans interface, pour le Planificateur de tâches Windows.
    /// Usage : FlorenceDore.Connecteur.exe [--simulation | --export-factures]
    /// Sans option : import du fichier reçu, puis export des factures comptabilisées s'il est dû (Paramètres).
    /// Codes de sortie : 0 terminé (ou rien à traiter), 1 erreur bloquante, 2 paramètres incomplets.
    /// </summary>
    internal static class Program
    {
        /// <summary>
        /// Filet global : une erreur imprévue (dossier des journaux ou de l'historique inaccessible…) donne un message
        /// et le code 1, jamais un plantage avec un code de sortie hors contrat.
        /// </summary>
        private static int Main(string[] args)
        {
            try
            {
                return Executer(args);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("ERREUR : " + ex.Message);
                return 1;
            }
        }

        private static int Executer(string[] args)
        {
            bool simulation = args.Any(a => string.Equals(a, "--simulation", StringComparison.OrdinalIgnoreCase));
            bool exportForce = args.Any(a => string.Equals(a, "--export-factures", StringComparison.OrdinalIgnoreCase));
            if (simulation && exportForce)
            {
                // L'export n'a pas de simulation : il déposerait un vrai fichier pour l'ERP.
                Console.Error.WriteLine("--simulation et --export-factures ne se combinent pas : l'export dépose toujours un vrai fichier dans le dossier d'export.");
                return 2;
            }

            Parametres p;
            try
            {
                p = Parametres.Charger();
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Paramètres illisibles (" + Parametres.Fichier + ") : " + ex.Message);
                return 2;
            }

            var manquants = p.Verifier();
            if (manquants.Count > 0)
            {
                Console.Error.WriteLine("Paramètres à compléter dans " + Parametres.Fichier + " : " + string.Join(", ", manquants));
                return 2;
            }

            if (exportForce)
            {
                // Export manuel en ligne de commande : lancé même si l'automatisation est suspendue.
                EntreeHistorique export = new ExportFactures(p, new Journal(p.DossierLogs)).Executer(false, false);
                Console.WriteLine(export.Message);
                return export.Statut == StatutTraitement.Erreur ? 1 : 0;
            }

            if (!simulation && p.AutomatisationDesactivee)
            {
                Console.WriteLine("Automatisation désactivée dans les paramètres : aucun import lancé.");
                return 0;
            }

            int code = 0;
            string fichier = p.CheminFichierEntree;
            if (!File.Exists(fichier))
            {
                Console.WriteLine("Aucun fichier à traiter : " + fichier);
            }
            else
            {
                var journal = new Journal(p.DossierLogs);
                var options = new OptionsTraitement { Simulation = simulation, Automatique = !simulation };
                EntreeHistorique entree = new TraitementClasseur(p, journal).Executer(fichier, options, null);
                code = entree.Statut == StatutTraitement.Erreur ? 1 : 0;
            }

            // Le même passage du Planificateur exporte les factures comptabilisées quand c'est l'heure (Paramètres).
            if (!simulation && ExportFactures.EstDu(p, DateTime.Now))
            {
                EntreeHistorique export = new ExportFactures(p, new Journal(p.DossierLogs)).Executer(true, false);
                Console.WriteLine(export.Message);
                if (export.Statut == StatutTraitement.Erreur) code = 1;
            }
            return code;
        }
    }
}
