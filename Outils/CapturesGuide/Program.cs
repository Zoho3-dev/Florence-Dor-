/*
 * ---------------------------------------------------------------------------
 * Fichier : Program.cs
 * Rôle : Point d'entrée de l'outil CapturesGuide (outil de développement, non livré avec l'application).
 * Responsabilité : Désigner le fichier de paramètres de démonstration avant tout accès aux paramètres, puis lancer
 *   la commande demandée.
 * Utilité : Refaire en une commande toutes les captures du guide d'utilisation et leur planche de contrôle ;
 *   vérifier le guide par rapport au code (--verifier) ; contrôler la vue Guide à l'écran (--controler) ; écrire le
 *   lot de classeurs fictifs des démonstrations (--lot).
 * Interactions : EnvironnementDemo, DonneesDemo, BureauMasque, Scenario, Planche, Verificateur, ControleEcran,
 *   LotDemo.
 * ---------------------------------------------------------------------------
 */
using System;
using System.IO;
using System.Runtime.CompilerServices;

namespace FlorenceDore.Connecteur.Outils.CapturesGuide
{
    /// <summary>
    /// Commandes :
    ///   (aucune) ou --captures : recrée l'environnement de démonstration, produit les captures et la planche ;
    ///                            options --client, --erp, --id-erp (aussi pour --controler) : noms du
    ///                            client et de l'ERP affichés, Florence Doré et Flowork par défaut ;
    ///   --verifier             : contrôle le guide (syntaxe, images, légendes, ancres, gras, inventaire) ;
    ///   --controler            : contrôle la vue Guide à l'écran (thèmes clair et sombre, deux tailles) ;
    ///   --nettoyer             : supprime l'environnement de démonstration ;
    ///   --lot « dossier »      : écrit le lot de démonstration (quatre envois du classeur fictif) dans un dossier
    ///                            vide, sans toucher à l'environnement de démonstration ; options des noms admises ;
    ///   --aide                 : rappelle ces commandes.
    /// Code de sortie : 0 = réussi, 1 = échec (message en français), 2 = commande inconnue.
    /// </summary>
    static class Program
    {
        /// <summary>Commandes internes (non documentées) : exécutées par l'outil lui-même, sur le bureau masqué.</summary>
        private const string CommandeInterne = "--interne-captures";
        private const string CommandeInterneControle = "--interne-controle";

        static int Main(string[] args)
        {
            // Toujours en premier : l'emplacement des paramètres est lu une seule fois, au premier accès à Parametres.
            // Le fichier réel (%ProgramData%\Altais\FlorenceDore\parametres.json) n'est ainsi jamais lu ni modifié.
            Environment.SetEnvironmentVariable("FLORENCEDORE_PARAMETRES", EnvironnementDemo.FichierParametres);
            return Executer(args);
        }

        // Méthode séparée et jamais incorporée dans Main : rien ne touche Parametres avant la ligne précédente.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int Executer(string[] args)
        {
            string commande = args.Length == 0 ? "--captures" : args[0].Trim().ToLowerInvariant();
            if (Array.Exists(EnvironnementDemo.OptionsNoms, o => o.Option == commande))
                commande = "--captures"; // options seules : captures
            try
            {
                // --lot est suivi de son dossier : les options des noms commencent après lui.
                if (!LireOptionsNoms(args, commande == "--lot" ? 2 : 1))
                {
                    Aide();
                    return 2;
                }
                EnvironnementDemo.VerifierIsolement();
                switch (commande)
                {
                    case "--captures":
                        // L'outil se relance sur un bureau Windows masqué : rien ne s'affiche à l'écran.
                        return BureauMasque.LancerSurBureauMasque(CommandeInterne, TimeSpan.FromMinutes(8));
                    case CommandeInterne:
                        BureauMasque.PreparerProcessusEnfant();
                        Captures.Produire();
                        return 0;
                    case "--verifier":
                        return Verificateur.Executer();
                    case "--controler":
                        return BureauMasque.LancerSurBureauMasque(CommandeInterneControle, TimeSpan.FromMinutes(8));
                    case CommandeInterneControle:
                        BureauMasque.PreparerProcessusEnfant();
                        ControleEcran.Produire();
                        return 0;
                    case "--nettoyer":
                        EnvironnementDemo.Supprimer();
                        Console.WriteLine("Environnement de démonstration supprimé : " + EnvironnementDemo.Racine);
                        return 0;
                    case "--lot":
                        return LotDemo.Ecrire(args.Length > 1 ? args[1] : null);
                    case "--aide":
                    case "/?":
                        Aide();
                        return 0;
                    default:
                        Console.Error.WriteLine("Commande inconnue : " + args[0]);
                        Aide();
                        return 2;
                }
            }
            catch (EchecOutil ex)
            {
                Console.Error.WriteLine();
                Console.Error.WriteLine("ÉCHEC : " + ex.Message);
                return 1;
            }
        }

        /// <summary>
        /// Options des noms (--client « Nom », --erp …) : transmises au processus du bureau masqué par des variables
        /// d'environnement (voir EnvironnementDemo.OptionsNoms). Renvoie false pour une option inconnue ou sans valeur.
        /// </summary>
        /// <param name="apresCommande">Position de la première option quand la commande est donnée (2 après --lot et son dossier).</param>
        private static bool LireOptionsNoms(string[] args, int apresCommande)
        {
            int debut = args.Length > 0 && Array.Exists(EnvironnementDemo.OptionsNoms, o => o.Option == args[0].Trim().ToLowerInvariant()) ? 0 : apresCommande;
            for (int i = debut; i < args.Length; i += 2)
            {
                string option = args[i].Trim().ToLowerInvariant();
                int index = Array.FindIndex(EnvironnementDemo.OptionsNoms, o => o.Option == option);
                if (index < 0 || i + 1 >= args.Length || args[i + 1].Trim().Length == 0)
                {
                    Console.Error.WriteLine("Option inconnue ou sans valeur : " + args[i]);
                    return false;
                }
                Environment.SetEnvironmentVariable(EnvironnementDemo.OptionsNoms[index].Variable, args[i + 1].Trim());
            }
            return true;
        }

        private static void Aide()
        {
            Console.WriteLine("CapturesGuide — captures du guide d'utilisation du connecteur Florence Doré");
            Console.WriteLine("  (aucune) ou --captures  recrée l'environnement de démonstration (" + EnvironnementDemo.Racine + "),");
            Console.WriteLine("                          produit les captures dans " + Path.Combine("FlorenceDore.Connecteur.App", "Guide", "images"));
            Console.WriteLine("                          et la planche de contrôle (planche.html, à côté de l'outil)");
            Console.WriteLine("  --verifier              contrôle guide.md par rapport au code : syntaxe, images, légendes des captures,");
            Console.WriteLine("                          ancres, libellés en gras, inventaire des textes de l'interface (inventaire.md)");
            Console.WriteLine("  --controler             contrôle la vue Guide à l'écran, en thème clair et sombre, à 1080 × 720 et en plein");
            Console.WriteLine("                          écran : sommaire, recherche, aide contextuelle, agrandissement, version imprimable");
            Console.WriteLine("                          (copies d'écran et controle.html à côté de l'outil)");
            Console.WriteLine("  --nettoyer              supprime l'environnement de démonstration");
            Console.WriteLine("  --lot \"dossier\"         écrit le lot de démonstration (premier envoi, envoi corrigé, envoi avec erreurs,");
            Console.WriteLine("                          quelques erreurs) dans un dossier vide, sans toucher à l'environnement de démonstration");
            Console.WriteLine("  Options de --captures, --controler et --lot : --client \"Nom\" --erp \"Nom\" --id-erp \"Information libre\"");
            Console.WriteLine("                          (noms affichés ; Florence Doré, Flowork et ID FLOWORK par défaut)");
        }
    }

    /// <summary>Échec attendu de l'outil (interface modifiée, environnement non isolé…) : message clair, code de sortie 1.</summary>
    internal sealed class EchecOutil : Exception
    {
        public EchecOutil(string message) : base(message) { }
        public EchecOutil(string message, Exception interne) : base(message, interne) { }
    }
}
