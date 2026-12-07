using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using FlorenceDore.Connecteur.Commun;
using FlorenceDore.Connecteur.Config;
using FlorenceDore.Connecteur.Excel;
using FlorenceDore.Connecteur.Historique;
using FlorenceDore.Connecteur.Sage;

namespace FlorenceDore.Connecteur.Import
{
    public sealed class OptionsTraitement
    {
        public bool Simulation { get; set; }
        /// <summary>Lancé par le Planificateur de tâches (sinon manuel).</summary>
        public bool Automatique { get; set; }
        /// <summary>Onglets à traiter ; null = tous, dans l'ordre imposé.</summary>
        public IList<string> Onglets { get; set; }
    }

    /// <summary>Avancement transmis à l'interface : ligne en cours, puis résultat final de l'onglet.</summary>
    public sealed class AvancementTraitement
    {
        public string Onglet { get; set; }
        public int Traitees { get; set; }
        public int Total { get; set; }
        /// <summary>Renseigné quand l'onglet est terminé.</summary>
        public ResultatOnglet Resultat { get; set; }
    }

    /// <summary>
    /// Traite le classeur Flowork : onglets dans l'ordre, contrôle puis import ligne par ligne,
    /// fichier retour (Sortie + archive), archivage du fichier reçu, enregistrement dans l'historique.
    /// Ne lève pas d'exception : une erreur bloquante est rendue dans l'entrée d'historique (statut Erreur), un historique
    /// non enregistré dans son message. Seul un dossier des journaux inaccessible remonte (filet de la console et de l'interface).
    /// </summary>
    public sealed partial class TraitementClasseur
    {
        private readonly Parametres _p;
        private readonly Journal _journal;
        private readonly HistoriqueStore _historique;

        public TraitementClasseur(Parametres p, Journal journal)
        {
            _p = p;
            _journal = journal;
            _historique = new HistoriqueStore(p.DossierHistorique);
        }

        /// <summary>
        /// Imports disponibles, dans l'ordre imposé : familles clients, puis un client avant ses contacts et lieux,
        /// une famille d'articles avant ses articles.
        /// </summary>
        public static IReadOnlyList<IImportOnglet> Imports(Parametres p)
        {
            return new IImportOnglet[]
            {
                new FamilleClientImport(IntitulesSage.StatistiqueFamilleClient),
                new ClientImport(IntitulesSage.IdFlowork, IntitulesSage.ClientsLibres02A04, IntitulesSage.StatistiqueFamilleClient),
                new ContactImport(),
                new LieuLivraisonImport(),
                new FamilleArticleImport(),
                new ArticleImport(p.CompteVenteDefaut, p.CategorieComptaVenteEffective, p.CodeTaxeSage)
            };
        }

        /// <summary>
        /// Onglets dans l'ordre du traitement, pour l'avancement : ceux de <see cref="Imports"/>, puis les documents
        /// de vente (entêtes et lignes traités ensemble, signalés sous l'onglet F_DOCENTETE).
        /// </summary>
        public static IReadOnlyList<string> OrdreOnglets(Parametres p)
        {
            return Imports(p).Select(i => i.NomOnglet).Concat(new[] { Onglets.DocumentsVente }).ToList();
        }

        public EntreeHistorique Executer(string fichier, OptionsTraitement options, IProgress<AvancementTraitement> progression)
        {
            DateTime debut = DateTime.Now;
            string horodatage = debut.ToString("yyyyMMdd_HHmmss");
            List<IImportOnglet> imports = Imports(_p).Where(i => options.Onglets == null || options.Onglets.Contains(i.NomOnglet)).ToList();
            bool documents = DocumentsDemandes(options);
            List<string> libelles = imports.Select(i => i.Libelle).ToList();
            if (documents) libelles.Add(DocumentVenteImport.Libelle);

            var entree = new EntreeHistorique
            {
                Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                Debut = debut,
                Flux = FluxTraitement.Import,
                Mode = options.Simulation ? ModeTraitement.Simulation : options.Automatique ? ModeTraitement.Auto : ModeTraitement.Manuel,
                Libelle = options.Onglets == null ? "Import du fichier" : string.Join(", ", libelles),
                Fichier = Path.GetFileName(fichier),
                FichierJournal = _journal.Fichier,
                Base = _p.NomBase,
                Production = _p.Production
            };

            try
            {
                _journal.Ecrire((options.Simulation ? "SIMULATION - " : "") + "Traitement de " + fichier + " (base " + _p.NomBase + ")");
                using (var classeur = new XLWorkbook(fichier))
                {
                    SageConnexion sage = options.Simulation ? null : SageConnexion.Ouvrir(_p);
                    try
                    {
                        foreach (IImportOnglet import in imports)
                            entree.Onglets.Add(TraiterOnglet(classeur, import, sage, debut, progression));
                        // Documents de vente en dernier : ils référencent clients, lieux, contacts et articles.
                        if (documents)
                            entree.Onglets.AddRange(TraiterDocuments(classeur, sage, progression));
                    }
                    finally
                    {
                        if (sage != null) sage.Dispose();
                    }
                    EnregistrerRetour(classeur, fichier, horodatage, options.Simulation, entree);
                }

                // Le fichier reçu n'est archivé qu'après un import réel complet (pas pour un onglet seul).
                if (!options.Simulation && options.Onglets == null)
                {
                    Directory.CreateDirectory(_p.DossierTraite);
                    string archive = CheminLibre(Path.Combine(_p.DossierTraite, Path.GetFileNameWithoutExtension(fichier) + "_" + horodatage + Path.GetExtension(fichier)));
                    File.Move(fichier, archive);
                    _journal.Ecrire("Fichier archivé : " + archive);
                }

                bool rejet = entree.Onglets.Any(o => o.Rejets > 0 || o.Statut == StatutOnglet.Rejete);
                entree.Statut = rejet ? StatutTraitement.AvecRejets : StatutTraitement.Succes;
            }
            catch (Exception ex)
            {
                entree.Statut = StatutTraitement.Erreur;
                entree.Message = ex.Message;
                _journal.Ecrire("ERREUR : " + ex.Message);
            }

            entree.Fin = DateTime.Now;
            try
            {
                _historique.Enregistrer(entree);
            }
            catch (Exception ex)
            {
                // Dossier d'historique inaccessible : signalé dans le résultat, sans lever d'exception
                // (la console enchaîne l'export des factures du même passage).
                entree.Message = (string.IsNullOrEmpty(entree.Message) ? "" : entree.Message + " ; ")
                    + "historique non enregistré : " + ex.Message;
                _journal.Ecrire("ERREUR : historique non enregistré : " + ex.Message);
            }
            _journal.Ecrire(entree.TotalDejaImportes > 0
                ? string.Format("Fin du traitement : {0} OK, {1} déjà importé(s), {2} rejet(s).", entree.TotalOk, entree.TotalDejaImportes, entree.TotalRejets)
                : string.Format("Fin du traitement : {0} OK, {1} rejet(s).", entree.TotalOk, entree.TotalRejets));
            return entree;
        }

        /// <summary>
        /// Fichier retour : archivé dans l'historique, et déposé dans Sortie pour Flowork sauf en simulation
        /// (Flowork ne doit pas recevoir le résultat d'une simulation).
        /// </summary>
        private void EnregistrerRetour(XLWorkbook classeur, string fichier, string horodatage, bool simulation, EntreeHistorique entree)
        {
            string nom = Path.GetFileName(CheminLibre(_historique.CheminArchiveRetour(
                Path.GetFileNameWithoutExtension(fichier) + (simulation ? "_SIMULATION_" : "_RETOUR_") + horodatage + ".xlsx")));
            entree.FichierRetour = _historique.CheminArchiveRetour(nom);
            classeur.SaveAs(entree.FichierRetour);

            if (!simulation)
            {
                Directory.CreateDirectory(_p.DossierSortie);
                entree.FichierRetourSortie = Path.Combine(_p.DossierSortie, nom);
                File.Copy(entree.FichierRetour, entree.FichierRetourSortie, true);
                _journal.Ecrire("Fichier retour : " + entree.FichierRetourSortie);
            }
            else
            {
                _journal.Ecrire("Fichier retour de simulation : " + entree.FichierRetour);
            }
        }

        /// <summary>Chemin non encore utilisé : « nom.xlsx », sinon « nom_2.xlsx », « nom_3.xlsx »… (deux traitements dans la même seconde).</summary>
        private static string CheminLibre(string chemin)
        {
            string dossier = Path.GetDirectoryName(chemin);
            string nom = Path.GetFileNameWithoutExtension(chemin);
            string extension = Path.GetExtension(chemin);
            string libre = chemin;
            for (int i = 2; File.Exists(libre); i++) libre = Path.Combine(dossier, nom + "_" + i + extension);
            return libre;
        }

        private ResultatOnglet TraiterOnglet(XLWorkbook classeur, IImportOnglet import, SageConnexion sage, DateTime dateTraitement,
                                             IProgress<AvancementTraitement> progression)
        {
            var resultat = new ResultatOnglet { Onglet = import.NomOnglet, Libelle = import.Libelle };

            IXLWorksheet onglet;
            if (!classeur.TryGetWorksheet(import.NomOnglet, out onglet))
            {
                resultat.Statut = StatutOnglet.Absent;
                resultat.Message = StatutOnglet.MessageAbsent;
                _journal.Ecrire("[" + import.NomOnglet + "] onglet absent : ignoré.");
                Signaler(progression, import, 0, 0, resultat);
                return resultat;
            }

            List<ChampSpec> champs = ChampsPresents(onglet, import);
            // Contrôle avant l'ajout des colonnes STATUT et REMARQUE, qui écrivent dans la ligne d'en-tête.
            string erreurEntetes = ControlerEntetes(onglet, champs, resultat);
            List<string> attendus = resultat.ColonnesAttendues;
            int colonneStatut = FichierRetour.AjouterColonnes(onglet, attendus.Count);
            if (erreurEntetes != null)
            {
                resultat.Statut = StatutOnglet.Rejete;
                resultat.Message = erreurEntetes;
                FichierRetour.RejeterOnglet(onglet, colonneStatut, resultat.Message);
                _journal.Ecrire("[" + import.NomOnglet + "] REJETÉ : " + resultat.Message);
                Signaler(progression, import, 0, 0, resultat);
                return resultat;
            }

            bool simulation = sage == null;
            int colonneDateMaj = attendus.IndexOf("CT_DateMAJ") + 1; // 0 si la colonne n'existe pas
            List<IXLRow> lignes = onglet.RowsUsed().Skip(1).ToList();
            var aRetenter = new List<KeyValuePair<IXLRow, LigneExcel>>();
            int numero = 0;

            // Première passe : chaque ligne est contrôlée puis importée (ou validée en simulation).
            foreach (IXLRow ligneXl in lignes)
            {
                numero++;
                if (numero == 1 || numero % 5 == 0) Signaler(progression, import, numero, lignes.Count, null);
                TraiterLigne(resultat, import, ligneXl, champs, sage, colonneStatut, colonneDateMaj, dateTraitement, aRetenter);
            }

            // Seconde passe : la dépendance (ex. compte payeur) a pu être créée plus bas dans l'onglet ;
            // une dépendance toujours absente est cette fois rejetée.
            foreach (var element in aRetenter)
                ImporterLigne(resultat, import, element.Key, element.Value, sage, colonneStatut, colonneDateMaj, dateTraitement, null);

            resultat.Statut = resultat.Rejets > 0 ? StatutOnglet.AvecRejets : StatutOnglet.Succes;
            resultat.Lignes = resultat.Lignes.OrderBy(l => l.Ligne).ToList(); // la seconde passe ajoute en fin de liste
            if (!simulation) CompleterNumerosSage(onglet, import, resultat, attendus);
            if (!simulation) SignalerAvertissement(onglet, import, sage, resultat, colonneStatut);
            _journal.Ecrire(string.Format("[{0}] {1} OK ({2} créé(s), {3} mis à jour), {4} rejet(s)",
                import.NomOnglet, resultat.Ok, resultat.Creations, resultat.MisesAJour, resultat.Rejets));
            Signaler(progression, import, lignes.Count, lignes.Count, resultat);
            return resultat;
        }

        /// <summary>Champs du dictionnaire, sans les colonnes facultatives de fin (ajoutées après le dictionnaire) absentes du fichier.</summary>
        private static List<ChampSpec> ChampsPresents(IXLWorksheet onglet, IImportOnglet import)
        {
            int nbEntetes = LireEntetes(onglet).Count;
            List<ChampSpec> champs = import.Champs.ToList();
            while (champs.Count > 0 && champs[champs.Count - 1].Facultative && nbEntetes < champs.Count)
                champs.RemoveAt(champs.Count - 1);
            return champs;
        }

        /// <summary>Première passe d'une ligne : lecture, contrôle, puis rejet, validation (simulation) ou import dans Sage.</summary>
        private static void TraiterLigne(ResultatOnglet resultat, IImportOnglet import, IXLRow ligneXl, List<ChampSpec> champs, SageConnexion sage,
                                         int colonneStatut, int colonneDateMaj, DateTime dateTraitement,
                                         List<KeyValuePair<IXLRow, LigneExcel>> aRetenter)
        {
            LigneExcel ligne = LigneExcel.Lire(ligneXl, champs);
            if (ligne.EstVide()) return;

            List<string> erreurs = ControleLigne.Verifier(ligne, champs);
            if (erreurs.Count > 0)
            {
                Rejeter(resultat, import, ligneXl, ligne, colonneStatut, string.Join(" ; ", erreurs));
            }
            else if (sage == null) // simulation : rien n'est écrit dans Sage
            {
                FichierRetour.Ecrire(ligneXl, colonneStatut, FichierRetour.Ok, "Simulation : ligne valide");
                resultat.Ok++;
                resultat.Lignes.Add(new LigneTraitee { Ligne = ligne.Numero, Statut = StatutLigne.Valide, Valeurs = ligne.Valeurs(), Remarque = "Simulation : ligne valide" });
            }
            else
            {
                ImporterLigne(resultat, import, ligneXl, ligne, sage, colonneStatut, colonneDateMaj, dateTraitement, aRetenter);
            }
        }

        /// <summary>Importe une ligne dans Sage : OK, ou rejet ; une dépendance absente est mise de côté dans <paramref name="aRetenter"/> (null en seconde passe : rejet).</summary>
        private static void ImporterLigne(ResultatOnglet resultat, IImportOnglet import, IXLRow ligneXl, LigneExcel ligne, SageConnexion sage,
                                          int colonneStatut, int colonneDateMaj, DateTime dateTraitement,
                                          List<KeyValuePair<IXLRow, LigneExcel>> aRetenter)
        {
            try
            {
                bool cree = import.Importer(ligne, sage);
                Valider(resultat, ligneXl, ligne, cree, colonneStatut, colonneDateMaj, dateTraitement, RemarqueImport(import));
            }
            catch (DependanceAbsenteException) when (aRetenter != null)
            {
                aRetenter.Add(new KeyValuePair<IXLRow, LigneExcel>(ligneXl, ligne));
            }
            catch (Exception ex)
            {
                Rejeter(resultat, import, ligneXl, ligne, colonneStatut, ex.Message);
            }
        }

        /// <summary>
        /// Renvoie à Flowork les numéros attribués par Sage, lus en SQL (lecture seule) car les Objets Métiers
        /// ne les exposent pas : LI_No pour les lieux de livraison, CT_No pour les contacts.
        /// Sans lecture SQL configurée ou en cas d'erreur SQL, les lignes restent OK et les colonnes vides
        /// (avertissement au journal et sur l'onglet) : l'import lui-même n'est jamais remis en cause.
        /// </summary>
        private void CompleterNumerosSage(IXLWorksheet onglet, IImportOnglet import, ResultatOnglet resultat, List<string> attendus)
        {
            string colonneNumero;
            Func<Dictionary<string, int>> lire;
            Func<Dictionary<string, string>, string> cle;
            if (import.NomOnglet == Onglets.LieuxLivraison)
            {
                colonneNumero = "LI_No";
                lire = () => SageSql.NumerosLieux(_p);
                cle = v => SageSql.Cle(Valeur(v, "CT_Num"), Valeur(v, "LI_Intitule"));
            }
            else if (import.NomOnglet == Onglets.Contacts)
            {
                colonneNumero = "CT_No";
                lire = () => SageSql.NumerosContacts(_p);
                cle = v => SageSql.Cle(Valeur(v, "CT_Num"), Valeur(v, "CT_Nom"), Valeur(v, "CT_Prenom"));
            }
            else
            {
                return;
            }

            List<LigneTraitee> importees = resultat.Lignes
                .Where(l => l.Statut == StatutLigne.Cree || l.Statut == StatutLigne.MisAJour).ToList();
            int colonne = attendus.IndexOf(colonneNumero) + 1;
            if (importees.Count == 0 || colonne == 0) return;

            if (!_p.SqlConfiguree)
            {
                Avertir(resultat, import, colonneNumero + " non renvoyé : lecture SQL de Sage non configurée.");
                return;
            }

            Dictionary<string, int> numeros;
            try
            {
                numeros = lire();
            }
            catch (Exception ex)
            {
                Avertir(resultat, import, colonneNumero + " non renvoyé : lecture SQL impossible (" + ex.Message + ").");
                return;
            }

            int trouves = 0;
            foreach (LigneTraitee ligne in importees)
            {
                int numero;
                if (ligne.Valeurs == null || !numeros.TryGetValue(cle(ligne.Valeurs), out numero)) continue;
                FichierRetour.EcrireNumero(onglet.Row(ligne.Ligne), colonne, numero);
                ligne.Valeurs[colonneNumero] = numero.ToString(System.Globalization.CultureInfo.InvariantCulture);
                trouves++;
            }
            _journal.Ecrire(string.Format("[{0}] {1} renvoyé pour {2} ligne(s) sur {3}.", import.NomOnglet, colonneNumero, trouves, importees.Count));
            if (trouves < importees.Count)
                Avertir(resultat, import, string.Format("{0} introuvable en SQL pour {1} ligne(s) importée(s).", colonneNumero, importees.Count - trouves));
        }

        /// <summary>
        /// Avertissement propre à l'onglet (ex. statistique « Famille client » absente) : message sur l'onglet (journal,
        /// interface) et REMARQUE sur chaque ligne importée du fichier retour ; les lignes restent OK.
        /// </summary>
        private void SignalerAvertissement(IXLWorksheet onglet, IImportOnglet import, SageConnexion sage, ResultatOnglet resultat, int colonneStatut)
        {
            var avertissement = import as IAvertissementOnglet;
            if (avertissement == null || resultat.Ok == 0) return;
            string message;
            try
            {
                message = avertissement.Avertissement(sage);
            }
            catch (Exception ex)
            {
                message = "Contrôle du paramétrage Sage impossible : " + ex.Message;
            }
            if (string.IsNullOrEmpty(message)) return;

            Avertir(resultat, import, message);
            foreach (LigneTraitee ligne in resultat.Lignes.Where(l => l.Statut == StatutLigne.Cree || l.Statut == StatutLigne.MisAJour))
            {
                FichierRetour.Ecrire(onglet.Row(ligne.Ligne), colonneStatut, FichierRetour.Ok, "ATTENTION : " + message);
                ligne.Remarque = "ATTENTION : " + message;
            }
        }

        private void Avertir(ResultatOnglet resultat, IImportOnglet import, string message)
        {
            resultat.Message = string.IsNullOrEmpty(resultat.Message) ? message : resultat.Message + " " + message;
            _journal.Ecrire("[" + import.NomOnglet + "] ATTENTION : " + message);
        }

        private static string Valeur(Dictionary<string, string> valeurs, string champ)
        {
            string valeur;
            return valeurs.TryGetValue(champ, out valeur) ? valeur : string.Empty;
        }

        /// <summary>Remarque non bloquante laissée par l'import sur la ligne qu'il vient de traiter (vide sinon).</summary>
        private static string RemarqueImport(IImportOnglet import)
        {
            var remarque = import as IRemarqueImport;
            return remarque == null ? string.Empty : remarque.DerniereRemarque ?? string.Empty;
        }

        private static void Valider(ResultatOnglet resultat, IXLRow ligneXl, LigneExcel ligne, bool cree,
                                    int colonneStatut, int colonneDateMaj, DateTime dateTraitement, string remarque)
        {
            FichierRetour.Ecrire(ligneXl, colonneStatut, FichierRetour.Ok, remarque);
            if (colonneDateMaj > 0) FichierRetour.EcrireDate(ligneXl, colonneDateMaj, dateTraitement);
            resultat.Ok++;
            if (cree) resultat.Creations++;
            else resultat.MisesAJour++;
            resultat.Lignes.Add(new LigneTraitee
            {
                Ligne = ligne.Numero,
                Statut = cree ? StatutLigne.Cree : StatutLigne.MisAJour,
                Valeurs = ligne.Valeurs(),
                Remarque = remarque
            });
        }

        private static void Rejeter(ResultatOnglet resultat, IImportOnglet import, IXLRow ligneXl, LigneExcel ligne, int colonneStatut, string remarque)
        {
            FichierRetour.Ecrire(ligneXl, colonneStatut, FichierRetour.Rejet, remarque);
            resultat.Rejets++;
            resultat.Lignes.Add(new LigneTraitee { Ligne = ligne.Numero, Statut = StatutLigne.Rejet, Valeurs = ligne.Valeurs(), Remarque = remarque });
            resultat.LignesRejetees.Add(new LigneRejetee
            {
                Onglet = import.Libelle,
                Ligne = ligne.Numero,
                Cle = string.Join(" · ", import.ChampsCle.Select(ligne.Texte).Where(v => v != null)),
                Remarque = remarque
            });
        }

        private static void Signaler(IProgress<AvancementTraitement> progression, IImportOnglet import, int traitees, int total, ResultatOnglet resultat)
        {
            if (progression != null)
                progression.Report(new AvancementTraitement { Onglet = import.NomOnglet, Traitees = traitees, Total = total, Resultat = resultat });
        }

        /// <summary>En-têtes stricts (ordre et noms du dictionnaire) ; renvoie le motif de rejet, ou null si conformes.</summary>
        private static string ControlerEntetes(IXLWorksheet onglet, IReadOnlyList<ChampSpec> champs, ResultatOnglet resultat)
        {
            List<string> entetes = LireEntetes(onglet);
            List<string> attendus = champs.Select(c => c.Nom).ToList();
            resultat.ColonnesAttendues = attendus;
            if (entetes.SequenceEqual(attendus)) return null;
            resultat.ColonnesDetectees = entetes;
            resultat.ColonnesManquantes = attendus.Except(entetes).ToList();
            resultat.ColonnesInconnues = entetes.Where(e => e.Length > 0).Except(attendus).ToList();
            return "En-têtes non conformes au dictionnaire. Attendu : " + string.Join(", ", attendus);
        }

        private static List<string> LireEntetes(IXLWorksheet onglet)
        {
            var entetes = new List<string>();
            IXLRow premiere = onglet.Row(1);
            int derniere = premiere.LastCellUsed() == null ? 0 : premiere.LastCellUsed().Address.ColumnNumber;
            for (int colonne = 1; colonne <= derniere; colonne++)
                entetes.Add(premiere.Cell(colonne).GetString().Trim());
            return entetes;
        }
    }
}
