/*
 * ---------------------------------------------------------------------------
 * Fichier : UI/Forms/MainForm.Settings.cs (partial)
 * Rôle : Vue « Paramètres » de la fenêtre principale.
 * Responsabilité : Afficher l'environnement Sage ; éditer la connexion Sage (avec test), les dossiers
 *   d'échange, les règles d'import et d'export, les noms du client et de l'ERP (parametres.json, partagé avec la
 *   console) ;
 *   sélecteur de thème et carte Altaïs.
 * Utilité : Configuration du connecteur et de l'affichage pour l'utilisateur final.
 * Interactions : Parametres et SageConnexion (moteur), ExecuteurSage, ImportHistoryStore,
 *   AppPalette via ApplyTheme, GraphicsHelper, champs de MainForm.Export, fichier Fichiers/logo.png.
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using FlorenceDore.Connecteur.App.Services;
using FlorenceDore.Connecteur.App.UI;
using FlorenceDore.Connecteur.Config;
using FlorenceDore.Connecteur.Sage;

namespace FlorenceDore.Connecteur.App
{
    public partial class MainForm
    {
        private TextBox _setMae;
        private TextBox _setGcm;
        private TextBox _setUtilisateur;
        private TextBox _setMotDePasse;
        private bool _motDePasseModifie;
        private TextBox _setSqlServeur;
        private TextBox _setSqlBase;
        private TextBox _setSqlUtilisateur;
        private TextBox _setSqlMotDePasse;
        private bool _sqlMotDePasseModifie;
        private TextBox _setEntree;
        private TextBox _setTraite;
        private TextBox _setSortie;
        private TextBox _setLogs;
        private TextBox _setHistorique;
        private TextBox _setNomFichier;
        private TextBox _setCompteVente;
        private TextBox _setCategorie;
        private TextBox _setJoursExport;
        private TextBox _setCodesTaxe;
        private TextBox _setNomClient;
        private TextBox _setNomErp;
        private TextBox _setInfoLibreId;

        /// <summary>Hauteur d'une ligne de champs (libellé 22 + écart 8 + saisie 42 + marge).</summary>
        private const int SettingsFieldRowHeight = 80;

        /// <summary>
        /// Construit la vue Paramètres (environnement, connexion, dossiers, règles, client et ERP, thème, Altaïs). L'automatisation
        /// n'y est plus réglée (réunion du 01/12/2026) : la tâche planifiée sera définie dans une étape ultérieure.
        /// </summary>
        private Panel BuildSettingsView()
        {
            Panel view = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(32, 32, 32, 24),
                BackColor = BgApp,
                Visible = false
            };

            // Cartes dans l'ordre d'affichage ; ajoutées en sens inverse car, en Dock = Top,
            // le dernier contrôle ajouté se place tout en haut.
            var cartes = new List<Control>
            {
                WrapSettingsCard(BuildEnvironnementCard()),
                WrapSettingsCard(BuildConnexionCard()),
                WrapSettingsCard(BuildSqlCard()),
                WrapSettingsCard(BuildDossiersCard()),
                WrapSettingsCard(BuildReglesCard()),
                WrapSettingsCard(BuildClientErpCard()),
                WrapSettingsCard(BuildEnregistrerCard())
            };

            Card themeCard = new Card
            {
                Height = 210,
                BackColor = BgWhite,
                BorderColor = BorderLight,
                Radius = 12
            };

            Label themeTitle = new Label
            {
                Text = "Thème d'affichage",
                Font = UiFonts.SemiBold(11F),
                ForeColor = TextDark,
                AutoSize = true,
                Location = new Point(24, 20),
                BackColor = BgWhite
            };
            themeCard.Controls.Add(themeTitle);

            TableLayoutPanel grid = new TableLayoutPanel
            {
                ColumnCount = 3,
                RowCount = 1,
                BackColor = Color.Transparent,
                Location = new Point(22, 56),
                Height = 130
            };
            for (int i = 0; i < 3; i++)
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            themeCard.Controls.Add(grid);

            grid.Controls.Add(WrapCell(CreateThemeOption("", "Clair", "Interface claire en permanence", "light"), true), 0, 0);
            grid.Controls.Add(WrapCell(CreateThemeOption("", "Sombre", "Interface sombre en permanence", "dark"), true), 1, 0);
            grid.Controls.Add(WrapCell(CreateThemeOption("", "Système", "Suit le thème du système", "system"), false), 2, 0);

            themeCard.SizeChanged += (s, e) => grid.Width = Math.Max(themeCard.Width - 44, 100);
            cartes.Add(WrapSettingsCard(themeCard));
            cartes.Add(WrapSettingsCard(BuildAltaisAboutCard()));

            for (int i = cartes.Count - 1; i >= 0; i--)
                view.Controls.Add(cartes[i]);
            return view;
        }

        // ─── Environnement (lecture seule) ─────────────────────────────────────

        private Card BuildEnvironnementCard()
        {
            string[] envLabels = { "Connecteur Sage", "Base Sage", "Lecture SQL", "Fichier de paramètres", "Version" };
            string[] envValues =
            {
                "Objets Métiers · Sage V12", _parametres.NomBase,
                _parametres.SqlConfiguree ? $"{_parametres.SqlServeurEffectif} · {_parametres.SqlBaseEffective}" : "Non configurée",
                Parametres.Fichier, VersionApplication.ToString(3)
            };
            string[] envGlyphs = { "", "", "", "", "" };

            Card envCard = new Card
            {
                Height = 72 + envLabels.Length * 52 + 20,
                BackColor = BgWhite,
                BorderColor = BorderLight,
                Radius = 12
            };

            Label envTitle = new Label
            {
                Text = "Environnement",
                Font = UiFonts.SemiBold(11F),
                ForeColor = TextDark,
                AutoSize = true,
                Location = new Point(24, 20),
                BackColor = BgWhite
            };
            envCard.Controls.Add(envTitle);

            Label envSub = new Label
            {
                Text = "Paramètres système utilisés par le connecteur d'import.",
                Font = new Font("Segoe UI", 9F),
                ForeColor = TextMuted,
                AutoSize = true,
                Location = new Point(24, 42),
                BackColor = BgWhite
            };
            envCard.Controls.Add(envSub);

            for (int i = 0; i < envLabels.Length; i++)
            {
                Panel row = new Panel { Height = 52, Location = new Point(24, 72 + i * 52), BackColor = BgWhite };
                Color bl = BorderLight;
                row.Paint += (s, e) =>
                {
                    using Pen pen = new Pen(bl, 1);
                    e.Graphics.DrawLine(pen, 0, row.Height - 1, row.Width, row.Height - 1);
                };
                Panel ico = GraphicsHelper.CreateIconBox(envGlyphs[i], Secondary, TextMuted, 32, 10F, BgWhite);
                ico.Location = new Point(0, 10);
                ico.BackColor = BgWhite;
                row.Controls.Add(ico);
                row.Controls.Add(new Label
                {
                    Text = envLabels[i],
                    Font = new Font("Segoe UI", 9.5F),
                    ForeColor = TextDark,
                    AutoSize = true,
                    Location = new Point(40, 16),
                    BackColor = BgWhite
                });
                Label val = new Label
                {
                    Text = envValues[i],
                    Font = new Font("Consolas", 8.5F),
                    ForeColor = TextDark,
                    AutoSize = false,
                    AutoEllipsis = true,
                    TextAlign = ContentAlignment.MiddleRight,
                    Location = new Point(300, 16),
                    Size = new Size(280, 20),
                    BackColor = BgWhite
                };
                row.Controls.Add(val);
                row.Resize += (s, e) =>
                {
                    int w = Math.Max(row.Width - 240, 200);
                    val.SetBounds(row.Width - w - 20, 16, w, 20);
                };
                envCard.Controls.Add(row);
            }
            envCard.Resize += (s, e) =>
            {
                for (int i = 0; i < envCard.Controls.Count; i++)
                {
                    if (envCard.Controls[i] is Panel p && p.Height == 52)
                        p.Width = envCard.Width - 48;
                }
            };
            return envCard;
        }

        // ─── Connexion Sage ────────────────────────────────────────────────────

        private Card BuildConnexionCard()
        {
            _setMae = MakeSettingsTextBox();
            _setMae.Text = _parametres.SageFichierMae ?? "";
            _setGcm = MakeSettingsTextBox();
            _setGcm.Text = _parametres.SageFichierGcm ?? "";
            _setUtilisateur = MakeSettingsTextBox();
            _setUtilisateur.Text = _parametres.SageUtilisateur ?? "";
            _setMotDePasse = CreerChampMotDePasse(!string.IsNullOrEmpty(_parametres.SageMotDePasseChiffre));
            _motDePasseModifie = false;
            _setMotDePasse.TextChanged += (s, e) => _motDePasseModifie = true;

            var champs = new List<Control>
            {
                BuildSettingsField("Base comptable (.mae)", "Fichier Sage de la comptabilité.",
                    _setMae, () => ParcourirFichier(_setMae, "Base comptable Sage (*.mae)|*.mae")),
                BuildSettingsField("Base commerciale (.gcm)", "Fichier Sage de la gestion commerciale.",
                    _setGcm, () => ParcourirFichier(_setGcm, "Base commerciale Sage (*.gcm)|*.gcm")),
                BuildSettingsField("Utilisateur Sage", "Vide si Sage ouvre la base sans identification.", _setUtilisateur, null),
                BuildSettingsField("Mot de passe", "Chiffré sur ce poste.", _setMotDePasse, null)
            };

            Card card = BuildSettingsFormCard("Connexion Sage",
                "Bases Sage 100 V12 ouvertes par les Objets Métiers pour chaque import.", champs, 52);
            AjouterBoutonTest(card, "Tester la connexion", 176, TesterConnexionAsync);
            return card;
        }

        private Task TesterConnexionAsync(FlatButton bouton, Label resultat)
        {
            Parametres essai = _parametres.Copie();
            essai.SageFichierMae = _setMae.Text.Trim();
            essai.SageFichierGcm = _setGcm.Text.Trim();
            essai.SageUtilisateur = _setUtilisateur.Text.Trim();
            if (_motDePasseModifie) essai.SageMotDePasse = _setMotDePasse.Text;

            return LancerTest(bouton, resultat, "Échec de la connexion : ", async () =>
            {
                await ExecuteurSage.ExecuterAsync(() => SageConnexion.Tester(essai));
                return $"Connexion réussie à la base {essai.NomBase}.";
            });
        }

        /// <summary>Bouton de test en bas de la carte, suivi à droite du libellé de son résultat.</summary>
        private void AjouterBoutonTest(Card card, string texte, int largeur, Func<FlatButton, Label, Task> tester)
        {
            FlatButton bouton = new FlatButton
            {
                Text = texte,
                Fill = Secondary,
                FillHover = BorderLight,
                FillDisabled = Secondary,
                TextColor = TextDark,
                Size = new Size(largeur, 36),
                Radius = 6
            };
            Label resultat = new Label
            {
                Text = "",
                Font = new Font("Segoe UI", 9F),
                ForeColor = TextMuted,
                AutoSize = false,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = BgWhite
            };
            bouton.Clicked += async (s, e) => await tester(bouton, resultat);
            card.Controls.Add(bouton);
            card.Controls.Add(resultat);
            card.Resize += (s, e) =>
            {
                bouton.Location = new Point(24, card.Height - 60);
                resultat.SetBounds(24 + largeur + 16, card.Height - 60, Math.Max(card.Width - largeur - 64, 100), 36);
            };
        }

        /// <summary>
        /// Test de connexion : bouton désactivé pendant le test, puis message de réussite (renvoyé par
        /// <paramref name="tester"/>) en vert, ou <paramref name="echec"/> suivi de l'erreur en rouge.
        /// </summary>
        private async Task LancerTest(FlatButton bouton, Label resultat, string echec, Func<Task<string>> tester)
        {
            bouton.Enabled = false;
            resultat.ForeColor = TextMuted;
            resultat.Text = "Connexion en cours…";
            try
            {
                string message = await tester();
                resultat.ForeColor = Green;
                resultat.Text = message;
            }
            catch (Exception ex)
            {
                resultat.ForeColor = Red;
                resultat.Text = echec + ex.Message;
            }
            finally
            {
                bouton.Enabled = true;
            }
        }

        // ─── Lecture SQL de Sage ───────────────────────────────────────────────

        private Card BuildSqlCard()
        {
            // Champs vides = valeurs déduites du .gcm saisi dans « Connexion Sage », affichées en grisé
            // et recalculées à chaque modification du chemin .gcm.
            _setSqlServeur = MakeSettingsTextBox();
            _setSqlServeur.Text = _parametres.SqlServeur ?? "";
            _setSqlBase = MakeSettingsTextBox();
            _setSqlBase.Text = _parametres.SqlBase ?? "";
            MajValeursSqlDuGcm();
            _setGcm.TextChanged += (s, e) => MajValeursSqlDuGcm();
            _setSqlUtilisateur = MakeSettingsTextBox();
            _setSqlUtilisateur.Text = _parametres.SqlUtilisateur ?? "";
            _setSqlMotDePasse = CreerChampMotDePasse(!string.IsNullOrEmpty(_parametres.SqlMotDePasseChiffre));
            _sqlMotDePasseModifie = false;
            _setSqlMotDePasse.TextChanged += (s, e) => _sqlMotDePasseModifie = true;

            var champs = new List<Control>
            {
                BuildSettingsField("Serveur SQL", "Vide = lu dans le fichier .gcm.", _setSqlServeur, null),
                BuildSettingsField("Base SQL", "Vide = nom du fichier .gcm.", _setSqlBase, null),
                BuildSettingsField("Utilisateur SQL", "Vide = authentification Windows.", _setSqlUtilisateur, null),
                BuildSettingsField("Mot de passe SQL", "Chiffré sur ce poste.", _setSqlMotDePasse, null)
            };

            Card card = BuildSettingsFormCard("Connexion SQL (lecture seule)",
                "Lit les numéros attribués par Sage (lieux, contacts) que les Objets Métiers n'exposent. Aucune écriture.",
                champs, 52);
            AjouterBoutonTest(card, "Tester la connexion SQL", 196, TesterSqlAsync);
            return card;
        }

        /// <summary>Affiche en grisé, dans les champs SQL vides, le serveur et la base lus dans le .gcm saisi.</summary>
        private void MajValeursSqlDuGcm()
        {
            string gcm = _setGcm?.Text.Trim();
            string serveur = Parametres.ServeurSqlDuGcm(gcm);
            _setSqlServeur.PlaceholderText = serveur ?? "Introuvable dans le .gcm : à saisir";
            _setSqlBase.PlaceholderText = serveur != null
                ? SafeExecution.Ignore(() => Path.GetFileNameWithoutExtension(gcm), fallback: "", context: "MajValeursSqlDuGcm")
                : "Introuvable dans le .gcm : à saisir";
        }

        private Task TesterSqlAsync(FlatButton bouton, Label resultat)
        {
            Parametres essai = _parametres.Copie();
            essai.SageFichierGcm = _setGcm.Text.Trim(); // le .gcm saisi sert aussi à déduire serveur et base SQL
            essai.SqlServeur = _setSqlServeur.Text.Trim();
            essai.SqlBase = _setSqlBase.Text.Trim();
            essai.SqlUtilisateur = _setSqlUtilisateur.Text.Trim();
            if (_sqlMotDePasseModifie) essai.SqlMotDePasse = _setSqlMotDePasse.Text;

            if (!essai.SqlConfiguree)
            {
                resultat.ForeColor = Red;
                resultat.Text = "Serveur SQL introuvable dans le .gcm : renseignez le serveur et la base SQL.";
                return Task.CompletedTask;
            }

            return LancerTest(bouton, resultat, "Échec de la connexion SQL : ", async () =>
            {
                await Task.Run(() => SageSql.Tester(essai));
                return $"Connexion réussie : {essai.SqlServeurEffectif} · {essai.SqlBaseEffective} (lecture seule).";
            });
        }

        // ─── Dossiers d'échange ────────────────────────────────────────────────

        private Card BuildDossiersCard()
        {
            _setEntree = MakeSettingsTextBox();
            _setEntree.Text = _parametres.DossierEntree ?? "";
            _setTraite = MakeSettingsTextBox();
            _setTraite.Text = _parametres.DossierTraite ?? "";
            _setSortie = MakeSettingsTextBox();
            _setSortie.Text = _parametres.DossierSortie ?? "";
            _setLogs = MakeSettingsTextBox();
            _setLogs.Text = _parametres.DossierLogs ?? "";
            _setHistorique = MakeSettingsTextBox();
            _setHistorique.Text = _parametres.DossierHistorique ?? "";

            var champs = new List<Control>
            {
                BuildSettingsField("Dossier d'entrée", Appellations.Texte("Dépôt du fichier {ERP}."), _setEntree, () => ParcourirDossier(_setEntree)),
                BuildSettingsField("Dossier « Traités »", "Fichier renommé avec date et heure.", _setTraite, () => ParcourirDossier(_setTraite)),
                BuildSettingsField("Dossier d'export", Appellations.Texte("Fichiers retour pour {ERP}."), _setSortie, () => ParcourirDossier(_setSortie)),
                BuildSettingsField("Dossier des journaux", "Un journal par traitement.", _setLogs, () => ParcourirDossier(_setLogs)),
                BuildSettingsField("Dossier de l'historique", "Partagé avec l'import automatique.", _setHistorique, () => ParcourirDossier(_setHistorique))
            };
            return BuildSettingsFormCard("Dossiers d'échange",
                Appellations.Texte("Emplacements partagés avec {ERP} et avec l'import automatique."), champs, 0);
        }

        // ─── Règles d'import et d'export ───────────────────────────────────────

        private Card BuildReglesCard()
        {
            _setNomFichier = MakeSettingsTextBox();
            _setNomFichier.Text = _parametres.NomFichier ?? "";
            _setCompteVente = MakeSettingsTextBox();
            _setCompteVente.Text = _parametres.CompteVenteDefaut ?? "";
            _setCategorie = MakeSettingsTextBox();
            _setCategorie.Text = _parametres.CategorieComptaVenteEffective;
            // Intitulés Sage (informations libres clients 02 à 04, documents 01 à 04 ; statistique « Famille client ») :
            // fixés dans le code (IntitulesSage) ; l'information libre de l'identifiant est dans la carte Client et ERP.
            _setJoursExport = MakeSettingsTextBox();
            _setJoursExport.Text = _parametres.JoursExportFacturesEffectif.ToString(CultureInfo.InvariantCulture);
            _setCodesTaxe = MakeSettingsTextBox();
            _setCodesTaxe.Text = _parametres.CorrespondanceCodesTaxe ?? "";

            var champs = new List<Control>
            {
                BuildSettingsField(Appellations.Texte("Nom du fichier {ERP}"), "Recherché dans le dossier d'entrée.", _setNomFichier, null),
                BuildSettingsField("Compte de vente par défaut", "Si la colonne est vide.", _setCompteVente, null),
                BuildSettingsField("Catégorie comptable de vente", "Ligne de la fiche article.", _setCategorie, null),
                BuildSettingsField("Correspondance codes taxe", Appellations.Texte("{ERP}=Sage, ex. V20=4"), _setCodesTaxe, null),
                BuildSettingsField("Période d'export des factures",
                    $"En jours ({Parametres.JoursExportFacturesDefaut}) : réexportée à chaque export.", _setJoursExport, null)
            };
            return BuildSettingsFormCard("Règles d'import et d'export",
                "Valeurs utilisées par le moteur pour les clients, les articles, les documents de vente et l'export des factures.", champs, 0);
        }

        // ─── Client et ERP ─────────────────────────────────────────────────────

        /// <summary>
        /// Noms du client et de son ERP, repris dans tous les textes (fenêtre, messages, guide) et dans le nom des
        /// classeurs d'export ; information libre Sage qui reçoit l'identifiant du client. Voir Appellations.
        /// </summary>
        private Card BuildClientErpCard()
        {
            Appellations noms = _parametres.Noms;
            _setNomClient = MakeSettingsTextBox();
            _setNomClient.Text = noms.Client;
            _setNomErp = MakeSettingsTextBox();
            _setNomErp.Text = noms.Erp;
            _setInfoLibreId = MakeSettingsTextBox();
            _setInfoLibreId.Text = noms.IdErp;

            var champs = new List<Control>
            {
                BuildSettingsField("Nom du client", "Fenêtre, guide, noms des fichiers.", _setNomClient, null),
                BuildSettingsField("Nom de l'ERP", "Logiciel qui envoie le classeur.", _setNomErp, null),
                BuildSettingsField("Information libre de l'ID", "Information libre client Sage.", _setInfoLibreId, null)
            };
            return BuildSettingsFormCard("Client et ERP",
                "Noms affichés dans l'application, les messages et le guide ; information libre Sage de l'identifiant du client.", champs, 0);
        }

        // ─── Enregistrement ────────────────────────────────────────────────────

        private Card BuildEnregistrerCard()
        {
            Card card = new Card
            {
                Height = 64,
                BackColor = BgWhite,
                BorderColor = BorderLight,
                Radius = 12
            };

            Label info = new Label
            {
                Text = "Enregistré dans " + Parametres.Fichier + " — commun à l'interface et à l'import automatique.",
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = TextMuted,
                AutoSize = false,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = BgWhite
            };
            card.Controls.Add(info);

            FlatButton enregistrer = new FlatButton
            {
                Text = "Enregistrer les paramètres",
                Fill = Primary,
                FillHover = PrimaryHover,
                FillDisabled = PrimaryDisabled,
                TextColor = Color.White,
                Size = new Size(220, 36),
                Radius = 6,
                ArrowRight = true
            };
            enregistrer.Clicked += (s, e) => EnregistrerParametres();
            card.Controls.Add(enregistrer);

            card.Resize += (s, e) =>
            {
                enregistrer.Location = new Point(card.Width - enregistrer.Width - 24, 14);
                info.SetBounds(24, 14, Math.Max(enregistrer.Left - 40, 100), 36);
            };
            return card;
        }

        /// <summary>Contrôle la saisie, enregistre parametres.json puis reconstruit l'interface.</summary>
        private void EnregistrerParametres()
        {
            if (_isImporting)
            {
                MessageBox.Show(this, "Impossible d'enregistrer les paramètres pendant un import.",
                    "Import en cours", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (!int.TryParse(_setJoursExport.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int joursExport)
                || joursExport <= 0 || joursExport > Parametres.JoursExportFacturesMax)
            {
                MessageBox.Show(this, "La période d'export des factures doit être un nombre de jours entre 1 et "
                    + Parametres.JoursExportFacturesMax + " (ex. " + Parametres.JoursExportFacturesDefaut + ").",
                    "Paramètres", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            foreach ((TextBox champ, string libelle) in new[]
            {
                (_setNomClient, "Nom du client"), (_setNomErp, "Nom de l'ERP"), (_setInfoLibreId, "Information libre de l'ID")
            })
            {
                string refus = Appellations.Refus(champ.Text, libelle);
                if (refus != null)
                {
                    MessageBox.Show(this, refus, "Paramètres", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }

            Parametres p = _parametres.Copie();
            p.SageFichierMae = _setMae.Text.Trim();
            p.SageFichierGcm = _setGcm.Text.Trim();
            p.SageUtilisateur = _setUtilisateur.Text.Trim();
            if (_motDePasseModifie) p.SageMotDePasse = _setMotDePasse.Text;
            p.SqlServeur = _setSqlServeur.Text.Trim();
            p.SqlBase = _setSqlBase.Text.Trim();
            p.SqlUtilisateur = _setSqlUtilisateur.Text.Trim();
            if (_sqlMotDePasseModifie) p.SqlMotDePasse = _setSqlMotDePasse.Text;
            p.DossierEntree = _setEntree.Text.Trim();
            p.DossierTraite = _setTraite.Text.Trim();
            p.DossierSortie = _setSortie.Text.Trim();
            p.DossierLogs = _setLogs.Text.Trim();
            p.DossierHistorique = _setHistorique.Text.Trim();
            // Automatisation (AutomatisationDesactivee, ExportAutomatique, intervalle, heure) : valeurs conservées
            // telles quelles, plus réglées ici (tâche planifiée à définir dans une étape ultérieure).
            p.NomFichier = _setNomFichier.Text.Trim();
            p.CompteVenteDefaut = _setCompteVente.Text.Trim();
            // Champ vidé = remis à « Vente France » (valeur par défaut).
            p.CategorieComptaVente = string.IsNullOrWhiteSpace(_setCategorie.Text)
                ? Parametres.CategorieComptaVenteParDefaut
                : _setCategorie.Text.Trim();
            p.JoursExportFactures = joursExport;
            p.CorrespondanceCodesTaxe = string.IsNullOrWhiteSpace(_setCodesTaxe.Text) ? null : _setCodesTaxe.Text.Trim();
            // Champ vidé = valeur par défaut (Florence Doré, Flowork, ID FLOWORK).
            p.NomClient = string.IsNullOrWhiteSpace(_setNomClient.Text) ? null : _setNomClient.Text.Trim();
            p.NomErp = string.IsNullOrWhiteSpace(_setNomErp.Text) ? null : _setNomErp.Text.Trim();
            p.InfoLibreIdErp = string.IsNullOrWhiteSpace(_setInfoLibreId.Text) ? null : _setInfoLibreId.Text.Trim();

            string copieIllisible = Parametres.Fichier + ".illisible";
            if (_parametresIllisibles != null && MessageBox.Show(this,
                    "Le fichier des paramètres actuel est illisible. Il sera conservé sous « "
                    + Path.GetFileName(copieIllisible) + " » puis remplacé par ces paramètres. Continuer ?",
                    "Paramètres illisibles", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            try
            {
                if (_parametresIllisibles != null && File.Exists(Parametres.Fichier))
                    File.Copy(Parametres.Fichier, copieIllisible, overwrite: true);
                p.Enregistrer();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Enregistrement impossible : " + ex.Message,
                    "Paramètres", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            _parametresIllisibles = null;
            _parametres = p;
            ImportHistoryStore.Configurer(p.DossierHistorique);
            List<string> manquants = p.Verifier();
            statusLabel.Text = manquants.Count == 0
                ? "Paramètres enregistrés"
                : "Paramètres enregistrés — à compléter : " + string.Join(", ", manquants);
            BeginInvoke(new Action(RebuildUI));
        }

        // ─── Champs et cartes de formulaire ────────────────────────────────────

        /// <summary>
        /// Carte de formulaire : titre + sous-titre, puis les champs sur deux colonnes.
        /// <paramref name="extraBas"/> réserve de la place sous les champs (bouton, case à cocher).
        /// </summary>
        private Card BuildSettingsFormCard(string titre, string sousTitre, List<Control> champs, int extraBas)
        {
            int lignes = (champs.Count + 1) / 2;
            Card card = new Card
            {
                Height = 72 + lignes * SettingsFieldRowHeight + extraBas + 16,
                BackColor = BgWhite,
                BorderColor = BorderLight,
                Radius = 12
            };

            card.Controls.Add(new Label
            {
                Text = titre,
                Font = UiFonts.SemiBold(11F),
                ForeColor = TextDark,
                AutoSize = true,
                Location = new Point(24, 20),
                BackColor = BgWhite
            });
            card.Controls.Add(new Label
            {
                Text = sousTitre,
                Font = new Font("Segoe UI", 9F),
                ForeColor = TextMuted,
                AutoSize = true,
                Location = new Point(24, 42),
                BackColor = BgWhite
            });

            TableLayoutPanel grid = new TableLayoutPanel
            {
                ColumnCount = 2,
                RowCount = lignes,
                BackColor = BgWhite,
                Location = new Point(24, 76),
                Height = lignes * SettingsFieldRowHeight,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            for (int i = 0; i < lignes; i++)
                grid.RowStyles.Add(new RowStyle(SizeType.Absolute, SettingsFieldRowHeight));
            for (int i = 0; i < champs.Count; i++)
            {
                Control champ = champs[i];
                champ.Margin = new Padding(0, 0, i % 2 == 0 ? 20 : 0, 0);
                grid.Controls.Add(champ, i % 2, i / 2);
            }
            card.Controls.Add(grid);
            card.SizeChanged += (s, e) => grid.Width = Math.Max(card.Width - 48, 200);
            return card;
        }

        /// <summary>
        /// Saisie de mot de passe jamais préremplie : le mot de passe enregistré n'est pas déchiffré dans l'interface.
        /// Laissée vide, elle garde le mot de passe enregistré ; une saisie le remplace (une saisie effacée le vide).
        /// </summary>
        private TextBox CreerChampMotDePasse(bool enregistre)
        {
            TextBox champ = MakeSettingsTextBox();
            champ.UseSystemPasswordChar = true;
            if (enregistre) champ.PlaceholderText = "•••••••• (enregistré, inchangé si vide)";
            return champ;
        }

        /// <summary>Champ libellé (+ aide) au-dessus d'une saisie à bordure dessinée, avec bouton « Parcourir… » facultatif.</summary>
        private Control BuildSettingsField(string label, string hint, TextBox input, Action parcourir)
        {
            Panel col = new Panel { Dock = DockStyle.Fill, BackColor = BgWhite };

            Panel saisie = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = BgWhite };
            if (parcourir != null)
            {
                FlatButton btn = new FlatButton
                {
                    Text = "Parcourir…",
                    Fill = Secondary,
                    FillHover = BorderLight,
                    FillDisabled = Secondary,
                    TextColor = TextDark,
                    Size = new Size(104, 38),
                    Radius = 6,
                    Dock = DockStyle.Right
                };
                btn.Clicked += (s, e) => parcourir();
                saisie.Controls.Add(WrapBorderedInput(input));
                saisie.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 8, BackColor = BgWhite });
                saisie.Controls.Add(btn);
            }
            else
            {
                saisie.Controls.Add(WrapBorderedInput(input));
            }

            col.Controls.Add(saisie);
            col.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8, BackColor = BgWhite });
            col.Controls.Add(BuildSettingsFieldLabel(label, hint));
            return col;
        }

        /// <summary>Libellé du champ (en gras, à gauche) et son aide (en petit, à droite).</summary>
        private Panel BuildSettingsFieldLabel(string label, string hint)
        {
            Panel row = new Panel { Dock = DockStyle.Top, Height = 22, BackColor = BgWhite };
            Label lbl = new Label
            {
                Text = label,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = TextDark,
                AutoSize = true,
                Dock = DockStyle.Left,
                BackColor = BgWhite
            };
            Label hintLbl = new Label
            {
                Text = hint,
                Font = new Font("Segoe UI", 7.5F),
                ForeColor = TextMuted,
                AutoSize = true,
                Dock = DockStyle.Right,
                BackColor = BgWhite
            };
            row.Controls.Add(hintLbl);
            row.Controls.Add(lbl);
            return row;
        }

        private TextBox MakeSettingsTextBox() => new TextBox
        {
            BorderStyle = BorderStyle.None,
            Font = new Font("Consolas", 9.5F),
            BackColor = BgWhite,
            ForeColor = TextDark,
            Dock = DockStyle.Fill,
            Margin = new Padding(0)
        };

        /// <summary>Saisie sans bordure dans un cadre arrondi dessiné, souligné en couleur principale quand elle a le focus.</summary>
        private Panel WrapBorderedInput(TextBox tb)
        {
            Panel wrap = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = BgWhite,
                Margin = new Padding(0, 0, 0, 1),
                Padding = new Padding(12, 8, 12, 8)
            };
            wrap.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                // Inset 1px : évite que le trait bas soit clipé par le TableLayoutPanel
                Rectangle r = new Rectangle(1, 1, Math.Max(1, wrap.Width - 3), Math.Max(1, wrap.Height - 3));
                using GraphicsPath path = GraphicsHelper.CreateRoundedPath(r, 6);
                using SolidBrush b = new SolidBrush(BgWhite);
                e.Graphics.FillPath(b, path);
                bool focused = tb.Focused;
                using Pen pen = new Pen(focused ? Primary : BorderLight, focused ? 1.5f : 1f);
                e.Graphics.DrawPath(pen, path);
            };
            tb.GotFocus += (_, _) => wrap.Invalidate();
            tb.LostFocus += (_, _) => wrap.Invalidate();
            wrap.Controls.Add(tb);
            return wrap;
        }

        private void ParcourirDossier(TextBox cible)
        {
            using FolderBrowserDialog dlg = new FolderBrowserDialog
            {
                InitialDirectory = Directory.Exists(cible.Text) ? cible.Text : "",
                UseDescriptionForTitle = true,
                Description = "Choisir un dossier"
            };
            if (dlg.ShowDialog(this) == DialogResult.OK)
                cible.Text = dlg.SelectedPath;
        }

        private void ParcourirFichier(TextBox cible, string filtre)
        {
            using OpenFileDialog dlg = new OpenFileDialog
            {
                Filter = filtre + "|Tous les fichiers (*.*)|*.*",
                InitialDirectory = SafeExecution.Ignore(() => Path.GetDirectoryName(cible.Text), fallback: "", context: "ParcourirFichier") ?? "",
                FileName = SafeExecution.Ignore(() => Path.GetFileName(cible.Text), fallback: "", context: "ParcourirFichier") ?? ""
            };
            if (dlg.ShowDialog(this) == DialogResult.OK)
                cible.Text = dlg.FileName;
        }

        // ─── Reprise de Plastem : carte, Altaïs, thème ─────────────────────────

        private Panel WrapSettingsCard(Control card)
        {
            Panel wrap = new Panel
            {
                Dock = DockStyle.Top,
                Height = card.Height + 20,
                BackColor = BgApp
            };
            card.Dock = DockStyle.Top;
            wrap.Controls.Add(card);
            return wrap;
        }

        private Card BuildAltaisAboutCard()
        {
            Card card = new Card
            {
                Height = 108,
                BackColor = BgWhite,
                BorderColor = BorderLight,
                Radius = 12
            };

            Panel logoHost = new Panel
            {
                Size = new Size(72, 72),
                Location = new Point(24, 18),
                BackColor = BgWhite
            };
            Image logo = ChargerLogoAltais();
            if (logo != null)
            {
                PictureBox pic = new PictureBox
                {
                    Dock = DockStyle.Fill,
                    SizeMode = PictureBoxSizeMode.Zoom,
                    Image = logo,
                    BackColor = BgWhite
                };
                pic.Disposed += (s, e) => logo.Dispose(); // la PictureBox ne libère pas son image
                logoHost.Controls.Add(pic);
            }
            else
            {
                Panel fallback = GraphicsHelper.CreateIconBox("", Secondary, Primary, 72, 22F, BgWhite);
                fallback.Dock = DockStyle.Fill;
                fallback.BackColor = BgWhite;
                logoHost.Controls.Add(fallback);
            }
            card.Controls.Add(logoHost);

            Label editor = new Label
            {
                Text = "Connecteur réalisé par ALTAÏS",
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = TextDark,
                AutoSize = true,
                Location = new Point(112, 22),
                BackColor = BgWhite
            };
            card.Controls.Add(editor);

            LinkLabel help = new LinkLabel
            {
                Text = "Centre d'aide — help.altais.fr",
                Font = new Font("Segoe UI", 9F),
                AutoSize = true,
                Location = new Point(112, 46),
                LinkColor = Primary,
                ActiveLinkColor = PrimaryHover,
                VisitedLinkColor = Primary,
                BackColor = BgWhite,
                Cursor = Cursors.Hand
            };
            help.Links.Add(0, help.Text.Length, "https://help.altais.fr");
            help.LinkClicked += (s, e) =>
            {
                OuvrirUrl(e.Link.LinkData as string ?? "https://help.altais.fr");
                help.LinkVisited = true;
            };
            card.Controls.Add(help);

            LinkLabel phone = new LinkLabel
            {
                Text = "02 38 72 50 50",
                Font = new Font("Segoe UI", 9F),
                AutoSize = true,
                Location = new Point(112, 68),
                LinkColor = TextMuted,
                ActiveLinkColor = Primary,
                VisitedLinkColor = TextMuted,
                BackColor = BgWhite,
                Cursor = Cursors.Hand
            };
            phone.Links.Add(0, phone.Text.Length, "tel:+33238725050");
            phone.LinkClicked += (s, e) => OuvrirUrl(e.Link.LinkData as string ?? "tel:+33238725050");
            card.Controls.Add(phone);

            card.Resize += (s, e) =>
            {
                int right = card.Width - 24;
                foreach (Control c in card.Controls)
                {
                    if (c is LinkLabel ll)
                        ll.MaximumSize = new Size(Math.Max(right - ll.Left, 120), 0);
                }
            };

            return card;
        }

        private static Image ChargerLogoAltais()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string[] chemins =
            {
                Path.Combine(baseDir, "Fichiers", "logo.png"),
                Path.Combine(baseDir, "logo.png"),
                Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "Fichiers", "logo.png"))
            };

            foreach (string chemin in chemins)
            {
                Image img = SafeExecution.Ignore<Image>(() =>
                {
                    if (!File.Exists(chemin)) return null;
                    // Copie en mémoire : Image.FromFile garde logo.png verrouillé tant que l'image existe.
                    using Image fichier = Image.FromFile(chemin);
                    return new Bitmap(fichier);
                }, fallback: null, context: "ChargerLogoAltais");
                if (img != null) return img;
            }
            return null;
        }

        private static void OuvrirUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return;
            SafeExecution.Ignore(
                () => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }),
                context: $"OuvrirUrl:{url}");
        }

        private Card CreateThemeOption(string glyph, string label, string hint, string mode)
        {
            bool selected = _themeMode == mode;
            Card option = new Card
            {
                BackColor = selected ? SelectionBg : BgWhite,
                BorderColor = selected ? Primary : BorderLight,
                Radius = 10,
                Cursor = Cursors.Hand
            };

            Panel iconBox = GraphicsHelper.CreateIconBox(glyph,
                selected ? Primary : Secondary,
                selected ? Color.White : TextDark, 40, 14F, option.BackColor);
            iconBox.Location = new Point(16, 16);
            iconBox.BackColor = option.BackColor;
            option.Controls.Add(iconBox);

            Label lbl = new Label
            {
                Text = label,
                Font = UiFonts.SemiBold(10.5F),
                ForeColor = TextDark,
                AutoSize = true,
                Location = new Point(16, 64),
                BackColor = option.BackColor
            };
            option.Controls.Add(lbl);

            Label hintLbl = new Label
            {
                Text = hint,
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = TextMuted,
                AutoSize = false,
                Location = new Point(16, 86),
                Size = new Size(180, 32),
                BackColor = option.BackColor
            };
            option.Controls.Add(hintLbl);

            EventHandler go = (s, e) => ApplyTheme(mode);
            option.Click += go;
            iconBox.Click += go;
            lbl.Click += go;
            hintLbl.Click += go;

            option.SizeChanged += (s, e) => hintLbl.Width = Math.Max(option.Width - 32, 40);

            return option;
        }
    }
}
