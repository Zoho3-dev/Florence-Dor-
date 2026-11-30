using System.Collections.Generic;
using FlorenceDore.Connecteur.Excel;
using FlorenceDore.Connecteur.Sage;

namespace FlorenceDore.Connecteur.Import
{
    /// <summary>
    /// Import d'un onglet du classeur Flowork vers Sage.
    /// </summary>
    public interface IImportOnglet
    {
        /// <summary>Nom exact de l'onglet (figé).</summary>
        string NomOnglet { get; }

        /// <summary>Nom affiché (journal, fichier retour, interface).</summary>
        string Libelle { get; }

        /// <summary>Champs qui forment la clé d'une ligne (pour signaler les rejets).</summary>
        IReadOnlyList<string> ChampsCle { get; }

        /// <summary>Colonnes attendues, dans l'ordre du dictionnaire.</summary>
        IReadOnlyList<ChampSpec> Champs { get; }

        /// <summary>
        /// Crée ou met à jour l'enregistrement dans Sage. Lève une exception en cas d'échec.
        /// Retourne true si l'enregistrement a été créé, false s'il a été mis à jour.
        /// </summary>
        bool Importer(LigneExcel ligne, SageConnexion sage);
    }

    /// <summary>
    /// Onglet qui peut signaler, après import, un avertissement sans rejet (paramétrage Sage incomplet, par exemple).
    /// </summary>
    public interface IAvertissementOnglet
    {
        /// <summary>Message d'avertissement, ou null si tout est en place. Appelé une fois, après l'import des lignes.</summary>
        string Avertissement(SageConnexion sage);
    }
}
