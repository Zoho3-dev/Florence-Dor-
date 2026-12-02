using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using FlorenceDore.Connecteur.Excel;

namespace FlorenceDore.Connecteur.Import
{
    /// <summary>
    /// Contrôles faits avant toute écriture dans Sage : obligatoire, longueur, type, valeurs autorisées.
    /// Une valeur n'est jamais tronquée : la ligne est rejetée.
    /// </summary>
    public static class ControleLigne
    {
        public static List<string> Verifier(LigneExcel ligne, IEnumerable<ChampSpec> champs)
        {
            var erreurs = new List<string>();
            foreach (ChampSpec champ in champs)
            {
                string valeur = ligne.Texte(champ.Nom);
                if (valeur == null)
                {
                    if (champ.Obligatoire) erreurs.Add(champ.Nom + " obligatoire");
                    continue;
                }

                switch (champ.Type)
                {
                    case TypeChamp.Texte:
                        // Jamais tronqué (réunion du 01/12/2026) : la valeur trop longue n'est pas importée, le motif dit quoi raccourcir.
                        if (valeur.Length > champ.LongueurMax)
                            erreurs.Add(string.Format("{0} : {1} caractères pour {2} maximum dans Sage (valeur non tronquée, à raccourcir dans Flowork)",
                                champ.Nom, valeur.Length, champ.LongueurMax));
                        break;

                    case TypeChamp.Entier:
                        int entier;
                        if (!int.TryParse(valeur, NumberStyles.Integer, CultureInfo.InvariantCulture, out entier))
                            erreurs.Add(champ.Nom + " : nombre entier attendu (« " + valeur + " »)");
                        else if (champ.ValeursAutorisees.Length > 0 && !champ.ValeursAutorisees.Contains(entier))
                            erreurs.Add(champ.Nom + " : valeur " + entier + " non autorisée (" + string.Join(", ", champ.ValeursAutorisees) + ")");
                        break;

                    case TypeChamp.Decimal:
                        double nombre;
                        if (!LigneExcel.TryDecimal(valeur, out nombre))
                            erreurs.Add(champ.Nom + " : nombre attendu (« " + valeur + " »)");
                        break;

                    case TypeChamp.Date:
                        DateTime date;
                        if (!DateTime.TryParse(valeur, CultureInfo.GetCultureInfo("fr-FR"), DateTimeStyles.None, out date))
                            erreurs.Add(champ.Nom + " : date attendue (« " + valeur + " »)");
                        break;
                }
            }
            return erreurs;
        }
    }
}
