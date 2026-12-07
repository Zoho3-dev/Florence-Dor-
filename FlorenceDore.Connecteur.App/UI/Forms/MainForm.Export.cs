/*
 * ---------------------------------------------------------------------------
 * Fichier : UI/Forms/MainForm.Export.cs (partial)
 * Rôle : Vue « Exports » de la fenêtre principale (Sage → Flowork).
 * Responsabilité : Carte de l'export des factures 6 et 7 (lancement manuel, période Du / Au, dernier export,
 *   icône d'ouverture du dossier d'export) et historique des fichiers
 *   renvoyés à Flowork, retours d'import et exports de factures (ouvrir, redéposer dans le dossier d'export, supprimer).
 * Utilité : Suivre ce qui est renvoyé à Flowork et redéposer un retour si besoin.
 * Interactions : ImportHistoryStore (traitements du moteur), HistoryRowBuilder, Card, FlatButton, DateField,
 *   GraphicsHelper ; champs de saisie réutilisés par MainForm.Settings.
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using FlorenceDore.Connecteur.App.Models;
using FlorenceDore.Connecteur.App.Services;
using FlorenceDore.Connecteur.App.UI;
using FlorenceDore.Connecteur.Commun;
using FlorenceDore.Connecteur.Export;
using FlorenceDore.Connecteur.Historique;

namespace FlorenceDore.Connecteur.App
{
  public partial class MainForm
  {
    private Panel _exportHistoryHost;
    private FlowLayoutPanel _exportHistoryList;
    private Panel _exportHistoryScroll;
    private Panel _exportHistoryHeader;
    private FlowLayoutPanel _exportStack;
    private Image _exportExcelIcon;

    private Panel BuildExportView()
    {
      Panel content = new Panel
      {
        Dock = DockStyle.Fill,
        AutoScroll = true,
        BackColor = BgApp,
        Padding = new Padding(32, 28, 32, 32)
      };

      _exportStack = new FlowLayoutPanel
      {
        Dock = DockStyle.Top,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        BackColor = Color.Transparent,
        Width = 960
      };
      content.Controls.Add(_exportStack);
      content.Resize += (_, _) => LayoutExportStack(content);

      _exportStack.Controls.Add(BuildFacturesCard());
      _exportStack.Controls.Add(ExportGap(32));
      _exportStack.Controls.Add(BuildExportHistoryBlock());

      LayoutExportStack(content);
      RefreshExportHistory();
      return content;
    }

    private void LayoutExportStack(Panel content)
    {
      if (_exportStack == null) return;
      int w = Math.Max(720, content.ClientSize.Width - content.Padding.Horizontal);
      _exportStack.Width = w;
      foreach (Control c in _exportStack.Controls)
        c.Width = w;
    }

    private static Control ExportGap(int h) => new Panel
    {
      Height = h,
      Margin = Padding.Empty,
      BackColor = Color.Transparent
    };

    // ─── Factures (6) et factures comptabilisées (7) ───────────────────────

    private DateField _facturesDu;
    private DateField _facturesAu;
    private Label _facturesInfo;
    private Label _facturesDernier;
    private FlatButton _facturesBouton;

    private Card BuildFacturesCard()
    {
      _facturesBouton = new FlatButton
      {
        Text = "Générer l'export",
        Fill = Primary,
        FillHover = PrimaryHover,
        FillDisabled = PrimaryDisabled,
        TextColor = Color.White,
        Size = new Size(168, 36),
        Radius = 6,
        ArrowRight = true
      };
      _facturesBouton.Clicked += async (_, _) => await RunExportFacturesAsync();

      Panel body = BuildFacturesBody();
      ReinitialiserPeriodeFactures();
      MajCarteFactures();

      return BuildExportCard(
        "", Teal, "Factures et factures comptabilisées",
        "Factures (type 6) et factures comptabilisées (type 7), avoirs compris, avec leur statut de facture électronique.",
        body, _facturesBouton, BuildDossierExportIcon());
    }

    /// <summary>
    /// Corps de la carte des factures, sur toute la largeur :
    ///   Période exportée · date de facture, bornes incluses
    ///   Du [date]  au [date]                                   Dernier export : … (à droite, tronqué si étroit)
    ///   ⓘ Par défaut : les N derniers jours… (tronqué avec info-bulle si étroit)
    /// </summary>
    private Panel BuildFacturesBody()
    {
      Panel body = new Panel { Dock = DockStyle.Fill, BackColor = BgWhite, Padding = new Padding(24, 14, 24, 8) };

      TableLayoutPanel grille = new TableLayoutPanel
      {
        Dock = DockStyle.Fill,
        ColumnCount = 1,
        RowCount = 3,
        BackColor = BgWhite,
        Margin = Padding.Empty,
        Padding = Padding.Empty
      };
      grille.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
      grille.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
      grille.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
      grille.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
      body.Controls.Add(grille);

      // Ligne 1 : libellé + précision discrète
      FlowLayoutPanel libelle = new FlowLayoutPanel
      {
        Dock = DockStyle.Fill,
        WrapContents = false,
        BackColor = BgWhite,
        Margin = Padding.Empty
      };
      libelle.Controls.Add(new Label
      {
        Text = "Période exportée",
        Font = UiFonts.SemiBold(9F),
        ForeColor = TextDark,
        BackColor = BgWhite,
        AutoSize = true,
        Margin = new Padding(0, 2, 6, 0)
      });
      libelle.Controls.Add(new Label
      {
        Text = "·  date de facture, bornes incluses",
        Font = new Font("Segoe UI", 8.5F),
        ForeColor = TextMuted,
        BackColor = BgWhite,
        AutoSize = true,
        Margin = new Padding(0, 3, 0, 0)
      });
      grille.Controls.Add(libelle, 0, 0);

      // Ligne 2 : Du / au à gauche, dernier export à droite
      TableLayoutPanel ligne = new TableLayoutPanel
      {
        Dock = DockStyle.Fill,
        ColumnCount = 2,
        RowCount = 1,
        BackColor = BgWhite,
        Margin = Padding.Empty,
        Padding = Padding.Empty
      };
      ligne.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
      ligne.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

      _facturesDu = MakeExportDatePicker();
      _facturesAu = MakeExportDatePicker();
      FlowLayoutPanel periode = new FlowLayoutPanel
      {
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        WrapContents = false,
        BackColor = BgWhite,
        Margin = new Padding(0, 4, 0, 0),
        Padding = Padding.Empty
      };
      periode.Controls.Add(MakeExportPeriodLabel("Du"));
      periode.Controls.Add(_facturesDu);
      periode.Controls.Add(MakeExportPeriodLabel("au"));
      periode.Controls.Add(_facturesAu);
      ligne.Controls.Add(periode, 0, 0);

      // Dernier export : petite information grise, pas un champ de saisie.
      _facturesDernier = new Label
      {
        Font = new Font("Segoe UI", 8.5F),
        ForeColor = TextMuted,
        BackColor = BgWhite,
        AutoSize = false,
        AutoEllipsis = true,
        TextAlign = ContentAlignment.MiddleRight,
        Dock = DockStyle.Fill,
        Margin = new Padding(16, 4, 0, 0)
      };
      ligne.Controls.Add(_facturesDernier, 1, 0);
      grille.Controls.Add(ligne, 0, 1);

      // Ligne 3 : période par défaut (tronquée avec info-bulle si la fenêtre est étroite)
      _facturesInfo = new Label
      {
        Font = new Font("Segoe UI", 8.5F),
        ForeColor = TextMuted,
        BackColor = BgWhite,
        AutoSize = false,
        AutoEllipsis = true,
        TextAlign = ContentAlignment.MiddleLeft,
        Dock = DockStyle.Fill,
        Margin = Padding.Empty
      };
      grille.Controls.Add(_facturesInfo, 0, 2);
      return body;
    }

    /// <summary>Remet la période sur la valeur par défaut : les N derniers jours jusqu'à aujourd'hui.</summary>
    private void ReinitialiserPeriodeFactures()
    {
      if (_facturesDu == null) return;
      _facturesAu.Value = DateTime.Today;
      _facturesDu.Value = ExportFactures.DebutParDefaut(_parametres);
    }

    /// <summary>Textes d'information de la période et date du dernier export (état de l'export).</summary>
    private void MajCarteFactures()
    {
      if (_facturesDernier == null) return;
      int jours = _parametres.JoursExportFacturesEffectif;
      if (_facturesInfo != null)
        _facturesInfo.Text = $"ⓘ  Par défaut : les {jours} derniers jours, renvoyés en entier à chaque export. " +
                             "L'export automatique utilise toujours cette période.";
      DateTime? dernier = SafeExecution.Ignore(() => ExportFactures.LireEtat(_parametres).DernierExport,
        fallback: null, context: "LireEtatExport");
      _facturesDernier.Text = dernier.HasValue
        ? "Dernier export : " + dernier.Value.ToString("dd/MM/yyyy à HH:mm") + "  ·  " + RelativeTimeFormat.Format(dernier.Value)
        : "Aucun export pour l'instant";
    }

    private DateField MakeExportDatePicker() => new DateField
    {
      FieldBack = BgWhite,
      BorderColor = BorderLight,
      AccentColor = Primary,
      AccentSoft = _dark ? Color.FromArgb(48, 42, 90) : Accent,
      TextColor = TextDark,
      MutedColor = TextMuted,
      Size = new Size(148, 36),
      Margin = new Padding(0, 0, 12, 0)
    };

    private Label MakeExportPeriodLabel(string texte) => new Label
    {
      Text = texte,
      Font = new Font("Segoe UI", 9.5F),
      ForeColor = TextMuted,
      BackColor = BgWhite,
      AutoSize = true,
      Margin = new Padding(0, 9, 10, 0)
    };

    /// <summary>Lance l'export des factures (lecture SQL seule) et dépose le fichier dans le dossier d'export.</summary>
    private async Task RunExportFacturesAsync()
    {
      if (_isImporting)
      {
        MessageBox.Show(this, "Un traitement est déjà en cours.\nVeuillez attendre la fin avant de lancer l'export.",
          "Traitement en cours", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return;
      }

      DateTime du = _facturesDu.Value.Date;
      DateTime au = _facturesAu.Value.Date;
      if (du > au)
      {
        MessageBox.Show(this, "La date de début est postérieure à la date de fin.\nCorrigez la période avant de lancer l'export.",
          "Période exportée", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }

      _isImporting = true;
      SetImportButtonsEnabled(false);
      _facturesBouton.Enabled = false;
      _facturesBouton.Text = "Export en cours…";
      statusLabel.Text = "Export des factures en cours…";
      AppendLog($"Début export des factures ({ExportFactures.LibellePeriode(du, au)})", TextDark);

      EntreeHistorique entree = null;
      string erreurFatale = null;
      try
      {
        var parametres = _parametres.Copie();
        entree = await ExecuteurSage.ExecuterAsync(() =>
          new ExportFactures(parametres, new Journal(parametres.DossierLogs)).Executer(false, du, au));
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
        _facturesBouton.Enabled = true;
        _facturesBouton.Text = "Générer l'export";
      }

      if (entree == null)
      {
        statusLabel.Text = "Export des factures interrompu";
        MessageBox.Show(this, "Export des factures impossible :\n" + erreurFatale,
          "Export des factures", MessageBoxButtons.OK, MessageBoxIcon.Error);
        return;
      }
      bool erreur = entree.Statut == StatutTraitement.Erreur;
      statusLabel.Text = erreur ? "Export des factures interrompu" : "Export des factures terminé";
      AppendLog("Export des factures : " + entree.Message, erreur ? Red : Green);
      MajCarteFactures();
      RefreshExportHistory();
      MessageBox.Show(this,
        entree.Message + (string.IsNullOrEmpty(entree.FichierRetourSortie) ? "" : "\n\nFichier : " + entree.FichierRetourSortie),
        "Export des factures", MessageBoxButtons.OK, erreur ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
    }

    // ─── Carte générique (en-tête / corps / pied avec le bouton) ───────────

    private Card BuildExportCard(string glyph, Color accent, string titre, string sousTitre, Panel body,
                                 FlatButton bouton, Control actionEntete = null)
    {
      // Padding haut = bandeau accent (sinon Dock.Fill le masque, contrairement aux cartes Import)
      const int accentH = 4;
      Card card = new Card
      {
        Height = 276,
        BackColor = BgWhite,
        BorderColor = BorderLight,
        Radius = 12,
        AccentColor = accent,
        AccentStripHeight = accentH,
        Margin = Padding.Empty,
        Padding = new Padding(1, accentH, 1, 1)
      };

      TableLayoutPanel root = new TableLayoutPanel
      {
        Dock = DockStyle.Fill,
        ColumnCount = 1,
        RowCount = 3,
        BackColor = BgWhite,
        Margin = Padding.Empty,
        Padding = Padding.Empty
      };
      root.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
      root.RowStyles.Add(new RowStyle(SizeType.Absolute, 132));
      root.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
      card.Controls.Add(root);

      root.Controls.Add(BuildExportCardHeader(glyph, titre, sousTitre, actionEntete), 0, 0);
      root.Controls.Add(body, 0, 1);
      root.Controls.Add(BuildExportCardFooter(bouton), 0, 2);
      return card;
    }

    private Panel BuildExportCardHeader(string glyph, string titre, string sousTitre, Control action = null)
    {
      Panel header = new Panel { Dock = DockStyle.Fill, BackColor = BgWhite };
      header.Paint += (_, e) =>
      {
        using Pen p = new Pen(BorderLight);
        e.Graphics.DrawLine(p, 0, header.Height - 1, header.Width, header.Height - 1);
      };

      Panel icon = new Panel
      {
        Size = new Size(36, 36),
        Location = new Point(24, 18),
        BackColor = Color.Transparent
      };
      Color iconBg = Accent;
      Color iconFg = _dark ? Color.FromArgb(180, 170, 255) : Color.FromArgb(90, 70, 180);
      icon.Paint += (_, e) =>
      {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        using GraphicsPath path = GraphicsHelper.CreateRoundedPath(new Rectangle(0, 0, 35, 35), 8);
        using SolidBrush b = new SolidBrush(iconBg);
        e.Graphics.FillPath(b, path);
        using Font f = new Font("Segoe MDL2 Assets", 11F);
        using SolidBrush tb = new SolidBrush(iconFg);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        e.Graphics.DrawString(glyph, f, tb, new RectangleF(0, 0, 36, 36), sf);
      };
      header.Controls.Add(icon);

      Label title = new Label
      {
        Text = titre,
        Font = UiFonts.SemiBold(11F),
        ForeColor = TextDark,
        AutoSize = true,
        Location = new Point(72, 14),
        BackColor = BgWhite
      };
      Label sub = new Label
      {
        Text = sousTitre,
        Font = new Font("Segoe UI", 9F),
        ForeColor = TextMuted,
        AutoSize = true,
        Location = new Point(72, 38),
        BackColor = BgWhite
      };
      header.Controls.Add(title);
      header.Controls.Add(sub);
      if (action != null)
      {
        header.Controls.Add(action);
        action.BringToFront();
        header.Resize += (_, _) => action.Location = new Point(header.Width - action.Width - 24, (header.Height - action.Height) / 2);
      }
      return header;
    }

    /// <summary>
    /// Icône « dossier » (coin haut droit d'une carte) : ouvre le dossier d'export, déposé pour Flowork.
    /// L'info-bulle donne le chemin.
    /// </summary>
    private Control BuildDossierExportIcon()
    {
      bool survol = false;
      Panel bouton = new Panel
      {
        Size = new Size(36, 36),
        BackColor = Color.Transparent,
        Cursor = Cursors.Hand,
        AccessibleName = "Ouvrir le dossier d'export"
      };
      bouton.Paint += (_, e) =>
      {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        using GraphicsPath path = GraphicsHelper.CreateRoundedPath(new Rectangle(0, 0, 35, 35), 8);
        using SolidBrush fond = new SolidBrush(survol ? Accent : BgWhite);
        e.Graphics.FillPath(fond, path);
        using Pen bord = new Pen(survol ? Color.FromArgb(90, Primary) : BorderLight);
        e.Graphics.DrawPath(bord, path);
        using Font f = new Font("Segoe MDL2 Assets", 12F);
        using SolidBrush tb = new SolidBrush(Primary);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        e.Graphics.DrawString("", f, tb, new RectangleF(0, 0, 36, 36), sf); // FolderOpen
      };
      // Le dossier ne change qu'en enregistrant les paramètres, ce qui reconstruit l'interface : texte fixé ici.
      ToolTip infoBulle = new ToolTip();
      infoBulle.SetToolTip(bouton, "Ouvrir le dossier d'export (récupéré par Flowork)\n" + (_parametres.DossierSortie ?? ""));
      bouton.Disposed += (_, _) => infoBulle.Dispose();
      bouton.MouseEnter += (_, _) => { survol = true; bouton.Invalidate(); };
      bouton.MouseLeave += (_, _) => { survol = false; bouton.Invalidate(); };
      bouton.Click += (_, _) => OuvrirDossier(_parametres.DossierSortie);
      return bouton;
    }

    private Panel BuildExportFieldLabelRow(string label, string hint, out Label hintLabel)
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
      hintLabel = hintLbl;
      return row;
    }

    private void PaintExportInputBorder(Panel wrap, Func<bool> isFocused)
    {
      wrap.Paint += (_, e) =>
      {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        // Inset 1px : évite que le trait bas soit clipé par le TableLayoutPanel
        Rectangle r = new Rectangle(1, 1, Math.Max(1, wrap.Width - 3), Math.Max(1, wrap.Height - 3));
        using GraphicsPath path = GraphicsHelper.CreateRoundedPath(r, 6);
        using SolidBrush b = new SolidBrush(BgWhite);
        e.Graphics.FillPath(b, path);
        bool focused = isFocused();
        using Pen pen = new Pen(focused ? Primary : BorderLight, focused ? 1.5f : 1f);
        e.Graphics.DrawPath(pen, path);
      };
    }

    /// <summary>Pied de carte : filet de séparation et bouton d'action à droite (puces « Contenu » retirées le 03/12/2026).</summary>
    private Panel BuildExportCardFooter(FlatButton bouton)
    {
      Panel footer = new Panel { Dock = DockStyle.Fill, BackColor = BgWhite };
      footer.Paint += (_, e) =>
      {
        using Pen p = new Pen(BorderLight);
        e.Graphics.DrawLine(p, 0, 0, footer.Width, 0);
      };

      footer.Controls.Add(bouton);
      footer.Resize += (_, _) =>
        bouton.Location = new Point(footer.Width - bouton.Width - 24, 14);
      return footer;
    }

    private TextBox MakeExportTextBox() => new TextBox
    {
      BorderStyle = BorderStyle.None,
      Font = new Font("Consolas", 9.5F),
      BackColor = BgWhite,
      ForeColor = TextDark,
      Dock = DockStyle.Fill,
      Margin = new Padding(0)
    };

    private Panel WrapBorderedInput(TextBox tb)
    {
      Panel wrap = new Panel
      {
        Dock = DockStyle.Fill,
        BackColor = BgWhite,
        Margin = new Padding(0, 0, 0, 1),
        Padding = new Padding(12, 8, 12, 8)
      };
      PaintExportInputBorder(wrap, () => tb.Focused);
      tb.GotFocus += (_, _) => wrap.Invalidate();
      tb.LostFocus += (_, _) => wrap.Invalidate();
      wrap.Controls.Add(tb);
      return wrap;
    }

    // ─── Historique (identique à « Exécutions récentes » des imports) ──────

    private Panel BuildExportHistoryBlock()
    {
      Panel section = new Panel { Height = 420, BackColor = Color.Transparent, Margin = Padding.Empty };

      Label title = new Label
      {
        Text = "Exécutions récentes",
        Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
        ForeColor = TextDark,
        AutoSize = true,
        Location = new Point(0, 0),
        BackColor = Color.Transparent
      };
      Label sub = new Label
      {
        Text = "Fichiers renvoyés à Flowork : retours des imports et exports des factures. Cliquez sur l'icône Excel pour ouvrir le fichier.",
        Font = new Font("Segoe UI", 8.5F),
        ForeColor = TextMuted,
        AutoSize = true,
        Location = new Point(0, 24),
        BackColor = Color.Transparent
      };
      section.Controls.Add(title);
      section.Controls.Add(sub);

      Card listCard = new Card
      {
        Location = new Point(0, 52),
        Height = 360,
        BackColor = BgWhite,
        BorderColor = BorderLight,
        Radius = 12,
        AccentStripHeight = 0,
        Padding = Padding.Empty
      };

      TableLayoutPanel listLayout = new TableLayoutPanel
      {
        Dock = DockStyle.Fill,
        ColumnCount = 1,
        RowCount = 2,
        BackColor = BgWhite,
        Margin = Padding.Empty,
        Padding = Padding.Empty
      };
      listLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
      listLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
      listCard.Controls.Add(listLayout);

      Panel headerHost = new Panel
      {
        Dock = DockStyle.Fill,
        BackColor = _dark ? Secondary : Color.FromArgb(248, 249, 251)
      };
      _exportHistoryHeader = HistoryRowBuilder.BuildTableHeader(
        CreateHistoryRowTheme(),
        actionHeader: "DÉPOSER",
        primaryHeader: "EXPORT",
        trailingHeader: "EXCEL");
      _exportHistoryHeader.Height = 38;
      headerHost.Controls.Add(_exportHistoryHeader);
      listLayout.Controls.Add(headerHost, 0, 0);

      _exportHistoryScroll = new Panel
      {
        Dock = DockStyle.Fill,
        AutoScroll = true,
        BackColor = BgWhite
      };
      _exportHistoryList = new FlowLayoutPanel
      {
        Dock = DockStyle.Top,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        BackColor = BgWhite,
        Padding = Padding.Empty,
        Margin = Padding.Empty
      };
      _exportHistoryScroll.Controls.Add(_exportHistoryList);
      _exportHistoryScroll.Resize += (_, _) =>
      {
        SyncExportHistoryListWidth();
        SyncExportHistoryHeaderWidth();
      };
      listLayout.Controls.Add(_exportHistoryScroll, 0, 1);

      _exportHistoryHost = listCard;
      section.Controls.Add(listCard);
      section.Resize += (_, _) => listCard.Width = section.Width;
      return section;
    }

    private void SyncExportHistoryListWidth()
    {
      if (_exportHistoryList == null || _exportHistoryScroll == null) return;
      int w = Math.Max(_exportHistoryScroll.ClientSize.Width, 200);
      _exportHistoryList.Width = w;
      foreach (Control c in _exportHistoryList.Controls)
        c.Width = w;
    }

    private void SyncExportHistoryHeaderWidth()
    {
      if (_exportHistoryHeader == null || _exportHistoryScroll == null) return;
      int w = Math.Max(_exportHistoryScroll.ClientSize.Width, 200);
      _exportHistoryHeader.SetBounds(0, 0, w, 38);
      _exportHistoryHeader.Invalidate();
    }

    /// <summary>
    /// Fichiers renvoyés à Flowork : retours des imports réels (les simulations ne sont pas renvoyées) et exports
    /// des factures, les plus récents d'abord.
    /// </summary>
    private List<EntreeHistorique> LoadRetours()
    {
      return SafeExecution.Ignore(() =>
        ImportHistoryStore.LoadAll().Concat(ImportHistoryStore.LoadExports())
          .Select(r => ImportHistoryStore.Get(r.Id))
          .Where(e => e != null && !string.IsNullOrEmpty(e.FichierRetour) && e.Mode != ModeTraitement.Simulation)
          .OrderByDescending(e => e.Fin > e.Debut ? e.Fin : e.Debut)
          .ToList(),
        fallback: new List<EntreeHistorique>(), context: "LoadRetours");
    }

    private void RefreshExportHistory()
    {
      if (_exportHistoryList == null) return;

      List<EntreeHistorique> list = LoadRetours();

      _exportHistoryList.SuspendLayout();
      ViderControles(_exportHistoryList);

      if (list.Count == 0)
      {
        Panel emptyWrap = new Panel { Height = 160, BackColor = BgWhite };
        emptyWrap.Paint += (_, e) =>
        {
          e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
          Rectangle r = emptyWrap.ClientRectangle;
          r.Inflate(-24, -16);
          using Pen pen = new Pen(BorderLight, 1) { DashStyle = DashStyle.Dash };
          using GraphicsPath path = GraphicsHelper.CreateRoundedPath(r, 12);
          e.Graphics.DrawPath(pen, path);
        };
        Label empty = new Label
        {
          Text = "Aucun fichier retour enregistré\nLancez un import pour produire le premier retour Flowork.",
          Font = new Font("Segoe UI", 9.5F),
          ForeColor = TextMuted,
          AutoSize = false,
          Size = new Size(440, 48),
          TextAlign = ContentAlignment.MiddleCenter,
          BackColor = BgWhite
        };
        emptyWrap.Resize += (_, _) => empty.Location = new Point((emptyWrap.Width - empty.Width) / 2, 56);
        emptyWrap.Controls.Add(empty);
        emptyWrap.Width = Math.Max(_exportHistoryScroll?.ClientSize.Width ?? 400, 200);
        _exportHistoryList.Controls.Add(emptyWrap);
        _exportHistoryList.ResumeLayout();
        SyncExportHistoryListWidth();
        SyncExportHistoryHeaderWidth();
        return;
      }

      HistoryRowTheme rowTheme = CreateHistoryRowTheme();
      HistoryRowActions actions = new HistoryRowActions
      {
        OpenDetail = OpenRetour,
        Export = RedeposerRetour,
        Delete = DeleteHistoryRecord,
        OpenDetailOnRowClick = false,
        ActionGlyph = "\uE898", // Upload (flèche vers une barre) : redéposer le fichier
        ActionHeader = "DÉPOSER",
        TrailingHeader = "EXCEL",
        TrailingImage = GetExportAssetIcon("excel.png", ref _exportExcelIcon)
      };

      foreach (EntreeHistorique entree in list)
      {
        ImportRecord rec = ToRetourRecord(entree);
        Panel row = HistoryRowBuilder.Create(rec, rowTheme, actions, false);
        row.Margin = Padding.Empty;
        _exportHistoryList.Controls.Add(row);
      }

      _exportHistoryList.ResumeLayout();
      SyncExportHistoryListWidth();
      SyncExportHistoryHeaderWidth();
    }

    private static string NomRetour(EntreeHistorique e) =>
      Path.GetFileName(string.IsNullOrEmpty(e.FichierRetourSortie) ? e.FichierRetour : e.FichierRetourSortie);

    private static ImportRecord ToRetourRecord(EntreeHistorique entree)
    {
      ImportRecord rec = ImportHistoryStore.ToRecord(entree);
      rec.Import = entree.Flux == "Export" ? (entree.Libelle ?? "Export") : ImportKindResolver.LibelleExportRetour;
      rec.Fichier = NomRetour(entree) + (entree.Mode == ModeTraitement.Auto ? "  ·  automatique" : "");
      return rec;
    }

    /// <summary>Ouvre la copie archivée du fichier retour (toujours présente, même si Flowork a déjà récupéré celle de Sortie).</summary>
    private void OpenRetour(ImportRecord rec)
    {
      EntreeHistorique entree = ImportHistoryStore.Get(rec.Id);
      string chemin = entree?.FichierRetour;
      if (string.IsNullOrEmpty(chemin) || !File.Exists(chemin))
      {
        MessageBox.Show(this, "Fichier introuvable.", "Fichier retour", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }
      try
      {
        Process.Start(new ProcessStartInfo(chemin) { UseShellExecute = true });
      }
      catch (Exception ex)
      {
        MessageBox.Show(this, ex.Message, "Fichier retour", MessageBoxButtons.OK, MessageBoxIcon.Error);
      }
    }

    /// <summary>Recopie le fichier retour archivé dans le dossier d'export, pour que Flowork le récupère à nouveau.</summary>
    private void RedeposerRetour(ImportRecord rec)
    {
      EntreeHistorique entree = ImportHistoryStore.Get(rec.Id);
      string source = entree?.FichierRetour;
      if (string.IsNullOrEmpty(source) || !File.Exists(source))
      {
        MessageBox.Show(this, "Fichier introuvable.", "Fichier retour", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }

      string cible = Path.Combine(_parametres.DossierSortie ?? "", Path.GetFileName(source));
      DialogResult confirm = MessageBox.Show(
        this,
        $"Redéposer ce fichier retour dans le dossier d'export ?\n\n{Path.GetFileName(source)}\n→ {_parametres.DossierSortie}" +
        (File.Exists(cible) ? "\n\nUn fichier du même nom s'y trouve déjà et sera remplacé." : ""),
        "Redéposer dans le dossier d'export",
        MessageBoxButtons.YesNo,
        MessageBoxIcon.Question,
        MessageBoxDefaultButton.Button2);
      if (confirm != DialogResult.Yes)
        return;

      try
      {
        Directory.CreateDirectory(_parametres.DossierSortie);
        File.Copy(source, cible, true);
        statusLabel.Text = $"Fichier retour redéposé : {Path.GetFileName(cible)}";
        AppendLog($"Fichier retour redéposé dans {_parametres.DossierSortie}.", Green);
      }
      catch (Exception ex)
      {
        MessageBox.Show(this, ex.Message, "Fichier retour", MessageBoxButtons.OK, MessageBoxIcon.Error);
      }
    }

    private void OuvrirDossier(string dossier)
    {
      if (string.IsNullOrWhiteSpace(dossier) || !Directory.Exists(dossier))
      {
        MessageBox.Show(this, $"Dossier introuvable :\n{dossier}", "Dossier",
          MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }
      SafeExecution.Ignore(
        () => Process.Start(new ProcessStartInfo(dossier) { UseShellExecute = true }),
        context: "OuvrirDossier");
    }

    /// <summary>Charge une icône depuis UI/Assets (excel.png).</summary>
    private Image GetExportAssetIcon(string fileName, ref Image cache)
    {
      if (cache != null)
        return cache;

      string[] candidates =
      {
        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "UI", "Assets", fileName),
        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", fileName),
        Path.Combine(Application.StartupPath, "UI", "Assets", fileName),
        Path.Combine(Directory.GetCurrentDirectory(), "UI", "Assets", fileName)
      };

      foreach (string path in candidates)
      {
        if (!File.Exists(path))
          continue;
        try
        {
          cache = Image.FromFile(path);
          return cache;
        }
        catch { /* essai suivant */ }
      }

      return null;
    }
  }
}
