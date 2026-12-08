/*
 * ---------------------------------------------------------------------------
 * Fichier : Demo/EnvironnementDemo.cs
 * Rôle : Environnement de démonstration isolé des captures du guide.
 * Responsabilité : Créer (ou supprimer) la racine de démonstration, ses dossiers d'échange et son fichier de
 *   paramètres ; vérifier que l'outil n'utilise jamais le fichier de paramètres réel.
 * Utilité : Les chemins visibles dans la vue Paramètres sont neutres, et aucune donnée réelle n'est lue.
 * Interactions : Program (vérification d'isolement), Captures (création), Parametres du Core.
 * ---------------------------------------------------------------------------
 */
using System;
using System.IO;
using FlorenceDore.Connecteur.Config;

namespace FlorenceDore.Connecteur.Outils.CapturesGuide
{
    /// <summary>
    /// Racine de démonstration C:\Echanges\Captures-Demo, sans nom de client ni d'ERP (elle s'affiche dans les captures,
    /// qui peuvent être prises avec d'autres noms : options --client, --erp, --id-erp). Elle porte un
    /// fichier marqueur : l'outil ne supprime jamais un dossier qu'il n'a pas créé lui-même.
    /// Paramètres : bases Sage de démonstration inexistantes, lecture SQL non configurée (aucun serveur contacté),
    /// aucun mot de passe.
    /// </summary>
    internal static class EnvironnementDemo
    {
        public const string Racine = @"C:\Echanges\Captures-Demo";
        public const string FichierParametres = Racine + @"\parametres.json";

        /// <summary>Dossier de travail des simulations qui servent à écrire l'historique de démonstration (hors historique visible).</summary>
        public const string DossierTravail = Racine + @"\_travail";

        private const string Marqueur = Racine + @"\.environnement-demo-captures-guide";

        /// <summary>
        /// Noms du client et de l'ERP des captures (options de la commande), transmis au processus du bureau masqué par
        /// ces variables d'environnement, dans l'ordre : nom du client, nom de l'ERP, information libre de
        /// l'identifiant. Absentes = noms par défaut (Florence Doré, Flowork).
        /// </summary>
        public static readonly (string Option, string Variable)[] OptionsNoms =
        {
            ("--client", "CAPTURESGUIDE_CLIENT"),
            ("--erp", "CAPTURESGUIDE_ERP"),
            ("--id-erp", "CAPTURESGUIDE_ID_ERP")
        };

        /// <summary>Arrête l'outil si le fichier de paramètres utilisé n'est pas celui de démonstration.</summary>
        public static void VerifierIsolement()
        {
            if (!string.Equals(Path.GetFullPath(Parametres.Fichier), FichierParametres, StringComparison.OrdinalIgnoreCase))
                throw new EchecOutil("Le fichier de paramètres utilisé n'est pas celui de démonstration (" + Parametres.Fichier
                    + ") : arrêt, rien n'a été lu ni modifié.");
        }

        /// <summary>Recrée la racine de démonstration et son fichier de paramètres ; renvoie les paramètres relus.</summary>
        public static Parametres Creer()
        {
            Supprimer();
            Directory.CreateDirectory(Racine);
            File.WriteAllText(Marqueur, "Environnement de démonstration créé par l'outil CapturesGuide (captures du guide d'utilisation)."
                + Environment.NewLine + "Données fictives. Suppression : CapturesGuide.exe --nettoyer" + Environment.NewLine);

            Parametres p = Parametres.ParDefaut();
            // Base Sage fictive (jamais ouverte), au nom Altaïs demandé pour la démonstration. Chemin court : le nom
            // de la base reste lisible dans les champs de la carte Connexion Sage (capture 06).
            p.SageFichierMae = Path.Combine(Racine, "ALTAIS_DEMO.mae");
            p.SageFichierGcm = Path.Combine(Racine, "ALTAIS_DEMO.gcm");
            p.SageMotDePasseChiffre = null;
            p.SqlServeur = null;
            p.SqlBase = null;
            p.SqlUtilisateur = null;
            p.SqlMotDePasseChiffre = null;
            p.DossierEntree = Path.Combine(Racine, "Entree");
            p.DossierSortie = Path.Combine(Racine, "Sortie");
            p.DossierTraite = Path.Combine(Racine, "Traite");
            p.DossierLogs = Path.Combine(Racine, "Logs");
            p.DossierHistorique = Path.Combine(Racine, "Historique");
            p.NomClient = Environment.GetEnvironmentVariable(OptionsNoms[0].Variable);
            p.NomErp = Environment.GetEnvironmentVariable(OptionsNoms[1].Variable);
            p.InfoLibreIdErp = Environment.GetEnvironmentVariable(OptionsNoms[2].Variable);
            p.NomFichier = p.Noms.Prefixe + "_IMPORT_SAGE.xlsx";
            foreach (string dossier in new[] { p.DossierEntree, p.DossierSortie, p.DossierTraite, p.DossierLogs, p.DossierHistorique })
                Directory.CreateDirectory(dossier);
            p.Enregistrer();

            Parametres relus = Parametres.Charger();
            if (relus.SqlConfiguree)
                throw new EchecOutil("La lecture SQL de démonstration devrait être non configurée : arrêt.");
            return relus;
        }

        /// <summary>Supprime la racine de démonstration, seulement si elle porte le marqueur de l'outil.</summary>
        public static void Supprimer()
        {
            if (!Directory.Exists(Racine)) return;
            if (!File.Exists(Marqueur))
                throw new EchecOutil("Le dossier " + Racine + " existe mais n'a pas été créé par l'outil : il n'est ni modifié ni supprimé.");
            Directory.Delete(Racine, true);
        }

        /// <summary>
        /// Thème clair pour les captures. Le fichier ui-theme.txt est celui de l'outil (à côté de CapturesGuide.exe),
        /// jamais celui de l'application réelle.
        /// </summary>
        public static void ForcerThemeClair()
        {
            string dossier = AppDomain.CurrentDomain.BaseDirectory;
            if (!string.Equals(Path.GetFileNameWithoutExtension(Environment.ProcessPath), "CapturesGuide", StringComparison.OrdinalIgnoreCase))
                throw new EchecOutil("Le thème ne peut être forcé que depuis CapturesGuide.exe.");
            File.WriteAllText(Path.Combine(dossier, "ui-theme.txt"), "light");
        }
    }
}
