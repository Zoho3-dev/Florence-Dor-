/*
 * ---------------------------------------------------------------------------
 * Fichier : UI/Forms/MainForm.Export.cs (partial)
 * Rôle : Vue « Exports » de la fenêtre principale (Sage → Flowork).
 * Responsabilité : Carte du fichier de retour (généré par chaque import), carte de l'export
 *   des factures 6 et 7 (lancement manuel, période réexportée, dernier export) et historique des fichiers
 *   renvoyés à Flowork, retours d'import et exports de factures (ouvrir, redéposer dans le dossier d'export, supprimer).
 * Utilité : Suivre ce qui est renvoyé à Flowork et redéposer un retour si besoin.
 * Interactions : ImportHistoryStore (traitements du moteur), HistoryRowBuilder, Card, FlatButton,
 *   GraphicsHelper ; champs et puces réutilisés par MainForm.Settings.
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
    private TextBox _retourDossier;
    private TextBox _retourDernier;
    private Label _retourDernierHint;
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

      _exportStack.Controls.Add(BuildRetourCard());
      _exportStack.Controls.Add(ExportGap(24));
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

    // ─── Fichier de retour ──────────────────────────────────────────────────

    private Card BuildRetourCard()
    {
      FlatButton ouvrir = new FlatButton
      {
        Text = "Ouvrir le dossier d'export",
        Fill = Primary,
        FillHover = PrimaryHover,
        FillDisabled = PrimaryDisabled,
        TextColor = Color.White,
        Size = new Size(212, 36),
        Radius = 6,
        ArrowRight = true
      };
      ouvrir.Clicked += (_, _) => OuvrirDossier(_parametres.DossierSortie);

      _retourDossier = MakeExportTextBox();
      _retourDossier.ReadOnly = true;
      _retourDernier = MakeExportTextBox();
      _retourDernier.ReadOnly = true;

      Panel body = BuildExportTwoColumns(
        "Dossier d'export", "Récupéré par Flowork.", WrapBorderedInput(_retourDossier),
        "Dernier fichier retour", "", WrapBorderedInput(_retourDernier), out _retourDernierHint);

      return BuildExportCard(
        "", Primary, "Fichier de retour Flowork",
        "Le fichier importé, complété de la date de mise à jour Sage et d'une remarque par ligne. Généré à chaque import.",
        body,
        "Contenu :", new[] { "STATUT", "REMARQUE", "CT_DateMAJ" }, false,
        ouvrir);
    }

    // ─── Factures (6) et factures comptabilisées (7) ───────────────────────

    private TextBox _facturesPeriode;
    private TextBox _facturesDernier;
    private Label _facturesDernierHint;
    private CheckBox _facturesTout;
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

      _facturesPeriode = MakeExportTextBox();
      _facturesPeriode.ReadOnly = true;
      _facturesDernier = MakeExportTextBox();
      _facturesDernier.ReadOnly = true;

      Panel body = BuildExportTwoColumns(
        "Période exportée", "Renvoyée en entier à chaque export.", WrapBorderedInput(_facturesPeriode),
        "Dernier export des factures", "", WrapBorderedInput(_facturesDernier), out _facturesDernierHint);

      // Par défaut, toutes les factures 6 et 7 de la période (90 jours) partent, déjà envoyées ou non.
      _facturesTout = new CheckBox
      {
        Text = $"Exporter toutes les factures, sans limite de {_parametres.JoursExportFacturesEffectif} jours",
        Font = new Font("Segoe UI", 8.5F),
        ForeColor = TextMuted,
        BackColor = BgWhite,
        Dock = DockStyle.Bottom,
        Height = 22,
        Cursor = Cursors.Hand
      };
      body.Padding = new Padding(24, 14, 24, 8);
      body.Controls.Add(_facturesTout);
      MajCarteFactures();

      return BuildExportCard(
        "", Teal, "Factures et factures comptabilisées",
        "Factures (type 6) et factures comptabilisées (type 7), avoirs compris, avec leur statut de facture électronique.",
        body,
        "Contenu :", new[] { "DO_Type 6 et 7", "DO_EStatut", "DO_MontantRegle" }, false,
        _facturesBouton);
    }

    /// <summary>Période exportée (paramètre, 90 jours par défaut) et date du dernier export (état de l'export).</summary>
    private void MajCarteFactures()
    {
      if (_facturesPeriode == null) return;
      _facturesPeriode.Text = $"{_parametres.JoursExportFacturesEffectif} derniers jours (date de facture)";
      if (_facturesTout != null)
        _facturesTout.Text = $"Exporter toutes les factures, sans limite de {_parametres.JoursExportFacturesEffectif} jours";
      DateTime? dernier = SafeExecution.Ignore(() => ExportFactures.LireEtat(_parametres).DernierExport,
        fallback: null, context: "LireEtatExport");
      _facturesDernier.Text = dernier.HasValue ? dernier.Value.ToString("dd/MM/yyyy HH:mm") : "Aucun export pour l'instant";
      if (_facturesDernierHint != null)
        _facturesDernierHint.Text = dernier.HasValue ? RelativeTimeFormat.Format(dernier.Value) : "";
    }

    /// <summary>Lance l'export des factures (lecture SQL seule) et dépose le fichier dans le dossier d'export.</summary>
    private async Task RunExportFacturesAsync()
    {
      if (_isImporting)
      {
        MessageBox.Show(this, "Un traitement est déjà en cours.\nVeuillez attendre la fin avant de lancer l'export.",
          "Traitement en cours", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return;
      }

      bool tout = _facturesTout != null && _facturesTout.Checked;
      _isImporting = true;
      SetImportButtonsEnabled(false);
      _facturesBouton.Enabled = false;
      _facturesBouton.Text = "Export en cours…";
      statusLabel.Text = "Export des factures en cours…";
      AppendLog("Début export des factures" + (tout ? " (toutes dates)" : $" ({_parametres.JoursExportFacturesEffectif} derniers jours)"), TextDark);

      EntreeHistorique entree = null;
      try
      {
        var parametres = _parametres.Copie();
        entree = await ExecuteurSage.ExecuterAsync(() =>
          new ExportFactures(parametres, new Journal(parametres.DossierLogs)).Executer(false, tout));
      }
      catch (Exception ex)
      {
        AppendLog($"Erreur fatale : {ex.Message}", Red);
      }
      finally
      {
        _isImporting = false;
        SetImportButtonsEnabled(true);
        _facturesBouton.Enabled = true;
        _facturesBouton.Text = "Générer l'export";
        if (_facturesTout != null) _facturesTout.Checked = false;
      }

      if (entree == null) return;
      bool erreur = entree.Statut == StatutTraitement.Erreur;
      statusLabel.Text = erreur ? "Export des factures interrompu" : "Export des factures terminé";
      AppendLog("Export des factures : " + entree.Message, erreur ? Red : Green);
      MajCarteFactures();
      RefreshExportHistory();
      MessageBox.Show(this,
        entree.Message + (string.IsNullOrEmpty(entree.FichierRetourSortie) ? "" : "\n\nFichier : " + entree.FichierRetourSortie),
        "Export des factures", MessageBoxButtons.OK, erreur ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
    }

    // ─── Carte générique (en-tête / corps / pied à puces) ──────────────────

    private Card BuildExportCard(string glyph, Color accent, string titre, string sousTitre, Panel body,
                                 string libellePuces, string[] puces, bool pucesAttenuees, FlatButton bouton)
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

      root.Controls.Add(BuildExportCardHeader(glyph, titre, sousTitre), 0, 0);
      root.Controls.Add(body, 0, 1);
      root.Controls.Add(BuildExportCardFooter(libellePuces, puces, pucesAttenuees, bouton), 0, 2);
      return card;
    }

    private Panel BuildExportCardHeader(string glyph, string titre, string sousTitre)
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
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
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
      return header;
    }

    /// <summary>Corps à deux colonnes (45 % / 55 %), chacune : libellé + aide, puis champ.</summary>
    private Panel BuildExportTwoColumns(string label1, string hint1, Control input1,
                                        string label2, string hint2, Control input2, out Label hint2Label)
    {
      Panel body = new Panel { Dock = DockStyle.Fill, BackColor = BgWhite, Padding = new Padding(24, 20, 24, 16) };

      TableLayoutPanel grid = new TableLayoutPanel
      {
        Dock = DockStyle.Fill,
        ColumnCount = 2,
        RowCount = 1,
        BackColor = BgWhite,
        Margin = Padding.Empty
      };
      grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
      grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));

      Panel col1 = new Panel { Dock = DockStyle.Fill, BackColor = BgWhite, Padding = new Padding(0, 0, 20, 0) };
      Panel wrap1 = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = BgWhite };
      input1.Dock = DockStyle.Fill;
      wrap1.Controls.Add(input1);
      col1.Controls.Add(wrap1);
      col1.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8, BackColor = BgWhite });
      col1.Controls.Add(BuildExportFieldLabelRow(label1, hint1, out _));

      Panel col2 = new Panel { Dock = DockStyle.Fill, BackColor = BgWhite, Padding = Padding.Empty };
      Panel wrap2 = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = BgWhite };
      input2.Dock = DockStyle.Fill;
      wrap2.Controls.Add(input2);
      col2.Controls.Add(wrap2);
      col2.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8, BackColor = BgWhite });
      col2.Controls.Add(BuildExportFieldLabelRow(label2, hint2, out hint2Label));

      grid.Controls.Add(col1, 0, 0);
      grid.Controls.Add(col2, 1, 0);
      body.Controls.Add(grid);
      return body;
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

    private Panel BuildExportCardFooter(string libelle, string[] puces, bool attenuees, FlatButton bouton)
    {
      Panel footer = new Panel { Dock = DockStyle.Fill, BackColor = BgWhite };
      footer.Paint += (_, e) =>
      {
        using Pen p = new Pen(BorderLight);
        e.Graphics.DrawLine(p, 0, 0, footer.Width, 0);
      };

      Label sel = new Label
      {
        Text = libelle,
        Font = new Font("Segoe UI", 8F, FontStyle.Bold),
        ForeColor = TextDark,
        AutoSize = true,
        Location = new Point(24, 22),
        BackColor = Color.Transparent
      };
      footer.Controls.Add(sel);

      int x = 98;
      foreach (string puce in puces)
      {
        Label chip = MakeExportChip(puce, attenuees);
        chip.Width = Math.Max(72, TextRenderer.MeasureText(puce, chip.Font).Width + 24);
        chip.Location = new Point(x, 18);
        footer.Controls.Add(chip);
        x += chip.Width + 6;
      }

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

    private Label MakeExportChip(string text, bool muted)
    {
      // rounded-full border px-2 py-0.5 text-[11px]
      Label chip = new Label
      {
        AutoSize = false,
        Font = new Font("Segoe UI", 7.5F, FontStyle.Bold),
        Padding = new Padding(0),
        Margin = new Padding(0, 0, 6, 0),
        Text = text,
        TextAlign = ContentAlignment.MiddleCenter,
        Size = new Size(110, 24)
      };
      ApplyChipStyle(chip, muted);
      chip.Paint += (_, e) =>
      {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        Rectangle r = new Rectangle(0, 0, chip.Width - 1, chip.Height - 1);
        using GraphicsPath path = GraphicsHelper.CreateRoundedPath(r, chip.Height / 2);
        using SolidBrush fill = new SolidBrush(chip.BackColor);
        e.Graphics.FillPath(fill, path);
        using Pen pen = new Pen(chip.Tag is true ? BorderLight : Color.FromArgb(50, Primary));
        e.Graphics.DrawPath(pen, path);
        TextRenderer.DrawText(e.Graphics, chip.Text, chip.Font, r, chip.ForeColor,
          TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
      };
      return chip;
    }

    private void ApplyChipStyle(Label chip, bool muted)
    {
      chip.Tag = muted;
      chip.ForeColor = muted ? TextMuted : Primary;
      chip.BackColor = muted
        ? BgWhite
        : (_dark ? Color.FromArgb(48, 42, 90) : Accent);
      chip.Invalidate();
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
        Text = "Fichiers de retour produits par les imports. Cliquez sur l'icône Excel pour ouvrir le fichier.",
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

      if (_retourDossier != null) _retourDossier.Text = _parametres.DossierSortie ?? "";
      if (_retourDernier != null)
      {
        EntreeHistorique dernier = list.FirstOrDefault();
        _retourDernier.Text = dernier == null ? "Aucun fichier retour pour l'instant" : NomRetour(dernier);
        if (_retourDernierHint != null)
          _retourDernierHint.Text = dernier == null ? "" : RelativeTimeFormat.Format(dernier.Fin);
      }

      _exportHistoryList.SuspendLayout();
      _exportHistoryList.Controls.Clear();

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
        ActionGlyph = "",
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
