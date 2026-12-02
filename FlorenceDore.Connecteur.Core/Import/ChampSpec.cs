namespace FlorenceDore.Connecteur.Import
{
    public enum TypeChamp { Texte, Entier, Decimal, Date }

    /// <summary>
    /// Définition d'une colonne d'onglet, reprise du dictionnaire de données Altaïs.
    /// </summary>
    public sealed class ChampSpec
    {
        public string Nom { get; private set; }
        public TypeChamp Type { get; private set; }
        public int LongueurMax { get; private set; }
        public bool Obligatoire { get; private set; }
        /// <summary>Champ « Chaîne alphanumérique majuscules » : la valeur est mise en majuscules.</summary>
        public bool Majuscules { get; private set; }
        /// <summary>Valeurs entières acceptées (vide = pas de contrôle).</summary>
        public int[] ValeursAutorisees { get; private set; }
        /// <summary>
        /// Colonne ajoutée après le dictionnaire, placée en fin d'onglet : un fichier qui ne l'a pas reste conforme
        /// (compatibilité avec les fichiers Flowork déjà produits).
        /// </summary>
        public bool Facultative { get; private set; }

        private ChampSpec() { }

        public static ChampSpec Texte(string nom, int longueurMax, bool obligatoire = false, bool majuscules = false, bool facultative = false)
        {
            return new ChampSpec { Nom = nom, Type = TypeChamp.Texte, LongueurMax = longueurMax, Obligatoire = obligatoire, Majuscules = majuscules, Facultative = facultative, ValeursAutorisees = new int[0] };
        }

        public static ChampSpec Entier(string nom, bool obligatoire = false, params int[] valeursAutorisees)
        {
            return new ChampSpec { Nom = nom, Type = TypeChamp.Entier, Obligatoire = obligatoire, ValeursAutorisees = valeursAutorisees };
        }

        /// <summary>Entier en colonne facultative de fin (voir <see cref="Facultative"/>).</summary>
        public static ChampSpec EntierFacultatif(string nom, bool obligatoire, params int[] valeursAutorisees)
        {
            ChampSpec champ = Entier(nom, obligatoire, valeursAutorisees);
            champ.Facultative = true;
            return champ;
        }

        public static ChampSpec Decimal(string nom, bool obligatoire = false)
        {
            return new ChampSpec { Nom = nom, Type = TypeChamp.Decimal, Obligatoire = obligatoire, ValeursAutorisees = new int[0] };
        }

        public static ChampSpec Date(string nom, bool obligatoire = false)
        {
            return new ChampSpec { Nom = nom, Type = TypeChamp.Date, Obligatoire = obligatoire, ValeursAutorisees = new int[0] };
        }

        /// <summary>
        /// Colonne de retour (rempli par le connecteur vers Flowork, ex. totaux du document) : présente dans le fichier
        /// pour garder la même structure à l'aller et au retour, jamais contrôlée ni lue à l'aller.
        /// </summary>
        public static ChampSpec Retour(string nom)
        {
            return new ChampSpec { Nom = nom, Type = TypeChamp.Texte, LongueurMax = int.MaxValue, EstRetour = true, ValeursAutorisees = new int[0] };
        }

        /// <summary>Colonne de retour : ignorée à l'aller (voir <see cref="Retour(string)"/>).</summary>
        public bool EstRetour { get; private set; }
    }
}
