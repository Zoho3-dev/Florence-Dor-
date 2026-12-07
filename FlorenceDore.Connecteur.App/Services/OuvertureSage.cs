/*
 * OuvertureSage.cs — Ouvre dans Sage Gestion commerciale ce que représente une ligne du détail d'un import (double-clic) :
 *   le document de vente, la fiche du client (comptes, contacts, lieux de livraison) ou la fiche de l'article.
 * Passe par la ligne de commande de Sage (manuel « Sage 100 Programmes externes », fonctions publiées de la Gestion
 * commerciale) : GecoMaes.exe "<fichier .gcm>" -cmd="Document.Show(Type=…,Piece='…')", -cmd="Tiers.Show(Tiers='…')"
 * ou -cmd="Article.Show(Article='…')".
 * Le mot de passe n'est jamais transmis : Sage le demande lui-même si besoin.
 */
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using FlorenceDore.Connecteur.App.Models;

namespace FlorenceDore.Connecteur.App.Services
{
    internal static class OuvertureSage
    {
        /// <summary>DO_Type du fichier Flowork → type de document attendu par Document.Show (énumérateur du manuel Sage).</summary>
        private static readonly Dictionary<string, string> TypesDocument = new()
        {
            ["3"] = "BonLivraisonClient",
            ["6"] = "FactureClient"
        };

        /// <summary>
        /// Code Sage admis dans la commande : lettres, chiffres et - _ . / uniquement (rien d'autre n'entre dans la commande).
        /// \z et non $ : $ accepterait un saut de ligne final.
        /// </summary>
        private static readonly Regex CodeValide = new(@"^[A-Za-z0-9_\-./]+\z");

        /// <summary>Colonnes du fichier dont le double-clic a besoin pour un onglet (gardées même si elles ne sont pas affichées).</summary>
        public static IEnumerable<string> Champs(ImportKind onglet) => onglet switch
        {
            ImportKind.DocumentsVente => new[] { "DO_Piece", "DO_Type" },
            ImportKind.Clients or ImportKind.Contacts or ImportKind.LieuxLivraison => new[] { "CT_Num" },
            ImportKind.Articles => new[] { "AR_Ref" },
            _ => Array.Empty<string>()
        };

        /// <summary>Vrai si la ligne est un document, un client ou un article présent dans Sage, qu'on sait ouvrir.</summary>
        public static bool PeutOuvrir(ImportRowResult ligne) => Commande(ligne) != null;

        /// <summary>Lance Sage sur ce que représente la ligne. Retourne null si Sage est lancé, sinon le message d'erreur.</summary>
        public static string Ouvrir(string fichierGcm, ImportRowResult ligne)
        {
            string commande = Commande(ligne);
            if (commande == null) return "Cette ligne ne correspond pas à un document, un client ou un article présent dans Sage.";
            if (string.IsNullOrWhiteSpace(fichierGcm) || !File.Exists(fichierGcm))
                return "Fichier de la base Sage (.gcm) introuvable : vérifier Paramètres > Connexion Sage.\n" + fichierGcm;

            try
            {
                string gecoMaes = TrouverGecoMaes();
                if (gecoMaes == null)
                    return "Sage Gestion commerciale (GecoMaes.exe) n'est pas installé sur ce poste.";

                using (Process.Start(new ProcessStartInfo
                {
                    FileName = gecoMaes,
                    Arguments = "\"" + fichierGcm + "\" -cmd=\"" + commande + "\"",
                    UseShellExecute = false
                }))
                {
                }
                return null;
            }
            catch (Exception ex)
            {
                // Dossier Sage illisible, lancement refusé… : message à l'utilisateur, jamais d'exception non gérée.
                return "Impossible de lancer Sage : " + ex.Message;
            }
        }

        /// <summary>
        /// Commande Sage qui ouvre la ligne, ou null : ligne en erreur (rien dans Sage), onglet sans fenêtre Sage (familles),
        /// code absent ou invalide. Contacts et lieux de livraison n'ont pas de fenêtre propre : la fiche du client les affiche.
        /// Longueurs maximales des codes Sage : DO_Piece 13, CT_Num 17, AR_Ref 19.
        /// </summary>
        private static string Commande(ImportRowResult ligne)
        {
            if (ligne == null || ligne.Status == ImportRowStatus.Error) return null;
            switch (ligne.Kind)
            {
                case ImportKind.DocumentsVente:
                    string piece = Code(ligne, "DO_Piece", 13);
                    return piece != null && TypesDocument.TryGetValue(Valeur(ligne, "DO_Type"), out string type)
                        ? "Document.Show(Type=" + type + ",Piece='" + piece + "')"
                        : null;
                case ImportKind.Clients:
                case ImportKind.Contacts:
                case ImportKind.LieuxLivraison:
                    string client = Code(ligne, "CT_Num", 17);
                    return client == null ? null : "Tiers.Show(Tiers='" + client + "')";
                case ImportKind.Articles:
                    string article = Code(ligne, "AR_Ref", 19);
                    return article == null ? null : "Article.Show(Article='" + article + "')";
                default:
                    return null;
            }
        }

        /// <summary>Valeur de la colonne si c'est un code Sage admis d'au plus longueurMax caractères, sinon null.</summary>
        private static string Code(ImportRowResult ligne, string cle, int longueurMax)
        {
            string valeur = Valeur(ligne, cle);
            return valeur.Length <= longueurMax && CodeValide.IsMatch(valeur) ? valeur : null;
        }

        /// <summary>GecoMaes.exe dans un sous-dossier de Sage (ex. « Entreprise 100c », « Gestion commerciale 100c »).</summary>
        private static string TrouverGecoMaes()
        {
            foreach (Environment.SpecialFolder dossier in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles })
            {
                string sage = Path.Combine(Environment.GetFolderPath(dossier), "Sage");
                if (!Directory.Exists(sage)) continue;
                foreach (string produit in Directory.GetDirectories(sage))
                {
                    string exe = Path.Combine(produit, "GecoMaes.exe");
                    if (File.Exists(exe)) return exe;
                }
            }
            return null;
        }

        private static string Valeur(ImportRowResult ligne, string cle) =>
            ligne.Cells.TryGetValue(cle, out string v) ? (v ?? "").Trim() : "";
    }
}
