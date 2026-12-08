namespace FlorenceDore.Connecteur.Config
{
    /// <summary>
    /// Intitulés Sage utilisés par le connecteur, fixés dans le code depuis le 03/12/2026 (plus réglés dans
    /// l'interface ni dans parametres.json), sauf l'information libre de l'identifiant du client : réglée depuis le
    /// 08/12/2026 dans Paramètres, carte « Client et ERP » (Parametres.InfoLibreIdErp, voir Appellations).
    /// Ils doivent exister sous ces noms exacts dans Sage, comme dans la base FLORENCE_DORE :
    /// - informations libres Tiers et Entête de document (Paramètres société > Informations libres), qui reçoivent
    ///   CT_InformationLibre01 à 04 et DO_InformationLibre01 à 04 ;
    /// - statistique client (Paramètres société > Tiers > Statistiques) qui reçoit la famille du client (FA_CodeFamille).
    /// </summary>
    public static class IntitulesSage
    {
        /// <summary>
        /// Information libre client qui reçoit CT_InformationLibre01, l'identifiant du client dans l'ERP (obligatoire),
        /// quand les paramètres n'en indiquent pas d'autre.
        /// </summary>
        public const string IdErpParDefaut = "ID FLOWORK";

        /// <summary>Statistique client qui reçoit la famille du client (colonne FA_CodeFamille).</summary>
        public const string StatistiqueFamilleClient = "Famille client";

        private static readonly string[] Client = { "Information Libre 02", "Information Libre 03", "Information Libre 04" };

        private static readonly string[] Document = { "Donneur Ordre 1", "Donneur Ordre 2", "Email Donneur Ordre", "DO Info libre 04" };

        /// <summary>Informations libres client qui reçoivent CT_InformationLibre02 à 04, dans cet ordre.</summary>
        public static string[] ClientsLibres02A04 => (string[])Client.Clone();

        /// <summary>Informations libres de document qui reçoivent DO_InformationLibre01 à 04, dans cet ordre.</summary>
        public static string[] Documents01A04 => (string[])Document.Clone();
    }
}
