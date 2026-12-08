/*
 * ---------------------------------------------------------------------------
 * Fichier : UI/Forms/MainForm.Import.cs (partial)
 * Rôle : Orchestration des imports Flowork vers Sage depuis l'interface.
 * Responsabilité : Sélection du fichier, exécution asynchrone du moteur (TraitementClasseur)
 *   sur un thread STA, barre de progression, rafraîchissement de l'historique.
 * Utilité : Relie les boutons des cartes d'import au moteur partagé avec la console.
 * Interactions : TraitementClasseur, Journal, Parametres (moteur) ; ExecuteurSage, ImportHistoryStore,
 *   ImportCardFactory ; MainForm.Dashboard (RefreshHistory, OpenRunDrawer).
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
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
            if (_navGuide != null) _navGuide.Enabled = enabled;
            if (_lienAide != null) _lienAide.Enabled = enabled;
            if (_historySearchBox != null) _historySearchBox.Enabled = enabled;
        }

        /// <summary>
        /// Lance un import : dialogue fichier (ouvert sur le dossier d'entrée), exécution du moteur, UI et historique.
        /// </summary>
        /// <param name="carte">Carte déclenchante : onglet à importer, ou import complet.</param>
        private async Task RunImportAsync(CarteImport carte)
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

            if (!CheckImportSettings())
                return;

            string filePath = AskImportFile(importName);
            if (filePath == null)
                return;

            FlatButton button = carte.Button;
            ShowImportInProgress(button, importName);

            OptionsTraitement options = CreateImportOptions(kind);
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
                    new TraitementClasseur(parametres, new Journal(parametres.DossierLogs))
                        .Executer(filePath, options, progression));
            }
            catch (Exception ex)
            {
                erreurFatale = ex.Message; // ex. dossier des journaux ou de l'historique inaccessible
            }
            finally
            {
                FinishImport(button, entree);
            }

            // Après la remise en état de l'interface, pour que le message ne s'affiche pas sur un écran figé.
            if (erreurFatale != null)
                MessageBox.Show(this, "Import impossible :\n" + erreurFatale, "Import",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        /// <summary>Vérifie les paramètres ; s'il en manque, les liste, ouvre la vue Paramètres et retourne false.</summary>
        private bool CheckImportSettings()
        {
            List<string> manquants = _parametres.Verifier();
            if (manquants.Count > 0)
            {
                MessageBox.Show(this,
                    "Paramètres à compléter avant de lancer un import :\n\n- " + string.Join("\n- ", manquants),
                    "Paramètres incomplets", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Navigate(AppView.Settings);
                return false;
            }
            return true;
        }

        /// <summary>Demande le fichier Excel à importer (dialogue ouvert sur le dossier d'entrée) ; null si annulé.</summary>
        private string AskImportFile(string importName)
        {
            using (OpenFileDialog ofd = new OpenFileDialog
            {
                Title = $"Import — {importName}",
                Filter = ExcelFilter,
                InitialDirectory = Directory.Exists(_parametres.DossierEntree) ? _parametres.DossierEntree : "",
                FileName = File.Exists(_parametres.CheminFichierEntree) ? _parametres.NomFichier : ""
            })
            {
                if (ofd.ShowDialog(this) != DialogResult.OK)
                    return null;
                return ofd.FileName;
            }
        }

        /// <summary>Passe l'interface en mode « import en cours » : boutons désactivés, statut et barre de progression.</summary>
        private void ShowImportInProgress(FlatButton button, string importName)
        {
            _isImporting = true;
            SetImportButtonsEnabled(false);
            button.Text = "Import en cours…";

            footerDotColor = Primary;
            footerDot.Invalidate();

            statusLabel.Text = $"Import en cours : {importName}...";
            progressPanel.Visible = true;
            progressPanel.Width = 0;
        }

        /// <summary>Options du moteur pour une carte d'import.</summary>
        private static OptionsTraitement CreateImportOptions(ImportKind kind)
        {
            // Onglets traités : un seul pour une carte d'onglet, tous (null) pour l'import complet.
            string onglet = ImportKindResolver.Onglet(kind);
            return new OptionsTraitement
            {
                Simulation = false,
                Automatique = false,
                Onglets = onglet == null ? null : new List<string> { onglet }
            };
        }

        /// <summary>Fin d'import, appelée depuis le finally : interface remise en état, puis historique, détail et statut.</summary>
        private void FinishImport(FlatButton button, EntreeHistorique entree)
        {
            _isImporting = false;
            SetImportButtonsEnabled(true);
            button.Text = entree != null ? "Relancer l'import" : "Lancer l'import";
            progressPanel.Visible = false;

            footerDotColor = Green;
            footerDot.Invalidate();

            if (entree != null)
            {
                ReloadHistoryFromDisk();
                RefreshHistory();

                ImportRecord saved = ImportHistoryStore.ToRecord(entree);
                OpenRunDrawer(saved);

                int reussies = saved.Creations + saved.Maj;
                bool structureInvalide = (entree.Onglets ?? new List<ResultatOnglet>())
                    .Any(o => o.Statut == StatutOnglet.Rejete);
                if (entree.Statut == StatutTraitement.Erreur)
                {
                    statusLabel.Text = "Import interrompu — erreur bloquante";
                }
                else if (structureInvalide && reussies == 0)
                {
                    statusLabel.Text = "Import bloqué — colonnes Excel invalides";
                }
                else if (saved.IsOk)
                {
                    statusLabel.Text = $"Import terminé — {reussies} élément(s) importé(s) avec succès";
                }
                else
                {
                    statusLabel.Text = $"Import terminé — {reussies} réussi(s), {saved.Erreurs} en erreur";
                }
            }
            else
            {
                statusLabel.Text = "Import interrompu";
            }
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
    }
}
