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
        [DataMember] public string CompteVenteDefaut { get; set; }
        /// <summary>
        /// Catégorie comptable de vente des articles : ligne de la fiche article (Paramètres > Comptabilité) qui reçoit
        /// le compte de vente et le code taxe du fichier. Vide ou absente = « Vente France ».
        /// </summary>
        [DataMember] public string CategorieComptaVente { get; set; }

        public const string CategorieComptaVenteParDefaut = "Vente France";

        public string CategorieComptaVenteEffective
        {
            get { return string.IsNullOrWhiteSpace(CategorieComptaVente) ? CategorieComptaVenteParDefaut : CategorieComptaVente.Trim(); }
        }

        // Intitulés Sage (informations libres clients 02 à 04 et documents, statistique « Famille client ») : fixés dans
        // le code, voir IntitulesSage. Les anciennes clés de parametres.json (InfoLibreIdFlowork, InfoLibreClient2…,
        // InfoLibreDonneurOrdre1…, StatistiqueFamilleClient) sont ignorées à la lecture et disparaissent au prochain
        // enregistrement ; l'information libre de l'identifiant se règle de nouveau, sous la clé InfoLibreIdErp.

        // Client et ERP (carte « Client et ERP » des Paramètres) : noms affichés dans l'interface, les messages et le
        // guide, préfixe des noms de fichiers, information libre Sage de l'identifiant du client. Vides ou absents du
        // fichier = valeurs de Florence Doré (voir Appellations).
        [DataMember] public string NomClient { get; set; }
        /// <summary>Nom de l'ERP, repris tel quel dans les textes : « fichier Flowork », « renvoyés à Flowork ».</summary>
        [DataMember] public string NomErp { get; set; }
        /// <summary>Information libre client Sage qui reçoit l'identifiant du client (CT_InformationLibre01).</summary>
        [DataMember] public string InfoLibreIdErp { get; set; }

        /// <summary>Noms du client et de l'ERP, valeurs par défaut comprises.</summary>
        public Appellations Noms
        {
            get { return new Appellations(NomClient, NomErp, InfoLibreIdErp); }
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

        // Préfixe des pièces Flowork (PrefixePieceFlowork) : contrôle retiré le 03/12/2026, l'ancienne clé de
        // parametres.json est ignorée à la lecture et disparaît au prochain enregistrement.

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
        /// 0, absent du fichier de paramètres ou hors limites = 90.
        /// </summary>
        [DataMember] public int JoursExportFactures { get; set; }

        /// <summary>Période par défaut, en jours.</summary>
        public const int JoursExportFacturesDefaut = 90;

        /// <summary>Borne haute de la période (10 ans) : au-delà, le calcul de la date de début est impossible.</summary>
        public const int JoursExportFacturesMax = 3650;

        /// <summary>Heure par défaut de l'export automatique quotidien (« HH:mm »).</summary>
        public const string ExportHeureDefaut = "18:00";

        public int JoursExportFacturesEffectif
        {
            get { return JoursExportFactures > 0 && JoursExportFactures <= JoursExportFacturesMax ? JoursExportFactures : JoursExportFacturesDefaut; }
        }

        // Automatisation (console lancée par le Planificateur de tâches Windows). Réunion du 01/12/2026 : plus réglée
        // dans l'interface ; la tâche planifiée et sa fréquence seront définies dans une étape ultérieure, après
        // validation du fonctionnement manuel. La console lit encore ces clés (valeurs par défaut), sauf
        // IntervalleImportMinutes.
        /// <summary>
        /// true = la console lancée par le Planificateur de tâches ne fait rien (automatisation suspendue).
        /// Formulé « désactivée » pour qu'un fichier de paramètres existant, sans cette clé, reste actif.
        /// </summary>
        [DataMember] public bool AutomatisationDesactivee { get; set; }
        /// <summary>
        /// Fréquence prévue de la tâche planifiée, en minutes : simple information pour qui crée la tâche. Le connecteur
        /// ne la lit pas, c'est le Planificateur de tâches qui fixe la fréquence.
        /// </summary>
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
            try
            {
                byte[] clair = ProtectedData.Unprotect(Convert.FromBase64String(chiffre), null, DataProtectionScope.LocalMachine);
                return Encoding.UTF8.GetString(clair);
            }
            catch (Exception ex) when (ex is CryptographicException || ex is FormatException)
            {
                // Chiffrement DPAPI lié au poste : parametres.json copié d'un autre poste, ou valeur modifiée à la main.
                throw new InvalidOperationException(
                    "Mot de passe chiffré sur un autre poste (ou modifié à la main) : ressaisissez-le dans Paramètres puis enregistrez.", ex);
            }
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
                NomFichier = Appellations.ParDefaut.Prefixe + "_IMPORT_SAGE.xlsx",
                CompteVenteDefaut = "70710000",
                CategorieComptaVente = CategorieComptaVenteParDefaut,
                JoursExportFactures = JoursExportFacturesDefaut,
                IntervalleImportMinutes = 15,
                ExportAutomatique = true,
                ExportToutesLesHeures = 0,
                ExportHeure = ExportHeureDefaut
            };
        }

        /// <summary>
        /// Lit le fichier ; le crée avec les valeurs par défaut s'il n'existe pas. Ses noms du client et de l'ERP
        /// deviennent les noms courants des textes (Appellations.Courantes).
        /// </summary>
        public static Parametres Charger()
        {
            if (!File.Exists(Fichier))
            {
                Parametres defaut = ParDefaut();
                defaut.Enregistrer();
                return defaut;
            }
            Parametres lus = Json.Lire<Parametres>(Fichier);
            Appellations.Definir(lus.Noms);
            return lus;
        }

        /// <summary>Écrit le fichier ; ses noms du client et de l'ERP deviennent les noms courants des textes.</summary>
        public void Enregistrer()
        {
            Json.Ecrire(Fichier, this);
            Appellations.Definir(Noms);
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
            Exiger(manquants, CompteVenteDefaut, "compte de vente par défaut");
            return manquants;
        }

        private static void Exiger(List<string> manquants, string valeur, string libelle)
        {
            if (string.IsNullOrWhiteSpace(valeur)) manquants.Add(libelle);
        }
    }
}
