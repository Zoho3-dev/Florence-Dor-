/*
 * ---------------------------------------------------------------------------
 * Fichier : Demo/LotDemo.cs
 * Rôle : Lot de démonstration (vidéo, présentation) : les envois du classeur fictif, prêts à importer.
 * Responsabilité : Écrire chaque envoi dans son dossier, sous le nom de classeur attendu par le connecteur (préfixe
 *   tiré du nom du client), sans toucher à l'environnement de démonstration des captures ni aux paramètres réels.
 * Utilité : Montrer le circuit complet sur une base Sage de démonstration avec des données 100 % fictives : import
 *   avec un rejet, renvoi corrigé, puis contrôles en direct sur un envoi plein d'erreurs ou sur quelques erreurs.
 * Interactions : ClasseurFictif (données et colonnes du moteur), EnvironnementDemo.OptionsNoms (noms affichés).
 * ---------------------------------------------------------------------------
 */
using System;
using System.IO;
using System.Linq;
using FlorenceDore.Connecteur.Config;

namespace FlorenceDore.Connecteur.Outils.CapturesGuide
{
    internal static class LotDemo
    {
        /// <summary>Envois du lot, dans l'ordre de la démonstration : sous-dossier et contenu du classeur.</summary>
        private static readonly (string Dossier, VarianteClasseur Variante)[] Envois =
        {
            ("1 - Premier envoi", VarianteClasseur.PremierEnvoi),
            ("2 - Envoi corrigé", VarianteClasseur.Correction),
            ("3 - Envoi avec erreurs", VarianteClasseur.AvecErreurs),
            // Indépendant du 3 : à passer après l'envoi corrigé, pour montrer quelques rejets en peu de temps.
            ("4 - Quelques erreurs", VarianteClasseur.QuelquesErreurs)
        };

        /// <summary>Écrit le lot dans un dossier vide (créé au besoin) ; noms du client et de l'ERP des options.</summary>
        public static int Ecrire(string dossier)
        {
            if (string.IsNullOrWhiteSpace(dossier))
                throw new EchecOutil("Indiquez le dossier du lot : CapturesGuide.exe --lot \"C:\\Dossier\\Lot\".");
            dossier = Path.GetFullPath(dossier);
            if (Directory.Exists(dossier) && Directory.EnumerateFileSystemEntries(dossier).Any())
                throw new EchecOutil("Le dossier du lot n'est pas vide : " + dossier + ". Rien n'a été écrit.");

            // Paramètres en mémoire seulement : aucun fichier de paramètres n'est lu ni écrit.
            Parametres p = Parametres.ParDefaut();
            p.NomClient = Environment.GetEnvironmentVariable(EnvironnementDemo.OptionsNoms[0].Variable);
            p.NomErp = Environment.GetEnvironmentVariable(EnvironnementDemo.OptionsNoms[1].Variable);
            p.InfoLibreIdErp = Environment.GetEnvironmentVariable(EnvironnementDemo.OptionsNoms[2].Variable);
            string nomClasseur = p.Noms.Prefixe + "_IMPORT_SAGE.xlsx";

            Console.WriteLine("- Lot de démonstration : " + dossier);
            foreach (var (sousDossier, variante) in Envois)
            {
                string cible = Path.Combine(dossier, sousDossier);
                Directory.CreateDirectory(cible);
                ClasseurFictif.Ecrire(Path.Combine(cible, nomClasseur), p, variante);
                Console.WriteLine("  OK " + Path.Combine(sousDossier, nomClasseur));
            }
            Console.WriteLine();
            Console.WriteLine(Envois.Length + " classeurs écrits.");
            return 0;
        }
    }
}
