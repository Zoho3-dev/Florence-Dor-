/*
 * ConfirmImportForm.cs — Popup de confirmation d'import, centrée et fixe.
 * Overlay collé à la fenêtre (indépendant du scroll) ; fond = capture légère de l'app.
 */
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using FlorenceDore.Connecteur.App.Services;

namespace FlorenceDore.Connecteur.App.UI
{
  /// <summary>Demande confirmation avant de lancer l'import d'un fichier Excel.</summary>
  internal sealed class ConfirmImportForm : Form
  {
    private const int CardRadius = 14;
    private const int ButtonRadius = 8;
    private const int CardWidth = 460;
    private const int CardHeight = 240;

    private readonly bool _dark;
    private readonly Color _bg;
    private readonly Color _bgCard;
    private readonly Color _text;
    private readonly Color _textMuted;
    private readonly Color _border;
    private readonly Color _primary;
    private readonly Color _primaryHover;
    private Panel _card;
    private Bitmap _backdropSnapshot;

    public ConfirmImportForm(
      Form owner,
      string filePath,
      bool dark,
      Color bg,
      Color bgCard,
      Color text,
      Color textMuted,
      Color border,
      Color primary,
      Color primaryHover)
    {
      string fileName = string.IsNullOrWhiteSpace(filePath)
        ? "fichier Excel"
        : Path.GetFileName(filePath);

      _dark = dark;
      _bg = bg;
      _bgCard = bgCard;
      _text = text;
      _textMuted = textMuted;
      _border = border;
      _primary = primary;
      _primaryHover = primaryHover;

      Owner = owner;
      Text = "Confirmation de l'import";
      FormBorderStyle = FormBorderStyle.None;
      ShowInTaskbar = false;
      StartPosition = FormStartPosition.Manual;
      MinimizeBox = false;
      MaximizeBox = false;
      KeyPreview = true;
      DoubleBuffered = true;
      SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);

      // Overlay fixe = zone cliente de l'app (ne suit pas le scroll du contenu)
      Rectangle ownerRect = owner.RectangleToScreen(owner.ClientRectangle);
      Bounds = ownerRect;
      BackColor = _bg;

      KeyDown += (_, e) =>
      {
        if (e.KeyCode == Keys.Escape)
        {
          DialogResult = DialogResult.Cancel;
          Close();
        }
      };

      _backdropSnapshot = SafeExecution.Ignore(() =>
      {
        owner.Update();
        using Bitmap raw = BitmapBlur.Capture(owner);
        return BitmapBlur.BlurLight(raw);
      }, fallback: null, context: "ConfirmImportForm.BackdropCapture");

      Panel backdrop = new Panel { Dock = DockStyle.Fill, BackColor = _bg };
      backdrop.Paint += PaintBackdrop;
      backdrop.Click += (_, _) =>
      {
        DialogResult = DialogResult.Cancel;
        Close();
      };
      Controls.Add(backdrop);

      _card = BuildCard(fileName);
      backdrop.Controls.Add(_card);
      backdrop.Resize += (_, _) => CenterCard();
      CenterCard();

      FormClosed += (_, _) =>
      {
        _backdropSnapshot?.Dispose();
        _backdropSnapshot = null;
      };
    }

    private void PaintBackdrop(object sender, PaintEventArgs e)
    {
      Rectangle r = ((Control)sender).ClientRectangle;
      Graphics g = e.Graphics;
      g.InterpolationMode = InterpolationMode.HighQualityBilinear;

      if (_backdropSnapshot != null)
        g.DrawImage(_backdropSnapshot, r);
      else
        g.Clear(_bg);

      Color dim = _dark ? Color.FromArgb(51, 0, 0, 0) : Color.FromArgb(51, 56, 66, 86);
      using SolidBrush brush = new SolidBrush(dim);
      g.FillRectangle(brush, r);
    }

    private void CenterCard()
    {
      if (_card?.Parent == null) return;
      Control host = _card.Parent;
      _card.Location = new Point(
        Math.Max(16, (host.Width - _card.Width) / 2),
        Math.Max(16, (host.Height - _card.Height) / 2));
    }

    private Panel BuildCard(string fileName)
    {
      Panel card = new Panel
      {
        Size = new Size(CardWidth, CardHeight),
        BackColor = _bg,
        Cursor = Cursors.Default
      };
      card.Click += (_, _) => { };
      card.Paint += PaintCard;
      card.HandleCreated += (_, _) => ApplyRoundedRegion(card, CardRadius);
      card.Resize += (_, _) => ApplyRoundedRegion(card, CardRadius);

      Label heading = new Label
      {
        Text = "Confirmation de l'import",
        Font = new Font("Segoe UI", 12F, FontStyle.Bold),
        ForeColor = _text,
        AutoSize = false,
        Location = new Point(28, 24),
        Size = new Size(CardWidth - 56, 28),
        BackColor = _bg
      };
      card.Controls.Add(heading);

      Label message = new Label
      {
        Text =
          "Vous êtes sur le point d'importer le fichier Excel correspondant.\n\n" +
          $"Fichier : {fileName}\n\n" +
          "Confirmez-vous cet import ?",
        Font = new Font("Segoe UI", 9.5F),
        ForeColor = _textMuted,
        AutoSize = false,
        Location = new Point(28, 60),
        Size = new Size(CardWidth - 56, 100),
        BackColor = _bg
      };
      card.Controls.Add(message);

      Panel footer = new Panel
      {
        Location = new Point(0, CardHeight - 68),
        Size = new Size(CardWidth, 68),
        BackColor = _bgCard
      };
      footer.Paint += (_, e) =>
      {
        using Pen pen = new Pen(_border, 1);
        e.Graphics.DrawLine(pen, 24, 0, footer.Width - 24, 0);
      };
      card.Controls.Add(footer);

      Panel cancel = CreateCancelButton();
      FlatButton confirm = new FlatButton
      {
        Text = "Importer",
        Size = new Size(120, 36),
        Fill = _primary,
        FillHover = _primaryHover,
        FillDisabled = Color.FromArgb(180, 170, 220),
        TextColor = Color.White,
        Radius = 8,
        ArrowRight = true,
        TabIndex = 0
      };
      confirm.Clicked += (_, _) =>
      {
        DialogResult = DialogResult.OK;
        Close();
      };

      footer.Controls.Add(cancel);
      footer.Controls.Add(confirm);
      footer.Resize += (_, _) =>
      {
        confirm.Location = new Point(footer.Width - 28 - confirm.Width, 16);
        cancel.Location = new Point(confirm.Left - 12 - cancel.Width, 16);
      };
      confirm.Location = new Point(footer.Width - 28 - confirm.Width, 16);
      cancel.Location = new Point(confirm.Left - 12 - cancel.Width, 16);

      return card;
    }

    private void PaintCard(object sender, PaintEventArgs e)
    {
      Panel card = (Panel)sender;
      e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
      Rectangle bounds = card.ClientRectangle;
      int radius = ClampRadius(bounds, CardRadius);
      using GraphicsPath path = GraphicsHelper.CreateRoundedPath(bounds, radius);
      using SolidBrush fill = new SolidBrush(_bg);
      e.Graphics.FillPath(fill, path);
    }

    private Panel CreateCancelButton()
    {
      Panel cancel = new Panel
      {
        Size = new Size(110, 36),
        Cursor = Cursors.Hand,
        BackColor = Color.Transparent,
        TabIndex = 1
      };

      bool hover = false;
      cancel.Paint += (_, e) =>
      {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle r = cancel.ClientRectangle;
        int radius = ClampRadius(r, ButtonRadius);
        using GraphicsPath path = GraphicsHelper.CreateRoundedPath(r, radius);
        Color fill = hover
          ? Color.FromArgb(Math.Min(255, _bg.R + 10), Math.Min(255, _bg.G + 10), Math.Min(255, _bg.B + 10))
          : _bg;
        using SolidBrush brush = new SolidBrush(fill);
        e.Graphics.FillPath(brush, path);
        using Pen pen = new Pen(_border, 1);
        e.Graphics.DrawPath(pen, path);
        using Font font = new Font("Segoe UI", 9F);
        using SolidBrush textBrush = new SolidBrush(_text);
        StringFormat sf = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        e.Graphics.DrawString("Annuler", font, textBrush, r, sf);
      };
      cancel.MouseEnter += (_, _) => { hover = true; cancel.Invalidate(); };
      cancel.MouseLeave += (_, _) => { hover = false; cancel.Invalidate(); };
      cancel.Click += (_, _) =>
      {
        DialogResult = DialogResult.Cancel;
        Close();
      };
      return cancel;
    }

    private static void ApplyRoundedRegion(Control control, int radius)
    {
      if (!control.IsHandleCreated || control.Width <= 0 || control.Height <= 0)
        return;
      int r = ClampRadius(control.ClientRectangle, radius);
      using GraphicsPath path = GraphicsHelper.CreateRoundedPath(control.ClientRectangle, r);
      Region old = control.Region;
      control.Region = new Region(path);
      old?.Dispose();
    }

    private static int ClampRadius(Rectangle bounds, int radius)
    {
      int max = Math.Max(1, Math.Min(bounds.Width, bounds.Height) / 2);
      return Math.Clamp(radius, 1, max);
    }
  }
}
