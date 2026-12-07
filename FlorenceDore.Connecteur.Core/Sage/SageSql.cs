using System;
using System.Collections.Generic;
using System.Globalization;
using FlorenceDore.Connecteur.Config;
using Microsoft.Data.SqlClient;

namespace FlorenceDore.Connecteur.Sage
{
    /// <summary>
    /// Lecture seule dans la base SQL de Sage, pour les numéros attribués par Sage que les Objets Métiers
    /// n'exposent pas (documentation Objets Métiers V12.20 : ni LI_No sur IBOClientLivraison3, ni CT_No sur
    /// IBOTiersContact3). Aucune écriture ici : toutes les écritures passent par les Objets Métiers.
    /// Chaque lecture charge la table en une requête (volumes Florence Doré : quelques milliers de lignes).
    /// </summary>
    public static class SageSql
    {
        /// <summary>Clé de rapprochement insensible à la casse et aux espaces de bord.</summary>
        public static string Cle(params string[] valeurs)
        {
            var parts = new string[valeurs.Length];
            for (int i = 0; i < valeurs.Length; i++)
                parts[i] = (valeurs[i] ?? string.Empty).Trim().ToUpperInvariant();
            return string.Join("\u001F", parts);
        }

        /// <summary>Ouvre puis referme la connexion et vérifie que la base est un dossier Sage : lève une exception sinon.</summary>
        public static void Tester(Parametres p)
        {
            using (SqlConnection connexion = Ouvrir(p))
            using (var commande = new SqlCommand("SELECT COUNT(*) FROM F_LIVRAISON", connexion))
                commande.ExecuteScalar();
        }

        /// <summary>LI_No des lieux de livraison, par CT_Num + LI_Intitule (clé <see cref="Cle"/>).</summary>
        public static Dictionary<string, int> NumerosLieux(Parametres p)
        {
            return Lire(p, "SELECT CT_Num, LI_Intitule, LI_No FROM F_LIVRAISON",
                        r => Cle(Texte(r, 0), Texte(r, 1)), 2);
        }

        /// <summary>CT_No des contacts de tiers, par CT_Num + CT_Nom + CT_Prenom (clé <see cref="Cle"/>).</summary>
        public static Dictionary<string, int> NumerosContacts(Parametres p)
        {
            return Lire(p, "SELECT CT_Num, CT_Nom, CT_Prenom, CT_No FROM F_CONTACTT",
                        r => Cle(Texte(r, 0), Texte(r, 1), Texte(r, 2)), 3);
        }

        // ─── Documents de vente (palier 2) ───────────────────────────────────────

        /// <summary>Numéros des comptes clients (CT_Type = 0), en majuscules.</summary>
        public static HashSet<string> NumerosClients(Parametres p)
        {
            return Ensemble(p, "SELECT CT_Num FROM F_COMPTET WHERE CT_Type = 0");
        }

        /// <summary>Références des articles, en majuscules.</summary>
        public static HashSet<string> ReferencesArticles(Parametres p)
        {
            return Ensemble(p, "SELECT AR_Ref FROM F_ARTICLE");
        }

        /// <summary>
        /// Numéros de pièce déjà connus de Sage pour les ventes : tout document de vente (BL, facture…) et tout BL
        /// déjà transformé en facture (le BL disparaît, la ligne de facture garde son numéro dans DL_PieceBL).
        /// </summary>
        public static HashSet<string> PiecesVenteConnues(Parametres p)
        {
            return Ensemble(p,
                "SELECT DO_Piece FROM F_DOCENTETE WHERE DO_Domaine = 0 " +
                "UNION SELECT DL_PieceBL FROM F_DOCLIGNE WHERE DO_Domaine = 0 AND DL_PieceBL IS NOT NULL AND DL_PieceBL <> ''");
        }

        /// <summary>Intitulé des lieux de livraison, par CT_Num + LI_No (clé <see cref="Cle"/>).</summary>
        public static Dictionary<string, string> IntitulesLieux(Parametres p)
        {
            var intitules = new Dictionary<string, string>();
            Parcourir(p, "SELECT CT_Num, LI_No, LI_Intitule FROM F_LIVRAISON",
                      r => intitules[Cle(Texte(r, 0), Texte(r, 1))] = Texte(r, 2));
            return intitules;
        }

        /// <summary>
        /// Lieu de livraison (LI_No) des documents de vente importables : bons de livraison (3) et factures (6),
        /// par DO_Piece en majuscules.
        /// </summary>
        public static Dictionary<string, int> LieuxDesBonsDeLivraison(Parametres p)
        {
            return Lire(p, "SELECT DO_Piece, LI_No FROM F_DOCENTETE WHERE DO_Domaine = 0 AND DO_Type IN (3, 6)",
                        r => Cle(Texte(r, 0)), 1);
        }

        /// <summary>Colonnes d'une table de la base Sage (INFORMATION_SCHEMA), insensibles à la casse.</summary>
        public static HashSet<string> ColonnesTable(Parametres p, string table)
        {
            var colonnes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Parcourir(p, "SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = @table",
                      r => colonnes.Add(Texte(r, 0)), new SqlParameter("@table", table));
            return colonnes;
        }

        /// <summary>
        /// Résultat d'une requête de lecture, une ligne par dictionnaire colonne → valeur (DBNull → null).
        /// Les valeurs variables (dates…) passent par <paramref name="parametres"/>, jamais dans le texte de la requête.
        /// </summary>
        internal static List<Dictionary<string, object>> Requete(Parametres p, string requete, params SqlParameter[] parametres)
        {
            var lignes = new List<Dictionary<string, object>>();
            Parcourir(p, requete, r =>
            {
                var ligne = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < r.FieldCount; i++)
                    ligne[r.GetName(i)] = r.IsDBNull(i) ? null : r.GetValue(i);
                lignes.Add(ligne);
            }, parametres);
            return lignes;
        }

        private static HashSet<string> Ensemble(Parametres p, string requete)
        {
            var valeurs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Parcourir(p, requete, r =>
            {
                string valeur = Texte(r, 0).Trim();
                if (valeur.Length > 0) valeurs.Add(valeur.ToUpperInvariant());
            });
            return valeurs;
        }

        /// <summary>Exécute la requête et appelle <paramref name="action"/> pour chaque ligne lue.</summary>
        private static void Parcourir(Parametres p, string requete, Action<SqlDataReader> action, params SqlParameter[] parametres)
        {
            using (SqlConnection connexion = Ouvrir(p))
            using (var commande = new SqlCommand(requete, connexion))
            {
                commande.CommandTimeout = 120;
                commande.Parameters.AddRange(parametres);
                using (SqlDataReader lecteur = commande.ExecuteReader())
                    while (lecteur.Read()) action(lecteur);
            }
        }

        private static Dictionary<string, int> Lire(Parametres p, string requete, Func<SqlDataReader, string> cle, int colonneNumero)
        {
            var numeros = new Dictionary<string, int>();
            Parcourir(p, requete, r =>
            {
                if (!r.IsDBNull(colonneNumero))
                    numeros[cle(r)] = Convert.ToInt32(r.GetValue(colonneNumero), CultureInfo.InvariantCulture);
            });
            return numeros;
        }

        private static string Texte(SqlDataReader lecteur, int colonne)
        {
            return lecteur.IsDBNull(colonne) ? string.Empty : Convert.ToString(lecteur.GetValue(colonne), CultureInfo.InvariantCulture);
        }

        private static SqlConnection Ouvrir(Parametres p)
        {
            var chaine = new SqlConnectionStringBuilder
            {
                DataSource = p.SqlServeurEffectif,
                InitialCatalog = p.SqlBaseEffective,
                ApplicationIntent = ApplicationIntent.ReadOnly,
                ApplicationName = "FlorenceDore.Connecteur",
                ConnectTimeout = 15,
                // Comme Plastem : serveur Sage local, certificat auto-signé.
                Encrypt = SqlConnectionEncryptOption.Optional,
                TrustServerCertificate = true
            };
            if (string.IsNullOrWhiteSpace(p.SqlUtilisateur))
            {
                chaine.IntegratedSecurity = true;
            }
            else
            {
                chaine.UserID = p.SqlUtilisateur;
                chaine.Password = p.SqlMotDePasse;
            }

            var connexion = new SqlConnection(chaine.ConnectionString);
            try
            {
                connexion.Open();
            }
            catch
            {
                connexion.Dispose();
                throw;
            }
            return connexion;
        }
    }
}
