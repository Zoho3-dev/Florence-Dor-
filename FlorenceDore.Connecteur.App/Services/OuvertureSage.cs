/*
 * OuvertureSage.cs — Ouvre un document de vente dans Sage Gestion commerciale (double-clic dans le détail d'un import).
 * Passe par la ligne de commande de Sage : GecoMaes.exe "<fichier .gcm>" -cmd="Document.Show(Type=…,Piece='…')".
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
        /// <summary>DO_Type du fichier Flowork → type de document attendu par Document.Show.</summary>
        private static readonly Dictionary<string, string> TypesDocument = new()
        {
            ["3"] = "BonLivraisonClient", // à confirmer sur le serveur (seul FactureClient est vérifié)
            ["6"] = "FactureClient"
        };

        /// <summary>
        /// N° de pièce Sage : lettres, chiffres et - _ . / uniquement (rien d'autre n'entre dans la commande).
        /// \z et non $ : $ accepterait un saut de ligne final.
        /// </summary>
        private static readonly Regex PieceValide = new(@"^[A-Za-z0-9_\-./]{1,13}\z");

        /// <summary>Vrai si la ligne est un document présent dans Sage (créé, mis à jour ou déjà importé) qu'on sait ouvrir.</summary>
        public static bool PeutOuvrir(ImportRowResult ligne)
        {
            if (ligne == null || ligne.Status == ImportRowStatus.Error) return false;
            return PieceValide.IsMatch(Valeur(ligne, "DO_Piece")) && TypesDocument.ContainsKey(Valeur(ligne, "DO_Type"));
        }

        /// <summary>Lance Sage sur le document de la ligne. Retourne null si Sage est lancé, sinon le message d'erreur.</summary>
        public static string OuvrirDocument(string fichierGcm, ImportRowResult ligne)
        {
            if (!PeutOuvrir(ligne)) return "Cette ligne ne correspond pas à un document de vente présent dans Sage.";
            if (string.IsNullOrWhiteSpace(fichierGcm) || !File.Exists(fichierGcm))
                return "Fichier de la base Sage (.gcm) introuvable : vérifier Paramètres > Connexion Sage.\n" + fichierGcm;

            try
            {
                string gecoMaes = TrouverGecoMaes();
                if (gecoMaes == null)
                    return "Sage Gestion commerciale (GecoMaes.exe) n'est pas installé sur ce poste.";

                string commande = "Document.Show(Type=" + TypesDocument[Valeur(ligne, "DO_Type")] + ",Piece='" + Valeur(ligne, "DO_Piece") + "')";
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
