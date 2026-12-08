/*
 * HistoryTableLayout.cs — Colonnes du tableau d'historique (poids + libellés + largeurs).
 */
using System;

namespace FlorenceDore.Connecteur.App.UI
{
  /// <summary>Constantes de mise en page partagées en-tête / lignes.</summary>
  internal static class HistoryTableLayout
  {
    public const int PadLeft = 20;
    public const int PadRight = 20;

    /// <summary>Colonne d'action : exporter les lignes en CSV (historique des imports ; la vue Exports n'en a pas).</summary>
    public const int ColonneAction = 7;

    /// <summary>Dernière colonne : chevron (Imports) ou icône Excel (Exports).</summary>
    public const int ColonneFin = 9;

    /// <summary>
    /// Pondérations (somme = 1). Ordre : libellé, date, lignes, créations, MAJ, erreurs, statut, action, suppr., excel/chevron.
    /// </summary>
    public static readonly float[] ColumnWeights =
    {
      0.23f, 0.13f, 0.08f, 0.09f, 0.08f, 0.08f, 0.10f, 0.07f, 0.07f, 0.07f
    };

    /// <summary>Libellés par défaut des colonnes (historique des imports ; la vue Exports en remplace deux et n'a pas de colonne d'action, voir <see cref="HistoryRowBuilder.BuildTableHeader"/>).</summary>
    public static readonly string[] Headers =
    {
      "IMPORT", "DATE", "LIGNES", "CRÉATIONS", "MAJ", "ERREURS", "STATUT", "EXPORT", "SUPPR.", ""
    };

    /// <summary>
    /// Largeurs pixel alignées en-tête ↔ cellules (évite le décalage Statut). Sans colonne d'action (vue Exports),
    /// sa part revient à la première colonne, celle du nom du fichier.
    /// </summary>
    public static int[] ComputeColumnWidths(int totalWidth, bool avecAction = true)
    {
      float[] weights = (float[])ColumnWeights.Clone();
      if (!avecAction)
      {
        weights[0] += weights[ColonneAction];
        weights[ColonneAction] = 0f;
      }
      int usable = Math.Max(totalWidth - PadLeft - PadRight, weights.Length);
      var widths = new int[weights.Length];
      int allocated = 0;
      for (int i = 0; i < weights.Length - 1; i++)
      {
        widths[i] = Math.Max(weights[i] > 0f ? 1 : 0, (int)Math.Floor(usable * weights[i]));
        allocated += widths[i];
      }
      widths[^1] = Math.Max(1, usable - allocated);
      return widths;
    }
  }
}
