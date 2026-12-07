/*
 * ---------------------------------------------------------------------------
 * Fichier : UI/Forms/MainForm.Import.cs (partial)
 * Rôle : Orchestration des imports Flowork vers Sage depuis l'interface.
 * Responsabilité : Sélection du fichier, exécution asynchrone du moteur (TraitementClasseur)
 *   sur un thread STA, journalisation, barre de progression, rafraîchissement de l'historique.
 * Utilité : Relie les boutons des cartes d'import au moteur partagé avec la console.
 * Interactions : TraitementClasseur, Journal, Parametres (moteur) ; ExecuteurSage, ImportHistoryStore,
 *   ImportCardFactory ; MainForm.Dashboard (RefreshHistory, OpenRunDrawer).
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using FlorenceDore.Connecteur.App.Models;
using FlorenceDore.Connecteur.App.Services;
using FlorenceDore.Connecteur.App.UI;
using FlorenceDore.Connecteur.Commun;
using FlorenceDore.Connecteur.Historique;
using FlorenceDore.Connecteur.Import;

namespace FlorenceDore.Connecteur.App
{
    public partial class MainForm
    {
        /// <summary>Recharge la liste d'historique en mémoire depuis ImportHistoryStore.</summary>
        private void ReloadHistoryFromDisk()
        {
            SafeExecution.Ignore(() =>
            {
                _history.Clear();
                _history.AddRange(ImportHistoryStore.LoadAll());
            }, context: "ReloadHistoryFromDisk");
        }

        private void SetImportButtonsEnabled(bool enabled)
        {
            foreach (CarteImport carte in _cartes)
                carte.Button.Enabled = enabled;
            if (_navImports != null) _navImports.Enabled = enabled;
            if (_navExports != null) _navExports.Enabled = enabled;
            if (_navSettings != null) _navSettings.Enabled = enabled;
            if (_historySearchBox != null) _historySearchBox.Enabled = enabled;
        }

        /// <summary>
        /// Lance un import : dialogue fichier (ouvert sur le dossier d'entrée), exécution du moteur, UI et historique.
        /// </summary>
        /// <param name="carte">Carte déclenchante : onglet à importer, ou import complet.</param>
        /// <param name="preselectedFilePath">Si renseigné, saute le dialogue et importe ce fichier.</param>
        private async Task RunImportAsync(CarteImport carte, string preselectedFilePath = null)
        {
            if (_isImporting)
            {
                MessageBox.Show(
                    "Un import est déjà en cours.\nVeuillez attendre la fin du traitement avant d'en lancer un nouveau.",
                    "Import en cours",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            ImportKind kind = carte.Kind ?? ImportKind.Complet;
            string importName = ImportKindResolver.Libelle(kind);

            List<string> manquants = _parametres.Verifier();
            if (manquants.Count > 0)
            {
                MessageBox.Show(this,
                    "Paramètres à compléter avant de lancer un import :\n\n- " + string.Join("\n- ", manquants),
                    "Paramètres incomplets", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Navigate(AppView.Settings);
                return;
            }

            string filePath = preselectedFilePath;
            if (string.IsNullOrWhiteSpace(filePath))
            {
                using OpenFileDialog ofd = new OpenFileDialog
                {
                    Title = $"Import — {importName}",
                    Filter = ExcelFilter,
                    InitialDirectory = Directory.Exists(_parametres.DossierEntree) ? _parametres.DossierEntree : "",
                    FileName = File.Exists(_parametres.CheminFichierEntree) ? _parametres.NomFichier : ""
                };

                if (ofd.ShowDialog(this) != DialogResult.OK)
                {
                    AppendLog($"Import \"{importName}\" annulé par l'utilisateur.", Orange);
                    return;
                }

                filePath = ofd.FileName;
            }
            else if (!File.Exists(filePath))
            {
                MessageBox.Show(this, "Fichier introuvable.", "Import",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string fileName = Path.GetFileName(filePath);
            FlatButton button = carte.Button;

            _isImporting = true;
            SetImportButtonsEnabled(false);
            button.Text = "Import en cours…";
            ResetAllImportCardBadges();
            ImportCardFactory.UpdateBadge(carte.Badge, ImportCardState.Running);

            footerDotColor = Primary;
            footerDot.Invalidate();

            statusLabel.Text = $"Import en cours : {importName}...";
            progressPanel.Visible = true;
            progressPanel.Width = 0;

            AppendLog("───────────────────────────────────────", TextFaint);
            AppendLog($"Début import : {importName}", TextDark);
            AppendLog($"Fichier sélectionné : {fileName}", TextDark);
            AppendLog("───────────────────────────────────────", TextFaint);

            // Onglets traités : un seul pour une carte d'onglet, tous (null) pour l'import complet.
            string onglet = ImportKindResolver.Onglet(kind);
            var options = new OptionsTraitement
            {
                Simulation = false,
                Automatique = false,
                Onglets = onglet == null ? null : new List<string> { onglet }
            };
            List<string> ordre = TraitementClasseur.OrdreOnglets(_parametres)
                .Where(n => options.Onglets == null || options.Onglets.Contains(n))
                .ToList();

            // Progress<T> créé sur le thread UI : les rapports y reviennent automatiquement.
            var progression = new Progress<AvancementTraitement>(a => OnProgress(importName, ordre, a));

            EntreeHistorique entree = null;
            string erreurFatale = null;
            try
            {
                var parametres = _parametres.Copie();
                entree = await ExecuteurSage.ExecuterAsync(() =>
                {
                    var journal = new Journal(parametres.DossierLogs);
                    journal.LigneEcrite += ligne =>
                    {
                        // Ligne déjà horodatée par le moteur : on retire l'heure pour AppendLog.
                        string message = ligne.Length > 10 ? ligne.Substring(10) : ligne;
                        if (InvokeRequired)
                            BeginInvoke(new Action(() => LogFromEngine(message)));
                        else
                            LogFromEngine(message);
                    };
                    return new TraitementClasseur(parametres, journal).Executer(filePath, options, progression);
                });
            }
            catch (Exception ex)
            {
                erreurFatale = ex.Message; // ex. dossier des journaux ou de l'historique inaccessible
                AppendLog($"Erreur fatale : {ex.Message}", Red);
            }
            finally
            {
                _isImporting = false;
                SetImportButtonsEnabled(true);
                button.Text = entree != null ? "Relancer l'import" : "Lancer l'import";
                if (entree != null)
                    ImportCardFactory.UpdateBadge(carte.Badge, ImportCardState.Done);
                progressPanel.Visible = false;

                footerDotColor = Green;
                footerDot.Invalidate();

                if (entree != null)
                {
                    _lastImportId = entree.Id;
                    ReloadHistoryFromDisk();
                    RefreshHistory();
                    RefreshExportHistory();

                    ImportRecord saved = ImportHistoryStore.ToRecord(entree);
                    OpenRunDrawer(saved);

                    int reussies = saved.Creations + saved.Maj;
                    bool structureInvalide = (entree.Onglets ?? new List<ResultatOnglet>())
                        .Any(o => o.Statut == StatutOnglet.Rejete);
                    if (entree.Statut == StatutTraitement.Erreur)
                    {
                        statusLabel.Text = "Import interrompu — erreur bloquante";
                        AppendLog($"Import \"{importName}\" interrompu : {entree.Message}", Red);
                    }
                    else if (structureInvalide && reussies == 0)
                    {
                        statusLabel.Text = "Import bloqué — colonnes Excel invalides";
                        AppendLog($"Import \"{importName}\" bloqué : colonnes Excel invalides.", Red);
                    }
                    else if (saved.IsOk)
                    {
                        statusLabel.Text = $"Import terminé — {reussies} élément(s) importé(s) avec succès";
                        AppendLog($"Import \"{importName}\" terminé avec succès ({reussies} réussi(s)).", Green);
                    }
                    else
                    {
                        statusLabel.Text = $"Import terminé — {reussies} réussi(s), {saved.Erreurs} en erreur";
                        AppendLog(
                            $"Import \"{importName}\" terminé — {reussies} réussi(s), {saved.Erreurs} en erreur.",
                            Red);
                    }

                    AppendLog("Import enregistré dans l'historique.", TextMuted);
                }
                else
                {
                    statusLabel.Text = "Import interrompu";
                }
            }

            // Après la remise en état de l'interface, pour que le message ne s'affiche pas sur un écran figé.
            if (erreurFatale != null)
                MessageBox.Show(this, "Import impossible :\n" + erreurFatale, "Import",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        /// <summary>Avancement du moteur : largeur de la barre du pied de page et texte de statut.</summary>
        private void OnProgress(string importName, List<string> ordre, AvancementTraitement a)
        {
            if (a == null || ordre.Count == 0 || progressPanel.Parent == null) return;
            int index = Math.Max(0, ordre.IndexOf(a.Onglet));
            double partOnglet = a.Total > 0 ? (double)a.Traitees / a.Total : (a.Resultat != null ? 1 : 0);
            int pct = (int)(100.0 * (index + partOnglet) / ordre.Count);
            progressPanel.Width = (int)(progressPanel.Parent.Width * pct / 100.0);

            string libelleOnglet = ImportKindResolver.Libelle(ImportKindResolver.FromOnglet(a.Onglet));
            statusLabel.Text = a.Total > 0
                ? $"{importName} — {libelleOnglet} : {a.Traitees}/{a.Total} lignes ({pct}%)"
                : $"{importName} — {libelleOnglet} ({pct}%)";
        }

        /// <summary>Colore les lignes du journal moteur selon leur contenu (erreur, rejet, succès).</summary>
        private void LogFromEngine(string message)
        {
            Color color = TextMuted;
            if (message.Contains("ERREUR", StringComparison.OrdinalIgnoreCase)
                || message.Contains("REJETÉ", StringComparison.OrdinalIgnoreCase))
                color = Red;
            else if (message.Contains("absent", StringComparison.OrdinalIgnoreCase))
                color = Orange;
            else if (message.StartsWith("Fin du traitement", StringComparison.OrdinalIgnoreCase))
                color = Green;
            AppendLog(message, color);
        }

        /// <summary>
        /// Journal de l'interface (fenêtre de log interne). Le journal détaillé de chaque traitement
        /// est écrit par le moteur dans le dossier Journaux des paramètres.
        /// </summary>
        private void AppendLog(string message, Color color)
        {
            string timestamp = DateTime.Now.ToString("HH:mm:ss");
            if (logTextBox == null) return;
            logTextBox.SelectionStart = logTextBox.TextLength;
            logTextBox.SelectionColor = TextFaint;
            logTextBox.AppendText($"[{timestamp}]  ");
            logTextBox.SelectionColor = color;
            logTextBox.AppendText(message + Environment.NewLine);
            logTextBox.ScrollToCaret();
        }
    }
}
