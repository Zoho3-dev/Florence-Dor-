using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace FlorenceDore.Connecteur.Historique
{
    public static class StatutTraitement
    {
        public const string Succes = "Succes";
        public const string AvecRejets = "AvecRejets";
        public const string Erreur = "Erreur";
    }

    public static class StatutOnglet
    {
        public const string Succes = "Succes";
        public const string AvecRejets = "AvecRejets";
        /// <summary>Onglet rejeté en entier (en-têtes non conformes).</summary>
        public const string Rejete = "Rejete";
        /// <summary>Onglet absent du classeur reçu.</summary>
        public const string Absent = "Absent";
        /// <summary>Message enregistré pour un onglet absent.</summary>
        public const string MessageAbsent = "Onglet absent du fichier reçu.";
    }

    public static class FluxTraitement
    {
        public const string Import = "Import";
        public const string Export = "Export";
    }

    public static class ModeTraitement
    {
        public const string Auto = "Auto";
        public const string Manuel = "Manuel";
        public const string Simulation = "Simulation";
    }

    [DataContract]
    public sealed class LigneRejetee
    {
        [DataMember] public string Onglet { get; set; }
        [DataMember] public int Ligne { get; set; }
        [DataMember] public string Cle { get; set; }
        [DataMember] public string Remarque { get; set; }
    }

    public static class StatutLigne
    {
        public const string Cree = "Cree";
        public const string MisAJour = "MisAJour";
        public const string Rejet = "Rejet";
        /// <summary>Simulation : ligne valide, rien n'est écrit dans Sage.</summary>
        public const string Valide = "Valide";
        /// <summary>Document déjà présent dans Sage (anti-doublon) : ni créé ni modifié, ce n'est pas une erreur.</summary>
        public const string DejaImporte = "DejaImporte";
    }

    /// <summary>Une ligne traitée : statut, valeurs lues et remarque (affichées dans le détail d'une exécution).</summary>
    [DataContract]
    public sealed class LigneTraitee
    {
        [DataMember] public int Ligne { get; set; }
        [DataMember] public string Statut { get; set; }
        [DataMember] public Dictionary<string, string> Valeurs { get; set; }
        [DataMember] public string Remarque { get; set; }

        public LigneTraitee()
        {
            Valeurs = new Dictionary<string, string>();
        }
    }

    [DataContract]
    public sealed class ResultatOnglet
    {
        [DataMember] public string Onglet { get; set; }
        [DataMember] public string Libelle { get; set; }
        [DataMember] public int Ok { get; set; }
        [DataMember] public int Creations { get; set; }
        [DataMember] public int MisesAJour { get; set; }
        [DataMember] public int Rejets { get; set; }
        /// <summary>Lignes de documents déjà présents dans Sage (anti-doublon) : comptées à part, pas en rejet.</summary>
        [DataMember] public int DejaImportes { get; set; }
        [DataMember] public string Statut { get; set; }
        [DataMember] public string Message { get; set; }
        [DataMember] public List<LigneRejetee> LignesRejetees { get; set; }
        /// <summary>Toutes les lignes traitées, dans l'ordre du fichier.</summary>
        [DataMember] public List<LigneTraitee> Lignes { get; set; }
        /// <summary>Colonnes attendues dans l'ordre du dictionnaire.</summary>
        [DataMember] public List<string> ColonnesAttendues { get; set; }
        /// <summary>En-têtes non conformes : colonnes attendues absentes du fichier.</summary>
        [DataMember] public List<string> ColonnesManquantes { get; set; }
        /// <summary>En-têtes non conformes : colonnes du fichier inconnues du dictionnaire.</summary>
        [DataMember] public List<string> ColonnesInconnues { get; set; }
        /// <summary>En-têtes non conformes : colonnes lues dans le fichier.</summary>
        [DataMember] public List<string> ColonnesDetectees { get; set; }

        public ResultatOnglet()
        {
            LignesRejetees = new List<LigneRejetee>();
            Lignes = new List<LigneTraitee>();
        }
    }

    /// <summary>
    /// Un traitement (import ou export), enregistré dans le dossier Historique en JSON.
    /// </summary>
    [DataContract]
    public sealed class EntreeHistorique
    {
        [DataMember] public string Id { get; set; }
        [DataMember] public DateTime Debut { get; set; }
        [DataMember] public DateTime Fin { get; set; }
        /// <summary><see cref="FluxTraitement"/> : « Import » ou « Export » (absent des anciens fichiers = import).</summary>
        [DataMember] public string Flux { get; set; }
        [DataMember] public string Mode { get; set; }
        [DataMember] public string Libelle { get; set; }
        [DataMember] public string Fichier { get; set; }
        /// <summary>Copie archivée du fichier retour (toujours présente).</summary>
        [DataMember] public string FichierRetour { get; set; }
        /// <summary>Fichier retour déposé pour Flowork dans Sortie (vide en simulation).</summary>
        [DataMember] public string FichierRetourSortie { get; set; }
        [DataMember] public string FichierJournal { get; set; }
        [DataMember] public string Base { get; set; }
        [DataMember] public bool Production { get; set; }
        [DataMember] public string Statut { get; set; }
        [DataMember] public string Message { get; set; }
        [DataMember] public List<ResultatOnglet> Onglets { get; set; }

        public EntreeHistorique()
        {
            Onglets = new List<ResultatOnglet>();
        }

        public int TotalOk { get { return Onglets == null ? 0 : Onglets.Sum(o => o.Ok); } }
        public int TotalRejets { get { return Onglets == null ? 0 : Onglets.Sum(o => o.Rejets); } }
        public int TotalDejaImportes { get { return Onglets == null ? 0 : Onglets.Sum(o => o.DejaImportes); } }
        public TimeSpan Duree { get { return Fin > Debut ? Fin - Debut : TimeSpan.Zero; } }
    }
}
