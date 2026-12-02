using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Text;
using FlorenceDore.Connecteur.Commun;

namespace FlorenceDore.Connecteur.Config
{
    /// <summary>
    /// Paramètres partagés par la console (Planificateur de tâches) et l'interface.
    /// Fichier : %ProgramData%\Altais\FlorenceDore\parametres.json ; mot de passe chiffré (DPAPI, machine).
    /// </summary>
    [DataContract]
    public sealed class Parametres
    {
        /// <summary>Emplacement du fichier ; la variable d'environnement FLORENCEDORE_PARAMETRES permet d'en utiliser un autre.</summary>
        public static readonly string Fichier = Environment.GetEnvironmentVariable("FLORENCEDORE_PARAMETRES")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Altais", "FlorenceDore", "parametres.json");

        // Sage
        [DataMember] public string SageFichierMae { get; set; }
        [DataMember] public string SageFichierGcm { get; set; }
        [DataMember] public string SageUtilisateur { get; set; }
        [DataMember] public string SageMotDePasseChiffre { get; set; }
        [DataMember] public bool Production { get; set; }

        // Base SQL de Sage, en lecture seule : numéros attribués par Sage que les Objets Métiers n'exposent pas
        // (LI_No des lieux, CT_No des contacts). Vides : déduits du fichier .gcm (ServeurSQL=, nom du fichier).
        [DataMember] public string SqlServeur { get; set; }
        [DataMember] public string SqlBase { get; set; }
        /// <summary>Vide = authentification Windows du compte qui lance le connecteur.</summary>
        [DataMember] public string SqlUtilisateur { get; set; }
        [DataMember] public string SqlMotDePasseChiffre { get; set; }

        // Dossiers d'échange
        [DataMember] public string DossierEntree { get; set; }
        [DataMember] public string DossierSortie { get; set; }
        [DataMember] public string DossierTraite { get; set; }
        [DataMember] public string DossierLogs { get; set; }
        [DataMember] public string DossierHistorique { get; set; }

        // Règles d'import
        [DataMember] public string NomFichier { get; set; }
        [DataMember] public string InfoLibreIdFlowork { get; set; }
        [DataMember] public string CompteVenteDefaut { get; set; }
        [DataMember] public string CategorieComptaVente { get; set; }
        /// <summary>Intitulé de la statistique client qui reçoit la famille du client (colonne FA_CodeFamille).</summary>
        [DataMember] public string StatistiqueFamilleClient { get; set; }

        /// <summary>Statistique famille client, « Famille client » si non renseignée (fichier de paramètres antérieur).</summary>
        public string StatistiqueFamilleClientEffective
        {
            get { return string.IsNullOrWhiteSpace(StatistiqueFamilleClient) ? "Famille client" : StatistiqueFamilleClient.Trim(); }
        }

        // Informations libres client Sage qui reçoivent CT_InformationLibre02 à 04 (réunion du 01/12/2026 : importées
        // seulement si elles sont renseignées, 21 caractères). Vides : « Information libre 2 » à « Information libre 4 ».
        [DataMember] public string InfoLibreClient2 { get; set; }
        [DataMember] public string InfoLibreClient3 { get; set; }
        [DataMember] public string InfoLibreClient4 { get; set; }

        /// <summary>Intitulés des informations libres client, dans l'ordre CT_InformationLibre02 à 04.</summary>
        public string[] InfosLibresClientEffectives
        {
            get
            {
                return new[]
                {
                    Effectif(InfoLibreClient2, "Information libre 2"),
                    Effectif(InfoLibreClient3, "Information libre 3"),
                    Effectif(InfoLibreClient4, "Information libre 4")
                };
            }
        }

        private static string Effectif(string valeur, string defaut)
        {
            return string.IsNullOrWhiteSpace(valeur) ? defaut : valeur.Trim();
        }

        /// <summary>
        /// Correspondance des codes taxe Flowork → Sage, « V20=4 ; V10=3 » : Flowork envoie V20 (dictionnaire),
        /// la base Sage peut utiliser un autre code pour la même taxe. Vide = codes repris tels quels.
        /// </summary>
        [DataMember] public string CorrespondanceCodesTaxe { get; set; }

        /// <summary>Code taxe Sage d'un code taxe Flowork (correspondance, sinon le code tel quel).</summary>
        public string CodeTaxeSage(string codeFlowork)
        {
            if (string.IsNullOrWhiteSpace(codeFlowork)) return codeFlowork;
            foreach (string paire in (CorrespondanceCodesTaxe ?? string.Empty).Split(';', ','))
            {
                string[] parts = paire.Split('=');
                if (parts.Length == 2 && string.Equals(parts[0].Trim(), codeFlowork.Trim(), StringComparison.OrdinalIgnoreCase)
                    && parts[1].Trim().Length > 0)
                    return parts[1].Trim();
            }
            return codeFlowork;
        }

        // Documents de vente (palier 2) : intitulés des informations libres de document Sage qui reçoivent
        // DO_InformationLibre01 à 04 (donneurs d'ordre, e-mail, info libre 4 ; 69 caractères depuis le 01/12/2026).
        // Vides : intitulés du dictionnaire.
        [DataMember] public string InfoLibreDonneurOrdre1 { get; set; }
        [DataMember] public string InfoLibreDonneurOrdre2 { get; set; }
        [DataMember] public string InfoLibreEmailDonneurOrdre { get; set; }
        [DataMember] public string InfoLibreDocument4 { get; set; }
        /// <summary>Préfixe attendu des numéros de pièce Flowork (ex. « FW ») ; vide = pas de contrôle.</summary>
        [DataMember] public string PrefixePieceFlowork { get; set; }

        /// <summary>Intitulés des informations libres de document, dans l'ordre DO_InformationLibre01 à 04.</summary>
        public string[] InfosLibresDocumentEffectives
        {
            get
            {
                return new[]
                {
                    Effectif(InfoLibreDonneurOrdre1, "Donneur Ordre 1"),
                    Effectif(InfoLibreDonneurOrdre2, "Donneur Ordre 2"),
                    Effectif(InfoLibreEmailDonneurOrdre, "Email Donneur Ordre"),
                    Effectif(InfoLibreDocument4, "DO Info libre 04")
                };
            }
        }

        /// <summary>
        /// État de l'export des factures (heure du dernier passage), dans un sous-dossier de l'historique :
        /// ni lu comme un traitement, ni effacé par « Vider l'historique ».
        /// </summary>
        public string FichierEtatExportFactures
        {
            get { return Path.Combine(DossierHistorique ?? string.Empty, "Etat", "export_factures.json"); }
        }

        /// <summary>
        /// Période de réexportation des factures, en jours (réunion du 01/12/2026 : 90). À chaque export, toutes les
        /// factures (6 et 7) datées de cette période sont renvoyées, qu'elles aient déjà été envoyées ou non.
        /// 0 ou absent du fichier de paramètres = 90.
        /// </summary>
        [DataMember] public int JoursExportFactures { get; set; }

        public int JoursExportFacturesEffectif
        {
            get { return JoursExportFactures > 0 ? JoursExportFactures : 90; }
        }

        // Automatisation (console lancée par le Planificateur de tâches Windows). Réunion du 01/12/2026 : plus réglée
        // dans l'interface ; la tâche planifiée et sa fréquence seront définies dans une étape ultérieure, après
        // validation du fonctionnement manuel. La console lit encore ces clés (valeurs par défaut).
        /// <summary>
        /// true = la console lancée par le Planificateur de tâches ne fait rien (automatisation suspendue).
        /// Formulé « désactivée » pour qu'un fichier de paramètres existant, sans cette clé, reste actif.
        /// </summary>
        [DataMember] public bool AutomatisationDesactivee { get; set; }
        [DataMember] public int IntervalleImportMinutes { get; set; }
        [DataMember] public bool ExportAutomatique { get; set; }
        /// <summary>0 = une fois par jour à ExportHeure.</summary>
        [DataMember] public int ExportToutesLesHeures { get; set; }
        [DataMember] public string ExportHeure { get; set; }

        public string SageMotDePasse
        {
            get { return Dechiffrer(SageMotDePasseChiffre); }
            set { SageMotDePasseChiffre = Chiffrer(value); }
        }

        public string SqlMotDePasse
        {
            get { return Dechiffrer(SqlMotDePasseChiffre); }
            set { SqlMotDePasseChiffre = Chiffrer(value); }
        }

        /// <summary>
        /// Serveur SQL utilisé : SqlServeur s'il est renseigné, sinon la ligne « ServeurSQL= » du fichier .gcm
        /// (Sage 100 SQL : le .gcm est un fichier de liaison [CBASE] / ServeurSQL=… / Type=CIAL).
        /// </summary>
        public string SqlServeurEffectif
        {
            get { return !string.IsNullOrWhiteSpace(SqlServeur) ? SqlServeur.Trim() : ServeurSqlDuGcm(SageFichierGcm); }
        }

        /// <summary>Base SQL utilisée : SqlBase s'il est renseigné, sinon le nom du fichier .gcm (convention Sage).</summary>
        public string SqlBaseEffective
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(SqlBase)) return SqlBase.Trim();
                return ServeurSqlDuGcm(SageFichierGcm) == null ? null : Path.GetFileNameWithoutExtension(SageFichierGcm);
            }
        }

        /// <summary>Lecture SQL possible (serveur et base renseignés ou déduits du .gcm).</summary>
        public bool SqlConfiguree
        {
            get { return !string.IsNullOrWhiteSpace(SqlServeurEffectif) && !string.IsNullOrWhiteSpace(SqlBaseEffective); }
        }

        /// <summary>Valeur « ServeurSQL= » d'un fichier .gcm / .mae Sage 100 SQL ; null si absente ou fichier illisible.</summary>
        public static string ServeurSqlDuGcm(string fichierGcm)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(fichierGcm) || !File.Exists(fichierGcm)) return null;
                foreach (string ligne in File.ReadAllLines(fichierGcm))
                {
                    string l = ligne.Trim();
                    if (l.StartsWith("ServeurSQL=", StringComparison.OrdinalIgnoreCase))
                    {
                        string serveur = l.Substring("ServeurSQL=".Length).Trim();
                        return serveur.Length == 0 ? null : serveur;
                    }
                }
            }
            catch (Exception)
            {
                // fichier inaccessible : pas de déduction
            }
            return null;
        }

        private static string Dechiffrer(string chiffre)
        {
            if (string.IsNullOrEmpty(chiffre)) return string.Empty;
            byte[] clair = ProtectedData.Unprotect(Convert.FromBase64String(chiffre), null, DataProtectionScope.LocalMachine);
            return Encoding.UTF8.GetString(clair);
        }

        private static string Chiffrer(string clair)
        {
            return string.IsNullOrEmpty(clair)
                ? null
                : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(clair), null, DataProtectionScope.LocalMachine));
        }

        public string NomBase
        {
            get { return string.IsNullOrWhiteSpace(SageFichierGcm) ? "(base non renseignée)" : Path.GetFileNameWithoutExtension(SageFichierGcm); }
        }

        public string CheminFichierEntree
        {
            get { return Path.Combine(DossierEntree ?? string.Empty, NomFichier ?? string.Empty); }
        }

        public static Parametres ParDefaut()
        {
            const string racine = @"C:\Echanges\Flowork\";
            return new Parametres
            {
                SageFichierMae = @"C:\Sage\FLORENCE_DORE_TEST.mae",
                SageFichierGcm = @"C:\Sage\FLORENCE_DORE_TEST.gcm",
                SageUtilisateur = "<Administrateur>",
                Production = false,
                DossierEntree = racine + "Entree",
                DossierSortie = racine + "Sortie",
                DossierTraite = racine + "Traite",
                DossierLogs = racine + "Logs",
                DossierHistorique = racine + "Historique",
                NomFichier = "FLORENCE_DORE_IMPORT_SAGE.xlsx",
                InfoLibreIdFlowork = "ID FLOWORK",
                CompteVenteDefaut = "70710000",
                StatistiqueFamilleClient = "Famille client",
                InfoLibreDonneurOrdre1 = "Donneur Ordre 1",
                InfoLibreDonneurOrdre2 = "Donneur Ordre 2",
                InfoLibreEmailDonneurOrdre = "Email Donneur Ordre",
                InfoLibreDocument4 = "DO Info libre 04",
                InfoLibreClient2 = "Information libre 2",
                InfoLibreClient3 = "Information libre 3",
                InfoLibreClient4 = "Information libre 4",
                JoursExportFactures = 90,
                IntervalleImportMinutes = 15,
                ExportAutomatique = true,
                ExportToutesLesHeures = 0,
                ExportHeure = "18:00"
            };
        }

        /// <summary>Lit le fichier ; le crée avec les valeurs par défaut s'il n'existe pas.</summary>
        public static Parametres Charger()
        {
            if (!File.Exists(Fichier))
            {
                Parametres defaut = ParDefaut();
                defaut.Enregistrer();
                return defaut;
            }
            return Json.Lire<Parametres>(Fichier);
        }

        public void Enregistrer()
        {
            Json.Ecrire(Fichier, this);
        }

        public Parametres Copie()
        {
            return (Parametres)MemberwiseClone();
        }

        /// <summary>Liste des paramètres obligatoires manquants (vide = configuration complète).</summary>
        public List<string> Verifier()
        {
            var manquants = new List<string>();
            Exiger(manquants, SageFichierMae, "fichier comptable Sage (.mae)");
            Exiger(manquants, SageFichierGcm, "fichier commercial Sage (.gcm)");
            // Utilisateur Sage facultatif : vide = base sans utilisateur protégé (Sage l'ouvre sans identification).
            Exiger(manquants, DossierEntree, "dossier Entrée");
            Exiger(manquants, DossierSortie, "dossier Sortie");
            Exiger(manquants, DossierTraite, "dossier Traité");
            Exiger(manquants, DossierLogs, "dossier Journaux");
            Exiger(manquants, DossierHistorique, "dossier Historique");
            Exiger(manquants, NomFichier, "nom du classeur");
            Exiger(manquants, InfoLibreIdFlowork, "information libre ID Flowork");
            Exiger(manquants, CompteVenteDefaut, "compte de vente par défaut");
            return manquants;
        }

        private static void Exiger(List<string> manquants, string valeur, string libelle)
        {
            if (string.IsNullOrWhiteSpace(valeur)) manquants.Add(libelle);
        }
    }
}
