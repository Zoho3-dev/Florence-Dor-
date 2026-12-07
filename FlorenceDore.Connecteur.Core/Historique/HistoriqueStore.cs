using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using FlorenceDore.Connecteur.Commun;

namespace FlorenceDore.Connecteur.Historique
{
    /// <summary>Détail ligne à ligne d'un traitement, stocké à part du résumé (fichier .lignes.json).</summary>
    [DataContract]
    public sealed class LignesTraitement
    {
        /// <summary>Lignes traitées, par nom d'onglet.</summary>
        [DataMember] public Dictionary<string, List<LigneTraitee>> ParOnglet { get; set; }
    }

    /// <summary>
    /// Historique partagé console / interface, sans base de données. Par traitement :
    /// un résumé « aaaaMMjj_HHmmss_id.json » (lu pour la liste) et le détail des lignes
    /// « aaaaMMjj_HHmmss_id.lignes.json » (lu à la demande, écrit sans indentation).
    /// Les fichiers retour sont archivés dans le sous-dossier « Retours ».
    /// </summary>
    public sealed class HistoriqueStore
    {
        private const string SuffixeLignes = ".lignes.json";

        private readonly string _dossier;

        public HistoriqueStore(string dossier)
        {
            _dossier = dossier;
        }

        public string DossierRetours { get { return Path.Combine(_dossier, "Retours"); } }

        public void Enregistrer(EntreeHistorique entree)
        {
            string racine = Path.Combine(_dossier, entree.Debut.ToString("yyyyMMdd_HHmmss") + "_" + entree.Id);

            // Le résumé est écrit sans les lignes (liste rapide à charger) ; les lignes vont dans leur propre fichier.
            var lignes = new Dictionary<string, List<LigneTraitee>>();
            foreach (ResultatOnglet onglet in entree.Onglets)
            {
                if (onglet.Lignes != null && onglet.Lignes.Count > 0) lignes[onglet.Onglet] = onglet.Lignes;
                onglet.Lignes = null;
            }
            try
            {
                Json.Ecrire(racine + ".json", entree);
                if (lignes.Count > 0)
                    Json.Ecrire(racine + SuffixeLignes, new LignesTraitement { ParOnglet = lignes }, indente: false);
            }
            finally
            {
                foreach (ResultatOnglet onglet in entree.Onglets)
                {
                    List<LigneTraitee> liste;
                    onglet.Lignes = lignes.TryGetValue(onglet.Onglet, out liste) ? liste : new List<LigneTraitee>();
                }
            }
        }

        /// <summary>Résumés des traitements, les plus récents d'abord (au plus <paramref name="maximum"/>), sans le détail des lignes.</summary>
        public List<EntreeHistorique> Charger(int maximum = 500)
        {
            var entrees = new List<EntreeHistorique>();
            if (!Directory.Exists(_dossier)) return entrees;

            foreach (string fichier in Resumes().OrderByDescending(f => f).Take(maximum))
            {
                try { entrees.Add(Json.Lire<EntreeHistorique>(fichier)); }
                catch (Exception) { /* fichier illisible : ignoré */ }
            }
            return entrees.OrderByDescending(e => e.Debut).ToList();
        }

        /// <summary>
        /// Complète un traitement chargé par <see cref="Charger"/> avec le détail de ses lignes
        /// (onglets sans détail : liste vide).
        /// </summary>
        public void ChargerLignes(EntreeHistorique entree)
        {
            if (entree == null || entree.Onglets == null) return;
            Dictionary<string, List<LigneTraitee>> parOnglet = null;
            string fichier = Directory.Exists(_dossier)
                ? Directory.GetFiles(_dossier, "*_" + entree.Id + SuffixeLignes).FirstOrDefault()
                : null;
            if (fichier != null)
            {
                try { parOnglet = Json.Lire<LignesTraitement>(fichier).ParOnglet; }
                catch (Exception) { /* détail illisible : lignes non affichées */ }
            }
            foreach (ResultatOnglet onglet in entree.Onglets)
            {
                List<LigneTraitee> liste = null;
                if (parOnglet != null && onglet.Onglet != null) parOnglet.TryGetValue(onglet.Onglet, out liste);
                onglet.Lignes = liste ?? onglet.Lignes ?? new List<LigneTraitee>();
            }
        }

        /// <summary>Supprime un traitement de l'historique (le fichier retour archivé est conservé).</summary>
        public bool Supprimer(string id)
        {
            if (string.IsNullOrEmpty(id) || !Directory.Exists(_dossier)) return false;
            bool supprime = false;
            foreach (string fichier in Directory.GetFiles(_dossier, "*_" + id + "*.json"))
            {
                File.Delete(fichier);
                supprime = true;
            }
            return supprime;
        }

        /// <summary>Vide l'historique ; retourne le nombre de traitements supprimés.</summary>
        public int SupprimerTout()
        {
            if (!Directory.Exists(_dossier)) return 0;
            int traitements = Resumes().Count();
            foreach (string fichier in Directory.GetFiles(_dossier, "*.json")) File.Delete(fichier);
            return traitements;
        }

        /// <summary>Chemin d'archive d'un fichier retour.</summary>
        public string CheminArchiveRetour(string nomFichier)
        {
            Directory.CreateDirectory(DossierRetours);
            return Path.Combine(DossierRetours, nomFichier);
        }

        private IEnumerable<string> Resumes()
        {
            return Directory.GetFiles(_dossier, "*.json")
                .Where(f => !f.EndsWith(SuffixeLignes, StringComparison.OrdinalIgnoreCase));
        }
    }
}
