using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ClosedXML.Excel;
using FlorenceDore.Connecteur.Config;
using FlorenceDore.Connecteur.Excel;
using FlorenceDore.Connecteur.Historique;
using FlorenceDore.Connecteur.Sage;

namespace FlorenceDore.Connecteur.Import
{
    /// <summary>
    /// Traitement des documents de vente (palier 2) : les deux onglets F_DOCENTETE et F_DOC_LIGNES VENTES sont lus
    /// ensemble, regroupés par DO_Piece, contrôlés, puis chaque document est créé d'un bloc, en bon de livraison
    /// (DO_Type 3) ou en facture (DO_Type 6) (<see cref="DocumentVenteImport.Creer"/>), ou rejeté en entier : son entête
    /// et toutes ses lignes portent le motif. Un document déjà présent dans Sage n'est jamais réimporté ni modifié.
    /// </summary>
    public sealed partial class TraitementClasseur
    {
        private sealed class LigneDocument
        {
            public IXLRow Xl;
            public LigneExcel Ligne;
            public readonly List<string> Erreurs = new List<string>();
        }

        private sealed class Document
        {
            public string Piece;
            public LigneDocument Entete;
            public readonly List<LigneDocument> Lignes = new List<LigneDocument>();
            /// <summary>Motifs propres au document (doublon, aucune ligne, refus Sage…).</summary>
            public readonly List<string> Erreurs = new List<string>();
            public readonly List<string> Remarques = new List<string>();
            /// <summary>Déjà présent dans Sage (anti-doublon) : motif, ou null si le document est nouveau.</summary>
            public string DejaImporte;

            public bool Valide
            {
                get { return Erreurs.Count == 0 && (Entete == null || Entete.Erreurs.Count == 0) && Lignes.All(l => l.Erreurs.Count == 0); }
            }
        }

        /// <summary>Les documents de vente font partie du traitement demandé (import complet ou carte « Documents de vente »).</summary>
        private static bool DocumentsDemandes(OptionsTraitement options)
        {
            return options.Onglets == null
                || options.Onglets.Contains(Onglets.DocumentsVente)
                || options.Onglets.Contains(Onglets.LignesVente);
        }

        private List<ResultatOnglet> TraiterDocuments(XLWorkbook classeur, SageConnexion sage, IProgress<AvancementTraitement> progression)
        {
            var resEntetes = new ResultatOnglet { Onglet = Onglets.DocumentsVente, Libelle = DocumentVenteImport.Libelle + " (entêtes)" };
            var resLignes = new ResultatOnglet { Onglet = Onglets.LignesVente, Libelle = DocumentVenteImport.Libelle + " (lignes)" };
            var resultats = new List<ResultatOnglet> { resEntetes, resLignes };
            bool simulation = sage == null;

            IXLWorksheet ongletEntetes, ongletLignes;
            bool aEntetes = classeur.TryGetWorksheet(Onglets.DocumentsVente, out ongletEntetes);
            bool aLignes = classeur.TryGetWorksheet(Onglets.LignesVente, out ongletLignes);
            if (!aEntetes && !aLignes)
            {
                foreach (ResultatOnglet r in resultats)
                {
                    r.Statut = StatutOnglet.Absent;
                    r.Message = StatutOnglet.MessageAbsent;
                }
                _journal.Ecrire("[" + Onglets.DocumentsVente + "] onglets des documents de vente absents : ignorés.");
                SignalerDocuments(progression, 0, 0, resEntetes);
                return resultats;
            }

            string erreurEntetes = aEntetes ? ControlerEntetes(ongletEntetes, DocumentVenteImport.ChampsEntete, resEntetes) : StatutOnglet.MessageAbsent;
            string erreurLignes = aLignes ? ControlerEntetes(ongletLignes, DocumentVenteImport.ChampsLignes, resLignes) : StatutOnglet.MessageAbsent;
            int statutEntetes = aEntetes ? FichierRetour.AjouterColonnes(ongletEntetes, DocumentVenteImport.ChampsEntete.Length) : 0;
            int statutLignes = aLignes ? FichierRetour.AjouterColonnes(ongletLignes, DocumentVenteImport.ChampsLignes.Length) : 0;
            if (erreurEntetes != null || erreurLignes != null)
            {
                // Un document a besoin des deux onglets : aucun document n'est importé si l'un manque ou n'est pas conforme.
                RejeterOngletDocuments(ongletEntetes, statutEntetes, resEntetes, erreurEntetes,
                    "Onglet " + Onglets.LignesVente + (aLignes ? " non conforme" : " absent") + " : aucun document importé.");
                RejeterOngletDocuments(ongletLignes, statutLignes, resLignes, erreurLignes,
                    "Onglet " + Onglets.DocumentsVente + (aEntetes ? " non conforme" : " absent") + " : aucun document importé.");
                SignalerDocuments(progression, 0, 0, resEntetes);
                return resultats;
            }

            // Lecture, contrôle de format et contrôles propres à chaque ligne.
            List<LigneDocument> entetes = LireLignesDocument(ongletEntetes, DocumentVenteImport.ChampsEntete, DocumentVenteImport.ControlerEntete);
            List<LigneDocument> lignes = LireLignesDocument(ongletLignes, DocumentVenteImport.ChampsLignes, DocumentVenteImport.ControlerLigne);
            List<Document> documents = Regrouper(entetes, lignes);

            DocumentVenteImport.ContexteSql sql = ChargerContexteSql(resEntetes, simulation);
            if (simulation) ControlerExistenceSimulation(classeur, documents, resEntetes, sql);

            int numero = 0;
            int total = documents.Count;
            var crees = new List<Document>();
            foreach (Document document in documents)
            {
                numero++;
                if (numero == 1 || numero % 5 == 0) SignalerDocuments(progression, numero, total, null);
                TraiterDocument(document, resEntetes, resLignes, statutEntetes, statutLignes, sage, sql, crees);
            }

            if (crees.Count > 0) CompleterLieuxDesBons(ongletEntetes, crees, resEntetes);

            TerminerDocuments(resultats, documents, crees, entetes.Count, lignes.Count, simulation);
            SignalerDocuments(progression, total, total, resEntetes);
            return resultats;
        }

        /// <summary>Traite un document regroupé : rejet, déjà importé, validation (simulation) ou création dans Sage (rejet si Sage refuse).</summary>
        private void TraiterDocument(Document document, ResultatOnglet resEntetes, ResultatOnglet resLignes, int statutEntetes, int statutLignes,
                                     SageConnexion sage, DocumentVenteImport.ContexteSql sql, List<Document> crees)
        {
            if (!document.Valide)
            {
                RejeterDocument(document, resEntetes, resLignes, statutEntetes, statutLignes);
                return;
            }

            if (document.DejaImporte != null)
            {
                MarquerDejaImporte(document, resEntetes, resLignes, statutEntetes, statutLignes);
                return;
            }

            if (sage == null) // simulation : rien n'est créé dans Sage
            {
                ValiderDocument(document, resEntetes, resLignes, statutEntetes, statutLignes, null, true);
                return;
            }

            try
            {
                DocumentVenteImport.BonCree cree = DocumentVenteImport.Creer(
                    document.Entete.Ligne, document.Lignes.Select(l => l.Ligne).ToList(), sage, sql, IntitulesSage.Documents01A04);
                document.Remarques.AddRange(cree.Remarques);
                EcrireRetourBon(document.Entete.Xl, cree);
                ValiderDocument(document, resEntetes, resLignes, statutEntetes, statutLignes, cree, false);
                if (sql != null && sql.PiecesConnues != null) sql.PiecesConnues.Add(document.Piece);
                crees.Add(document);
            }
            catch (DocumentDejaImporteException ex)
            {
                document.DejaImporte = ex.Message;
                MarquerDejaImporte(document, resEntetes, resLignes, statutEntetes, statutLignes);
            }
            catch (Exception ex)
            {
                document.Erreurs.Add(ex.Message);
                RejeterDocument(document, resEntetes, resLignes, statutEntetes, statutLignes);
            }
        }

        /// <summary>Fin du traitement des documents : statut des deux onglets, lignes dans l'ordre du fichier, bilan au journal.</summary>
        private void TerminerDocuments(List<ResultatOnglet> resultats, List<Document> documents, List<Document> crees,
                                       int nbEntetes, int nbLignes, bool simulation)
        {
            foreach (ResultatOnglet r in resultats)
            {
                r.Statut = r.Rejets > 0 ? StatutOnglet.AvecRejets : StatutOnglet.Succes;
                r.Lignes = r.Lignes.OrderBy(l => l.Ligne).ToList();
            }
            int dejaImportes = documents.Count(d => d.Valide && d.DejaImporte != null);
            _journal.Ecrire(string.Format("[{0}] {1} document(s) : {2} {3}, {4} déjà importé(s) (ignorés), {5} rejeté(s) ; {6} ligne(s) d'entête, {7} ligne(s) d'articles.",
                DocumentVenteImport.Libelle, documents.Count, simulation ? documents.Count(d => d.Valide && d.DejaImporte == null) : crees.Count,
                simulation ? "valide(s)" : "créé(s) dans Sage", dejaImportes, documents.Count(d => !d.Valide), nbEntetes, nbLignes));
        }

        private void RejeterOngletDocuments(IXLWorksheet onglet, int colonneStatut, ResultatOnglet resultat, string erreurPropre, string erreurAutreOnglet)
        {
            if (onglet == null)
            {
                resultat.Statut = StatutOnglet.Absent;
                resultat.Message = StatutOnglet.MessageAbsent;
                return;
            }
            resultat.Statut = StatutOnglet.Rejete;
            resultat.Message = erreurPropre ?? erreurAutreOnglet;
            FichierRetour.RejeterOnglet(onglet, colonneStatut, resultat.Message);
            _journal.Ecrire("[" + resultat.Onglet + "] REJETÉ : " + resultat.Message);
        }

        private static List<LigneDocument> LireLignesDocument(IXLWorksheet onglet, IReadOnlyList<ChampSpec> champs, Func<LigneExcel, List<string>> controleMetier)
        {
            var lignes = new List<LigneDocument>();
            foreach (IXLRow ligneXl in onglet.RowsUsed().Skip(1))
            {
                LigneExcel ligne = LigneExcel.Lire(ligneXl, champs);
                if (ligne.EstVide()) continue;
                var ligneDoc = new LigneDocument { Xl = ligneXl, Ligne = ligne };
                ligneDoc.Erreurs.AddRange(ControleLigne.Verifier(ligne, champs.Where(c => !c.EstRetour)));
                ligneDoc.Erreurs.AddRange(controleMetier(ligne));
                lignes.Add(ligneDoc);
            }
            return lignes;
        }

        /// <summary>
        /// Regroupe entêtes et lignes par DO_Piece, dans l'ordre des entêtes. Les lignes sans entête et les entêtes en
        /// double forment leur propre « document » rejeté, pour que chaque ligne du fichier reçoive un statut.
        /// </summary>
        private static List<Document> Regrouper(List<LigneDocument> entetes, List<LigneDocument> lignes)
        {
            var documents = new List<Document>();
            var parPiece = new Dictionary<string, Document>(StringComparer.OrdinalIgnoreCase);

            foreach (LigneDocument entete in entetes)
            {
                string piece = entete.Ligne.Texte("DO_Piece");
                var document = new Document { Piece = piece, Entete = entete };
                Document premier;
                if (piece != null && parPiece.TryGetValue(piece, out premier))
                {
                    string motif = "DO_Piece " + piece + " en double dans " + Onglets.DocumentsVente
                                   + " (lignes " + premier.Entete.Ligne.Numero + " et " + entete.Ligne.Numero + ")";
                    premier.Erreurs.Add(motif);
                    document.Erreurs.Add(motif);
                }
                else if (piece != null)
                {
                    parPiece[piece] = document;
                }
                documents.Add(document);
            }

            var orphelines = new Dictionary<string, Document>(StringComparer.OrdinalIgnoreCase);
            foreach (LigneDocument ligne in lignes)
            {
                string piece = ligne.Ligne.Texte("DO_Piece") ?? string.Empty;
                Document document;
                if (parPiece.TryGetValue(piece, out document))
                {
                    document.Lignes.Add(ligne);
                    string tiers = document.Entete.Ligne.Texte("DO_Tiers");
                    string client = ligne.Ligne.Texte("CT_Num");
                    if (tiers != null && client != null && !string.Equals(tiers, client, StringComparison.OrdinalIgnoreCase))
                        ligne.Erreurs.Add("CT_Num " + client + " différent du client de l'entête (" + tiers + ")");
                    int? typeEntete = document.Entete.Ligne.Entier("DO_Type");
                    int? typeLigne = ligne.Ligne.Entier("DO_Type");
                    if (typeEntete.HasValue && typeLigne.HasValue && typeEntete.Value != typeLigne.Value)
                        ligne.Erreurs.Add("DO_Type " + typeLigne + " différent du type de l'entête (" + typeEntete + ")");
                    continue;
                }
                if (!orphelines.TryGetValue(piece, out document))
                {
                    document = new Document { Piece = piece.Length == 0 ? null : piece };
                    document.Erreurs.Add("Entête absente : aucun document " + (piece.Length == 0 ? "sans numéro" : piece) + " dans " + Onglets.DocumentsVente);
                    orphelines[piece] = document;
                    documents.Add(document);
                }
                document.Lignes.Add(ligne);
            }

            foreach (Document document in documents)
                if (document.Entete != null && document.Lignes.Count == 0)
                    document.Erreurs.Add("Aucune ligne dans " + Onglets.LignesVente + " pour " + document.Piece);
            return documents;
        }

        /// <summary>
        /// Lecture SQL (seule) des numéros de pièce connus et des lieux de livraison. Sans SQL, l'anti-doublon se limite
        /// aux documents présents du même type (Objets Métiers) et un LI_No renseigné ne peut pas être résolu : avertissement.
        /// </summary>
        private DocumentVenteImport.ContexteSql ChargerContexteSql(ResultatOnglet resEntetes, bool simulation)
        {
            if (!_p.SqlConfiguree)
            {
                AvertirDocuments(resEntetes, simulation
                    ? "Lecture SQL de Sage non configurée : contrôles d'existence (clients, articles, doublons) non faits en simulation."
                    : "Lecture SQL de Sage non configurée : anti-doublon limité aux documents encore présents (même type), LI_No non résolus.");
                return null;
            }
            try
            {
                return new DocumentVenteImport.ContexteSql
                {
                    PiecesConnues = SageSql.PiecesVenteConnues(_p),
                    IntitulesLieux = SageSql.IntitulesLieux(_p)
                };
            }
            catch (Exception ex)
            {
                AvertirDocuments(resEntetes, "Lecture SQL de Sage impossible (" + ex.Message + ") : contrôles SQL non faits.");
                return null;
            }
        }

        /// <summary>
        /// Simulation : existence des clients, articles et lieux, et doublons, en lecture SQL seule. Les clients et
        /// articles présents dans le même fichier comptent comme existants (ils seraient créés avant les documents).
        /// Pièces et lieux : ceux déjà lus par ChargerContexteSql (<paramref name="sql"/>).
        /// </summary>
        private void ControlerExistenceSimulation(XLWorkbook classeur, List<Document> documents, ResultatOnglet resEntetes,
                                                  DocumentVenteImport.ContexteSql sql)
        {
            if (sql == null) return; // lecture SQL non configurée ou impossible : déjà signalé par ChargerContexteSql
            HashSet<string> clients, articles;
            try
            {
                clients = SageSql.NumerosClients(_p);
                articles = SageSql.ReferencesArticles(_p);
            }
            catch (Exception ex)
            {
                AvertirDocuments(resEntetes, "Lecture SQL de Sage impossible (" + ex.Message
                    + ") : existence des clients et des articles non contrôlée en simulation.");
                return;
            }
            HashSet<string> pieces = sql.PiecesConnues;
            Dictionary<string, string> lieux = sql.IntitulesLieux;
            clients.UnionWith(ValeursColonne(classeur, Onglets.Clients, "CT_Num"));
            articles.UnionWith(ValeursColonne(classeur, Onglets.Articles, "AR_Ref"));

            foreach (Document document in documents.Where(d => d.Valide && d.Entete != null))
            {
                LigneExcel entete = document.Entete.Ligne;
                string tiers = entete.Texte("DO_Tiers");
                if (pieces.Contains(document.Piece))
                {
                    // Comme en réel : un document déjà dans Sage est ignoré, sans autre contrôle.
                    document.DejaImporte = "Déjà importé : le numéro " + document.Piece + " est déjà utilisé dans Sage (non modifié).";
                    continue;
                }
                if (!clients.Contains(tiers))
                    document.Erreurs.Add("Client " + tiers + " inexistant dans Sage.");
                string payeur = entete.Texte("CT_NumPayeur");
                if (payeur != null && !clients.Contains(payeur))
                    document.Erreurs.Add("Compte payeur " + payeur + " inexistant dans Sage.");
                int? lieu = entete.Entier("LI_No");
                if (lieu.HasValue && !lieux.ContainsKey(SageSql.Cle(tiers, lieu.Value.ToString(CultureInfo.InvariantCulture))))
                    document.Erreurs.Add("Lieu de livraison LI_No " + lieu + " inexistant pour le client " + tiers + ".");
                foreach (LigneDocument ligne in document.Lignes)
                {
                    string reference = ligne.Ligne.Texte("AR_Ref");
                    if (!articles.Contains(reference))
                        ligne.Erreurs.Add("Article " + reference + " inexistant dans Sage.");
                }
            }
        }

        /// <summary>Valeurs (majuscules) d'une colonne d'un onglet du classeur, repérée par son en-tête.</summary>
        private static IEnumerable<string> ValeursColonne(XLWorkbook classeur, string nomOnglet, string colonne)
        {
            IXLWorksheet onglet;
            if (!classeur.TryGetWorksheet(nomOnglet, out onglet)) return Enumerable.Empty<string>();
            int index = LireEntetes(onglet).IndexOf(colonne) + 1;
            if (index == 0) return Enumerable.Empty<string>();
            return onglet.RowsUsed().Skip(1)
                .Select(r => r.Cell(index).GetString().Trim().ToUpperInvariant())
                .Where(v => v.Length > 0)
                .ToList();
        }

        private void RejeterDocument(Document document, ResultatOnglet resEntetes, ResultatOnglet resLignes, int statutEntetes, int statutLignes)
        {
            // Motif du document : ses propres erreurs, puis celles de l'entête et des lignes, pour que chaque ligne
            // rejetée « par solidarité » dise pourquoi.
            var motifs = new List<string>(document.Erreurs);
            if (document.Entete != null) motifs.AddRange(document.Entete.Erreurs);
            foreach (LigneDocument ligne in document.Lignes)
                motifs.AddRange(ligne.Erreurs.Select(e => "ligne " + ligne.Ligne.Numero + " : " + e));
            string motifDocument = "Document " + (document.Piece ?? "sans numéro") + " rejeté : " + string.Join(" ; ", motifs.Distinct());

            if (document.Entete != null)
            {
                string remarque = document.Erreurs.Count == 0 && document.Entete.Erreurs.Count > 0 && document.Lignes.All(l => l.Erreurs.Count == 0)
                    ? string.Join(" ; ", document.Entete.Erreurs)
                    : motifDocument;
                RejeterLigneDocument(resEntetes, document.Entete, statutEntetes, remarque, document.Piece);
            }
            foreach (LigneDocument ligne in document.Lignes)
            {
                string remarque = ligne.Erreurs.Count > 0 && document.Erreurs.Count == 0
                    ? string.Join(" ; ", ligne.Erreurs) + (document.Lignes.Count > 1 || document.Entete != null ? " (document entier rejeté)" : string.Empty)
                    : motifDocument;
                RejeterLigneDocument(resLignes, ligne, statutLignes, remarque, document.Piece);
            }
            _journal.Ecrire("[" + DocumentVenteImport.Libelle + "] " + motifDocument);
        }

        /// <summary>
        /// Document déjà présent dans Sage (anti-doublon) : statut « DEJA IMPORTE » sur l'entête et ses lignes, compté à
        /// part (pas un rejet). Visible pour signaler qu'une éventuelle modification envoyée par Flowork n'est pas appliquée.
        /// </summary>
        private void MarquerDejaImporte(Document document, ResultatOnglet resEntetes, ResultatOnglet resLignes, int statutEntetes, int statutLignes)
        {
            string remarque = document.DejaImporte;
            if (document.Entete != null) MarquerLigneDejaImportee(resEntetes, document.Entete, statutEntetes, remarque);
            foreach (LigneDocument ligne in document.Lignes)
                MarquerLigneDejaImportee(resLignes, ligne, statutLignes, remarque);
            _journal.Ecrire("[" + DocumentVenteImport.Libelle + "] " + remarque);
        }

        private static void MarquerLigneDejaImportee(ResultatOnglet resultat, LigneDocument ligne, int colonneStatut, string remarque)
        {
            FichierRetour.Ecrire(ligne.Xl, colonneStatut, FichierRetour.DejaImporte, remarque);
            resultat.DejaImportes++;
            resultat.Lignes.Add(new LigneTraitee { Ligne = ligne.Ligne.Numero, Statut = StatutLigne.DejaImporte, Valeurs = ligne.Ligne.Valeurs(), Remarque = remarque });
        }

        private static void RejeterLigneDocument(ResultatOnglet resultat, LigneDocument ligne, int colonneStatut, string remarque, string piece)
        {
            FichierRetour.Ecrire(ligne.Xl, colonneStatut, FichierRetour.Rejet, remarque);
            resultat.Rejets++;
            resultat.Lignes.Add(new LigneTraitee { Ligne = ligne.Ligne.Numero, Statut = StatutLigne.Rejet, Valeurs = ligne.Ligne.Valeurs(), Remarque = remarque });
            resultat.LignesRejetees.Add(new LigneRejetee
            {
                Onglet = resultat.Libelle,
                Ligne = ligne.Ligne.Numero,
                Cle = string.Join(" · ", new[] { piece, ligne.Ligne.Texte("AR_Ref") }.Where(v => !string.IsNullOrEmpty(v))),
                Remarque = remarque
            });
        }

        private static void ValiderDocument(Document document, ResultatOnglet resEntetes, ResultatOnglet resLignes,
                                            int statutEntetes, int statutLignes, DocumentVenteImport.BonCree cree, bool simulation)
        {
            string remarque = simulation ? "Simulation : document valide"
                : cree != null && !string.IsNullOrEmpty(cree.Description) ? cree.Description : "Document créé dans Sage";
            if (document.Remarques.Count > 0) remarque += " — " + string.Join(" ; ", document.Remarques);
            string statut = simulation ? StatutLigne.Valide : StatutLigne.Cree;

            var entete = document.Entete;
            FichierRetour.Ecrire(entete.Xl, statutEntetes, FichierRetour.Ok, simulation ? "Simulation : document valide" : remarque);
            resEntetes.Ok++;
            if (!simulation) resEntetes.Creations++;
            Dictionary<string, string> valeurs = entete.Ligne.Valeurs();
            if (cree != null && cree.TotalHT.HasValue) valeurs["DO_TotalHT"] = cree.TotalHT.Value.ToString("0.00", CultureInfo.InvariantCulture);
            resEntetes.Lignes.Add(new LigneTraitee { Ligne = entete.Ligne.Numero, Statut = statut, Valeurs = valeurs, Remarque = remarque });

            foreach (LigneDocument ligne in document.Lignes)
            {
                FichierRetour.Ecrire(ligne.Xl, statutLignes, FichierRetour.Ok, simulation ? "Simulation : ligne valide" : string.Empty);
                resLignes.Ok++;
                if (!simulation) resLignes.Creations++;
                resLignes.Lignes.Add(new LigneTraitee { Ligne = ligne.Ligne.Numero, Statut = statut, Valeurs = ligne.Ligne.Valeurs(), Remarque = string.Empty });
            }
        }

        /// <summary>Colonnes de retour de l'entête : heure et totaux relus dans Sage.</summary>
        private static void EcrireRetourBon(IXLRow ligne, DocumentVenteImport.BonCree cree)
        {
            Ecrire(ligne, "DO_Heure", cree.Heure.HasValue ? cree.Heure.Value.ToString("HH:mm:ss", CultureInfo.InvariantCulture) : null);
            Ecrire(ligne, "DO_TotalHT", cree.TotalHT);
            Ecrire(ligne, "DO_TotalHTNet", cree.TotalHTNet);
            Ecrire(ligne, "DO_TotalTTC", cree.TotalTTC);
            Ecrire(ligne, "DO_NetAPayer", cree.NetAPayer);
        }

        private static void Ecrire(IXLRow ligne, string champ, object valeur)
        {
            if (valeur == null) return;
            int colonne = Array.FindIndex(DocumentVenteImport.ChampsEntete, c => c.Nom == champ) + 1;
            if (valeur is double) ligne.Cell(colonne).Value = Math.Round((double)valeur, 2);
            else ligne.Cell(colonne).Value = Convert.ToString(valeur, CultureInfo.InvariantCulture);
        }

        /// <summary>LI_No réellement porté par chaque document créé (BL ou facture, lu en SQL), renvoyé à Flowork dans la colonne LI_No.</summary>
        private void CompleterLieuxDesBons(IXLWorksheet ongletEntetes, List<Document> crees, ResultatOnglet resEntetes)
        {
            if (!_p.SqlConfiguree) return;
            Dictionary<string, int> lieux;
            try
            {
                lieux = SageSql.LieuxDesBonsDeLivraison(_p);
            }
            catch (Exception ex)
            {
                AvertirDocuments(resEntetes, "LI_No des BL non renvoyé : lecture SQL impossible (" + ex.Message + ").");
                return;
            }
            int colonne = Array.FindIndex(DocumentVenteImport.ChampsEntete, c => c.Nom == "LI_No") + 1;
            foreach (Document document in crees)
            {
                int lieu;
                if (!lieux.TryGetValue(SageSql.Cle(document.Piece), out lieu) || lieu == 0) continue;
                FichierRetour.EcrireNumero(document.Entete.Xl, colonne, lieu);
                LigneTraitee traitee = resEntetes.Lignes.FirstOrDefault(l => l.Ligne == document.Entete.Ligne.Numero);
                if (traitee != null) traitee.Valeurs["LI_No"] = lieu.ToString(CultureInfo.InvariantCulture);
            }
        }

        private void AvertirDocuments(ResultatOnglet resultat, string message)
        {
            resultat.Message = string.IsNullOrEmpty(resultat.Message) ? message : resultat.Message + " " + message;
            _journal.Ecrire("[" + DocumentVenteImport.Libelle + "] ATTENTION : " + message);
        }

        private static void SignalerDocuments(IProgress<AvancementTraitement> progression, int traites, int total, ResultatOnglet resultat)
        {
            if (progression != null)
                progression.Report(new AvancementTraitement { Onglet = Onglets.DocumentsVente, Traitees = traites, Total = total, Resultat = resultat });
        }
    }
}
