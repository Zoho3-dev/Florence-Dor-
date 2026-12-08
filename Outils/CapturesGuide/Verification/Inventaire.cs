/*
 * ---------------------------------------------------------------------------
 * Fichier : Verification/Inventaire.cs
 * Rôle : Inventaire automatique des textes de l'interface (projet FlorenceDore.Connecteur.App).
 * Responsabilité : Extraire tous les littéraux chaîne du code C# (commentaires ignorés ; les expressions {…} des
 *   chaînes interpolées sont gardées telles quelles), rattacher chaque texte à la section du guide la plus proche, ou
 *   l'exclure avec une raison, puis dire s'il y est décrit. Un texte fait seulement de valeurs ({…}, nombres,
 *   séparateurs) est décrit d'office.
 * Utilité : Contrôle --verifier, informatif depuis le guide court (7 chapitres) : la liste des textes non décrits
 *   aide à choisir ce qui mérite d'entrer dans le guide. Seul un renvoi « § x.y » vers une section absente échoue.
 * Interactions : Verificateur (contrôles), LecteurGuide (forme de comparaison sans accents).
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using FlorenceDore.Connecteur.App.Services;

namespace FlorenceDore.Connecteur.Outils.CapturesGuide
{
    /// <summary>Littéral chaîne trouvé dans le code (texte tel qu'affiché, échappements résolus).</summary>
    internal sealed class Litteral
    {
        public string Fichier { get; init; }
        public int Ligne { get; init; }
        public string Texte { get; init; }

        public override string ToString() => Fichier + ":" + Ligne;
    }

    internal static class Inventaire
    {
        public const string Exclu = "EXCLU";

        /// <summary>
        /// Règles de classement, dans l'ordre : la première dont le fichier et le texte correspondent s'applique.
        /// Cible : sections du guide (« § 4.1 et § 7.1 », « § 3.1 à 3.3 ») ou « EXCLU : raison ».
        /// </summary>
        private static readonly (string Fichier, string Texte, string Cible)[] Regles =
        {
            (".", @"^(Segoe UI( Semibold)?|Segoe MDL2 Assets|Consolas)$", Exclu + " : nom de police"),
            (".", @"^\\u[0-9A-Fa-f]{4}", Exclu + " : glyphe d'icône"),
            (".", @"^(dd/MM/yyyy( HH:mm)?|HH:mm|fr-FR|csv|dwmapi\.dll|light|dark|system|ui-theme\.txt|Fichiers|logo\.png|altais\.ico|excel\.png|UI|Assets)$", Exclu + " : valeur technique (format, fichier, réglage), jamais affichée"),
            (".", @"^(Software\\|AppsUseLightTheme)", Exclu + " : clé de registre"),
            (".", @"^dd/MM/yyyy à HH:mm$", Exclu + " : format de date et d'heure, jamais affiché tel quel"),
            (".", @"\|\*\.|^\|Tous les fichiers", Exclu + " : filtre de types de fichiers des fenêtres Windows Ouvrir et Enregistrer, sans action à expliquer"),
            (".", @"^tel:", Exclu + " : adresse technique du lien téléphonique (le numéro affiché est cité en 7.2)"),
            (".", @"^(ChargerLogo\w*|LoadAppIcon|LoadThemeMode|SaveThemeMode|ResolveDark|LireEtatExport|LoadRetours|OuvrirDossier|ReloadHistoryFromDisk|MajValeursSqlDuGcm|ParcourirFichier|OuvrirUrl:.*|RunDrawer\.BackdropCapture|DoubleBuffered|ImageGuideChargee)$", Exclu + " : nom de contexte pour la trace de débogage, jamais affiché"),
            ("SafeExecution", ".", Exclu + " : trace de débogage (sortie Debug), jamais affichée"),
            (@"Models/ImportError\.cs", ".", Exclu + " : ToString() de débogage, jamais appelé par l'interface"),
            (@"Models/ImportRecord\.cs|ImportHistoryStore", "^(ok|erreur)$", Exclu + " : statut interne"),
            ("OuvertureSage", @"^(BonLivraisonClient|FactureClient|Sage|GecoMaes\.exe|\^.*|"" -cmd=""|Document\.Show.*|,Piece=.*|Tiers\.Show.*|Article\.Show.*)$", Exclu + " : commande ou chemin Sage interne (GecoMaes.exe est cité dans le message affiché)"),
            ("OuvertureSage|ImportHistoryStore|ImportRowColumns", @"^[A-Z]{1,3}_\w+$", "§ 4.2 (nom de colonne du classeur, vu dans le fichier et le détail)"),
            ("ImportKindResolver", "^Export$", Exclu + " : mot-clé de reconnaissance (choix de l'icône), jamais affiché seul"),
            (".", "^Export$", "§ 5.2 (libellé de repli d'un export dans la liste des fichiers retour)"),
            ("ImportKindResolver", "^Export fichier retour$", "§ 5.2"),
            ("ImportKindResolver", ".", "§ 3.2 (cartes) et § 4.1 (historique)"),
            ("ImportHistoryStore", "automatique|simulation", "§ 1.2 (mention « automatique »)"),
            ("ImportHistoryStore", "^Traitement$", "§ 4.1 (« Erreur globale — Traitement — … », bouton Erreurs)"),
            ("ImportHistoryStore", "^(Ligne|Entête)$", "§ 4.1 (colonne Partie des documents de vente)"),
            ("ImportErrorFormatter", "^valeur « ", Exclu + " : jamais affiché, aucune erreur globale ne porte de valeur (ImportHistoryStore ne renseigne que l'onglet et le message)"),
            ("ImportErrorFormatter", ".", "§ 4.2 (fenêtres d'erreur)"),
            ("OuvertureSage", ".", "§ 4.1 (double-clic vers Sage) et § 7.1"),
            (@"Program\.cs", ".", "§ 7.1 (erreur inattendue)"),
            ("DateField", "^[LMJVSD]$", Exclu + " : initiale d'un jour de la semaine en tête du calendrier"),
            ("DateField", ".", "§ 5.1 (calendrier de la période)"),
            ("ErrorDetailForm", "^Aucune erreur détaillée disponible", Exclu + " : texte de repli jamais atteint (chaque ouverture de la fenêtre lui transmet au moins un message)"),
            ("ErrorDetailForm", ".", "§ 4.1 et § 4.2"),
            ("HistoryRowBuilder|HistoryTableLayout", "^EXPORT$", "§ 4.1 (export des lignes) et § 5.2 (colonne EXPORT des fichiers retour)"),
            ("HistoryRowBuilder|HistoryTableLayout", ".", "§ 4.1 (liste des exécutions)"),
            ("ImportCardFactory", ".", "§ 3.2 (cartes et lancement)"),
            ("ImportRowColumns", "^(Créée|MAJ|Erreur|Déjà importé)$", "§ 4.1 (badges de statut)"),
            ("ImportRowColumns", ".", "§ 4.1 (colonnes affichées par import)"),
            ("ImportRowCsvExporter", ".", "§ 4.1 (export CSV) et § 7.1"),
            ("RelativeTimeFormat", ".", "§ 3.2 (dernier lancement) et § 5.1 (dernier export)"),
            (@"RunDrawer\.EnTete", @"^(Exporter les lignes d'import|Fichier CSV.*|\{Path.*)$", "§ 4.1 (export CSV, dialogue Windows non capturé)"),
            (@"RunDrawer\.EnTete", @"^(Colonnes|Choisir les colonnes|  ·  requis)$", "§ 4.1 (choix des colonnes)"),
            (@"RunDrawer\.EnTete", ".", "§ 4.1 (en-tête du détail, tuiles, barre d'outils)"),
            (@"RunDrawer\.Erreurs", @"^(Aucune erreur à afficher\.|Détail des erreurs.*)$", "§ 4.1 et § 7.1"),
            (@"RunDrawer\.Erreurs", @"^fichier\.xlsx$", Exclu + " : nom de repli, affiché seulement si le nom du fichier importé n'a pas été enregistré"),
            (@"RunDrawer\.Erreurs", ".", "§ 4.3 (colonnes du fichier invalides)"),
            (@"RunDrawer\.Tableau", "^(Ouvrir dans Sage)$", "§ 4.1 et § 7.1"),
            (@"RunDrawer\.Tableau", "Déjà importé|Ce document existe", "§ 4.1 (ligne déjà importée)"),
            (@"RunDrawer\.Tableau", @"Erreur — ligne|Erreur\(s\)", "§ 4.2 (ligne en erreur)"),
            (@"RunDrawer\.Tableau", ".", "§ 4.1 (tableau, filtres, pagination)"),
            // Guide intégré (vue Guide, version imprimable).
            ("LecteurGuide|DocumentGuide", ".", Exclu + " : message de contrôle du guide (outil --verifier) ou nom de ressource, jamais affiché dans l'interface"),
            ("GuideImprimable", "^Image introuvable", "§ 2.3 et § 7.1"),
            ("GuideImprimable", "Imprimer|Guide d'utilisation du connecteur|<h2>Sommaire", "§ 2.3 (version imprimable)"),
            ("GuideImprimable", ".", Exclu + " : balisage HTML et feuille de style de la version imprimable"),
            ("PageGuide|SommaireGuide", "^(Contenu du guide|Sommaire du guide)$", Exclu + " : nom accessible (lecteurs d'écran), jamais affiché"),
            ("PageGuide", "^(a a|aa)$", Exclu + " : mesure de la largeur d'une espace, jamais affichée"),
            ("PageGuide", "^Image introuvable", "§ 2.3 et § 7.1"),
            ("PageGuide|SommaireGuide|FenetreImageGuide", ".", "§ 2.3 (utiliser ce guide)"),
            (@"MainForm\.Guide", @"^\d+-[a-z0-9-]+$", Exclu + " : ancre d'un titre du guide (contrôlée par --verifier)"),
            (@"MainForm\.Guide", "absent de cette version|Version imprimable impossible", "§ 2.3 et § 7.1"),
            (@"MainForm\.Guide", ".", "§ 2.3 (utiliser ce guide)"),
            // Fenêtre principale et vues.
            (@"MainForm\.cs$", "illisible|Paramètres illisibles|valeurs par défaut|enregistrez", "§ 6.3 et § 7.1"),
            (@"MainForm\.cs$", "Traitement en cours|Un traitement est en cours", "§ 2.1 et § 7.1"),
            (@"MainForm\.cs$", "Tableau de bord|Importez le fichier", "§ 2.1 et § 3"),
            (@"MainForm\.cs$", "^Exports$|Fichiers de retour vers", "§ 2.1 et § 5"),
            (@"MainForm\.cs$", "^Paramètres$|Connexion Sage, dossiers", "§ 2.1 et § 6"),
            (@"MainForm\.cs$", "^(Imports|Guide)$", "§ 2.1"),
            (@"MainForm\.cs$", "Prêt", "§ 2.2 (pied de page)"),
            (@"MainForm\.cs$", ".", "§ 2.1 et § 2.2 (barre latérale, en-tête)"),
            (@"MainForm\.Dashboard", "^(Imports disponibles|Tous les onglets|Familles clients \\{ERP\\}|Création et mise à jour|Contacts des clients|Lieux de livraison des|Familles d'articles|Articles, prix|Entêtes et lignes|Jamais lancé)", "§ 3.2 (cartes)"),
            (@"MainForm\.Dashboard", @"Exporter les lignes|Fichier CSV|\{Path", "§ 4.1 (export CSV, dialogue Windows non capturé)"),
            (@"MainForm\.Dashboard", "Rechercher dans|Effacer la recherche|Aucun résultat", "§ 4.1 (recherche dans l'historique)"),
            (@"MainForm\.Dashboard", @"Supprimer cette|Supprimer l'historique|introuvable|Impossible de supprimer|Suppression|\{rec\.Import\}", "§ 5.2 et § 7.1 (suppression d'une exécution)"),
            (@"MainForm\.Dashboard", "Vider l'historique|déjà vide|Supprimer les|irréversible|vidé qu'en partie", "§ 4.1 et § 7.1 (vider l'historique)"),
            (@"MainForm\.Dashboard", "Impossible de modifier|Traitement en cours", "§ 2.1 et § 7.1"),
            (@"MainForm\.Dashboard", ".", "§ 4.1 (exécutions récentes)"),
            (@"MainForm\.Export", "Fichier introuvable|Fichier retour$|Redéposer|redéposé|même nom|Dossier introuvable|^Dossier$|Ouvrir le dossier|Exécutions récentes|Fichiers renvoyés|DÉPOSER|EXPORT|EXCEL|Aucun fichier retour|automatique", "§ 5.2 (fichiers retour) et § 7.1"),
            (@"MainForm\.Export", ".", "§ 5.1 (export des factures) et § 7.1"),
            (@"MainForm\.Import", ".", "§ 3.1 à 3.3, § 2.2 et § 7.1"),
            (@"MainForm\.Settings", "^(Thème d'affichage|Clair|Sombre|Système|Interface claire|Interface sombre|Suit le thème)", "§ 6.1 (carte Thème d'affichage)"),
            (@"MainForm\.Settings", "^(Client et ERP|Nom du client|Nom de l'ERP|Information libre de l'ID|Fenêtre, guide|Logiciel qui envoie|Information libre client Sage|Noms affichés dans)", "§ 6.1 (carte Client et ERP)"),
            (@"MainForm\.Settings", @"^(Connecteur Sage|Base Sage|Lecture SQL|Fichier de paramètres|Version|Objets Métiers|Non configurée|Environnement|Paramètres système|\{_parametres\.Sql)", "§ 6.1 (carte Environnement)"),
            (@"MainForm\.Settings", "^(Connecteur réalisé|Centre d'aide|https://help|tel:|02 38)", "§ 7.2 (assistance)"),
            (@"MainForm\.Settings", "^Vide = (lu|nom|auth)", "§ 6.1 (connexion SQL)"),
            (@"MainForm\.Settings", @"SQL|\.gcm : à saisir|lecture seule|Lit les numéros", "§ 6.1 et § 6.2 (connexion SQL) et § 7.1"),
            (@"MainForm\.Settings", "Base comptable|Base commerciale|Fichier Sage|Utilisateur Sage|Vide si Sage|^Mot de passe$|Chiffré sur ce poste|^Connexion Sage$|Bases Sage 100|Tester la connexion$|Échec de la connexion|Connexion réussie à|Connexion en cours|enregistré, inchangé", "§ 6.2 (connexion Sage)"),
            (@"MainForm\.Settings", "Dossier|Dépôt du fichier|Fichier renommé|Fichiers retour pour|Un journal|Partagé avec|Emplacements partagés|Parcourir|Choisir un dossier", "§ 6.1 (dossiers d'échange)"),
            (@"MainForm\.Settings", "Nom du fichier|Recherché dans|Compte de vente|Si la colonne|Catégorie comptable|Ligne de la fiche|Correspondance|\\{ERP\\}=Sage|Période d'export|En jours|Règles d'import|Valeurs utilisées", "§ 6.1 (règles d'import et d'export)"),
            (@"MainForm\.Settings", ".", "§ 6.3 (enregistrement) et § 7.1"),
            (@"MainForm\.Theme", @"^\{Client\} — Connecteur Sage V12$", "§ 2 (titre de la fenêtre)"),
            (@"MainForm\.Theme", ".", "§ 6.1 (thème d'affichage) et § 7.1"),
        };

        private static readonly Regex AvecLettre = new Regex(@"[A-Za-zÀ-ÿ]|\d \d");
        private static readonly Regex Expression = new Regex(@"\{[^{}]*\}");

        // ─── Extraction ─────────────────────────────────────────────────────────

        /// <summary>Littéraux du projet (dossiers obj et bin exclus) qui contiennent au moins une lettre.</summary>
        public static List<Litteral> Textes(string racineProjet) =>
            Litteraux(racineProjet).Where(l => AvecLettre.IsMatch(l.Texte.Trim())).ToList();

        /// <summary>Tous les littéraux chaîne des fichiers .cs du projet.</summary>
        public static List<Litteral> Litteraux(string racineProjet)
        {
            var resultat = new List<Litteral>();
            IEnumerable<string> fichiers = Directory.EnumerateFiles(racineProjet, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                            && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
                .OrderBy(f => f, StringComparer.Ordinal);
            foreach (string fichier in fichiers)
            {
                string relatif = Path.GetRelativePath(racineProjet, fichier).Replace('\\', '/');
                string source = File.ReadAllText(fichier).Replace("\r\n", "\n");
                foreach ((int ligne, string texte) in Extraire(source))
                    resultat.Add(new Litteral { Fichier = relatif, Ligne = ligne, Texte = texte });
            }
            return resultat;
        }

        /// <summary>Littéraux d'un source C# : (ligne, texte), commentaires et caractères ignorés.</summary>
        public static IEnumerable<(int Ligne, string Texte)> Extraire(string source)
        {
            var debutsDeLigne = new List<int> { 0 };
            for (int k = 0; k < source.Length; k++)
                if (source[k] == '\n') debutsDeLigne.Add(k + 1);
            int NumeroDeLigne(int position)
            {
                int index = debutsDeLigne.BinarySearch(position);
                return (index >= 0 ? index : ~index - 1) + 1;
            }

            string[] prefixes = { "$@\"", "@$\"", "$\"", "@\"", "\"" };
            int n = source.Length;
            int i = 0;
            while (i < n)
            {
                char c = source[i];
                if (string.CompareOrdinal(source, i, "//", 0, 2) == 0)
                {
                    int fin = source.IndexOf('\n', i);
                    i = fin < 0 ? n : fin;
                    continue;
                }
                if (string.CompareOrdinal(source, i, "/*", 0, 2) == 0)
                {
                    int fin = source.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    i = fin < 0 ? n : fin + 2;
                    continue;
                }
                if (c == '\'')
                {
                    int j = i + 1;
                    j += j < n && source[j] == '\\' ? 2 : 1;
                    i = j < n && source[j] == '\'' ? j + 1 : i + 1;
                    continue;
                }
                string prefixe = prefixes.FirstOrDefault(p => string.CompareOrdinal(source, i, p, 0, p.Length) == 0);
                if (prefixe != null)
                {
                    int ligne = NumeroDeLigne(i);
                    (int suite, string texte) = Lire(source, i + prefixe.Length, prefixe.Contains('$'), prefixe.Contains('@'));
                    yield return (ligne, texte);
                    i = suite;
                    continue;
                }
                i++;
            }
        }

        private static (int Suite, string Texte) Lire(string source, int i, bool interpolee, bool verbatim)
        {
            var texte = new StringBuilder();
            int n = source.Length;
            while (i < n)
            {
                char c = source[i];
                if (verbatim && c == '"' && i + 1 < n && source[i + 1] == '"')
                {
                    texte.Append('"');
                    i += 2;
                    continue;
                }
                if (!verbatim && c == '\\' && i + 1 < n)
                {
                    char suivant = source[i + 1];
                    switch (suivant)
                    {
                        case 'n': texte.Append('\n'); break;
                        case 't': texte.Append('\t'); break;
                        case '"': texte.Append('"'); break;
                        case '\\': texte.Append('\\'); break;
                        case '\'': texte.Append('\''); break;
                        case 'r': break;
                        default: texte.Append('\\').Append(suivant); break; // \uXXXX gardé tel quel (glyphes)
                    }
                    i += 2;
                    continue;
                }
                if (c == '"')
                    return (i + 1, texte.ToString());
                if (interpolee && c == '{')
                {
                    if (i + 1 < n && source[i + 1] == '{')
                    {
                        texte.Append('{');
                        i += 2;
                        continue;
                    }
                    int profondeur = 1;
                    int j = i + 1;
                    var expression = new StringBuilder();
                    while (j < n && profondeur > 0)
                    {
                        char cj = source[j];
                        if (cj == '"')
                        {
                            int k = j + 1;
                            while (k < n && source[k] != '"') k += source[k] == '\\' ? 2 : 1;
                            expression.Append(source, j, Math.Min(k + 1, n) - j);
                            j = k + 1;
                            continue;
                        }
                        if (cj == '{') profondeur++;
                        else if (cj == '}' && --profondeur == 0) break;
                        expression.Append(cj);
                        j++;
                    }
                    texte.Append('{').Append(expression).Append('}');
                    i = j + 1;
                    continue;
                }
                if (interpolee && c == '}' && i + 1 < n && source[i + 1] == '}')
                {
                    texte.Append('}');
                    i += 2;
                    continue;
                }
                texte.Append(c);
                i++;
            }
            return (i, texte.ToString());
        }

        // ─── Classement et couverture ───────────────────────────────────────────

        /// <summary>Cible du texte (sections ou « EXCLU : raison ») ; null si aucune règle ne s'applique.</summary>
        public static string Classer(Litteral litteral)
        {
            string texte = litteral.Texte.Trim();
            foreach ((string fichier, string motif, string cible) in Regles)
                if (Regex.IsMatch(litteral.Fichier, fichier) && Regex.IsMatch(texte, motif))
                    return cible;
            return null;
        }

        /// <summary>Numéros de sections cités par une cible : « § 4.1 et § 7.1 » → 4.1, 7.1 ; « § 3.1 à 3.3 » → 3.1, 3.2, 3.3.</summary>
        public static List<string> Sections(string cible)
        {
            var numeros = new List<string>();
            string sansParentheses = Regex.Replace(cible, @"\([^)]*\)", "");
            foreach (Match m in Regex.Matches(sansParentheses, @"(\d+)\.(\d+) à (\d+)\.(\d+)"))
            {
                int chapitre = int.Parse(m.Groups[1].Value);
                for (int s = int.Parse(m.Groups[2].Value); s <= int.Parse(m.Groups[4].Value); s++)
                    numeros.Add(chapitre + "." + s);
            }
            sansParentheses = Regex.Replace(sansParentheses, @"(\d+)\.(\d+) à (\d+)\.(\d+)", "");
            foreach (Match m in Regex.Matches(sansParentheses, @"§ (\d+(?:\.\d+)?)"))
                numeros.Add(m.Groups[1].Value);
            return numeros.Distinct().ToList();
        }

        /// <summary>Forme de comparaison : sans accents, minuscules, espaces et apostrophes unifiées, espaces réduites.</summary>
        public static string Normaliser(string texte)
        {
            string t = (texte ?? "").Replace("\\u00A0", " ").Replace("\\u202F", " ").Replace(' ', ' ').Replace(' ', ' ');
            return Regex.Replace(LecteurGuide.PourRecherche(t), @"\s+", " ").Trim();
        }

        /// <summary>
        /// Texte couvert : son plus long fragment constant (entre deux expressions {…} ou sauts de ligne) figure dans le
        /// guide ; sinon au moins 60 % de ses mots significatifs (4 lettres ou plus) figurent dans les sections cibles ;
        /// un texte sans mot significatif doit y figurer comme mot entier.
        /// </summary>
        public static bool Couvert(string texte, string guide, string sections)
        {
            string visible = texte;
            string plusLong = Regex.Split(visible, @"\{[^{}]*\}|\n")
                .Select(Normaliser)
                .Where(f => f.Length > 0)
                .OrderByDescending(f => f.Length)
                .FirstOrDefault();
            if (plusLong == null) return true;
            if (plusLong.Length >= 3 && guide.Contains(plusLong, StringComparison.Ordinal)) return true;

            string sansExpressions = Normaliser(Expression.Replace(visible, " "));
            if (!Regex.IsMatch(sansExpressions, "[a-z]"))
                return true; // valeurs seules (nombres, séparateurs) : rien à expliquer en dehors de la zone qui les affiche
            List<string> mots = Regex.Matches(sansExpressions, @"[a-z0-9]{4,}").Select(m => m.Value).Distinct().ToList();
            if (mots.Count == 0)
                return Regex.IsMatch(sections, @"(?<![a-z0-9])" + Regex.Escape(plusLong) + @"(?![a-z0-9])");
            var vocabulaire = new HashSet<string>(Regex.Matches(sections, @"[a-z0-9]+").Select(m => m.Value));
            return mots.Count(vocabulaire.Contains) >= Math.Ceiling(mots.Count * 0.6);
        }

        /// <summary>Texte affiché d'un littéral : balises retirées pour la version imprimable (HTML).</summary>
        public static string TexteVisible(Litteral litteral) =>
            litteral.Fichier.EndsWith("GuideImprimable.cs", StringComparison.Ordinal)
                ? Regex.Replace(litteral.Texte, "<[^>]*>", " ")
                : litteral.Texte;
    }
}
