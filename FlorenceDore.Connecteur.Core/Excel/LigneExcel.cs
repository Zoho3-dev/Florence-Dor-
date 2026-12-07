using System;
using System.Collections.Generic;
using System.Globalization;
using ClosedXML.Excel;
using FlorenceDore.Connecteur.Import;

namespace FlorenceDore.Connecteur.Excel
{
    /// <summary>
    /// Une ligne de données d'un onglet : valeurs texte indexées par nom de champ SQL.
    /// Une cellule vide vaut null.
    /// </summary>
    public sealed class LigneExcel
    {
        private static readonly CultureInfo Francais = CultureInfo.GetCultureInfo("fr-FR");

        private readonly Dictionary<string, string> _valeurs = new Dictionary<string, string>();

        public int Numero { get; private set; }

        public static LigneExcel Lire(IXLRow ligne, IReadOnlyList<ChampSpec> champs)
        {
            var resultat = new LigneExcel { Numero = ligne.RowNumber() };
            for (int i = 0; i < champs.Count; i++)
            {
                string valeur = LireCellule(ligne.Cell(i + 1));
                if (valeur != null && champs[i].Majuscules)
                    valeur = valeur.ToUpperInvariant();
                resultat._valeurs[champs[i].Nom] = valeur;
            }
            return resultat;
        }

        public bool EstVide()
        {
            foreach (string valeur in _valeurs.Values)
                if (valeur != null) return false;
            return true;
        }

        /// <summary>La colonne figure dans le fichier (même vide) : distingue « cellule vide » de « colonne absente ».</summary>
        public bool AColonne(string champ)
        {
            return _valeurs.ContainsKey(champ);
        }

        /// <summary>Valeur brute, ou null si la cellule est vide.</summary>
        public string Texte(string champ)
        {
            string valeur;
            return _valeurs.TryGetValue(champ, out valeur) ? valeur : null;
        }

        /// <summary>Copie des valeurs renseignées (les cellules vides sont omises), pour l'historique.</summary>
        public Dictionary<string, string> Valeurs()
        {
            var copie = new Dictionary<string, string>();
            foreach (KeyValuePair<string, string> valeur in _valeurs)
                if (valeur.Value != null) copie[valeur.Key] = valeur.Value;
            return copie;
        }

        /// <summary>Valeur à écrire dans Sage : une cellule vide efface la donnée existante.</summary>
        public string TexteOuVide(string champ)
        {
            return Texte(champ) ?? string.Empty;
        }

        public int? Entier(string champ)
        {
            int valeur;
            string texte = Texte(champ);
            return texte != null && TryEntier(texte, out valeur) ? valeur : (int?)null;
        }

        public double? Decimal(string champ)
        {
            double valeur;
            string texte = Texte(champ);
            return texte != null && TryDecimal(texte, out valeur) ? valeur : (double?)null;
        }

        /// <summary>Date d'une cellule, null si vide ou illisible.</summary>
        public DateTime? Date(string champ)
        {
            DateTime valeur;
            string texte = Texte(champ);
            return texte != null && TryDate(texte, out valeur) ? valeur : (DateTime?)null;
        }

        /// <summary>Entier sans séparateur, en culture invariante : même règle pour le contrôle et pour l'import.</summary>
        public static bool TryEntier(string texte, out int valeur)
        {
            return int.TryParse(texte, NumberStyles.Integer, CultureInfo.InvariantCulture, out valeur);
        }

        /// <summary>Date au format français (jj/mm/aaaa, heure facultative) : même règle pour le contrôle et pour l'import.</summary>
        public static bool TryDate(string texte, out DateTime valeur)
        {
            return DateTime.TryParse(texte, Francais, DateTimeStyles.None, out valeur);
        }

        /// <summary>Nombre fini uniquement : double.TryParse accepte aussi « NaN » et « Infinity », refusés ici.</summary>
        public static bool TryDecimal(string texte, out double valeur)
        {
            return double.TryParse(texte.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out valeur)
                && double.IsFinite(valeur);
        }

        private static string LireCellule(IXLCell cellule)
        {
            if (cellule.IsEmpty()) return null;
            switch (cellule.DataType)
            {
                case XLDataType.Number:
                    return cellule.GetDouble().ToString("0.##########", CultureInfo.InvariantCulture);
                case XLDataType.DateTime:
                    return cellule.GetDateTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                case XLDataType.Boolean:
                    return cellule.GetBoolean() ? "1" : "0";
                default:
                    string texte = cellule.GetString().Trim();
                    return texte.Length == 0 ? null : texte;
            }
        }
    }
}
