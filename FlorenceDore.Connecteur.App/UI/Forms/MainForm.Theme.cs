/*
 * ---------------------------------------------------------------------------
 * Fichier : UI/Forms/MainForm.Theme.cs (partial)
 * Rôle : Gestion du thème clair / sombre / système et reconstruction de l'UI.
 * Responsabilité : Charger et sauvegarder le mode, résoudre le thème effectif,
 *   appliquer la palette AppPalette aux champs couleur de MainForm.
 * Utilité : Permet à l'utilisateur de personnaliser l'apparence sans redémarrer l'app.
 * Interactions : AppPalette, SafeExecution, registre Windows (thème système),
 *   fichier ui-theme.txt, MainForm.BuildUI via RebuildUI.
 * ---------------------------------------------------------------------------
 */
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;
using FlorenceDore.Connecteur.App.Services;
using FlorenceDore.Connecteur.App.UI;
using FlorenceDore.Connecteur.Config;

namespace FlorenceDore.Connecteur.App
{
    public partial class MainForm
    {
        /// <summary>Applique la palette claire ou sombre selon l'état <see cref="_dark"/>.</summary>
        private void ApplyPalette()
        {
            ApplyPaletteColors(AppPalette.For(_dark));
        }

        /// <summary>Copie les couleurs de la palette vers les champs de MainForm.</summary>
        private void ApplyPaletteColors(AppPalette palette)
        {
            SidebarBg = palette.SidebarBg;
            SidebarHover = palette.SidebarHover;
            SidebarBorder = palette.SidebarBorder;
            SidebarTextDim = palette.SidebarTextDim;
            SidebarAccent = palette.SidebarAccent;
            SidebarAccentFg = palette.SidebarAccentFg;
            Primary = palette.Primary;
            PrimaryHover = palette.PrimaryHover;
            PrimaryDisabled = palette.PrimaryDisabled;
            Brand = palette.Brand;
            Accent = palette.Accent;
            Indigo = palette.Indigo;
            Teal = palette.Teal;
            BgApp = palette.BgApp;
            BgWhite = palette.BgWhite;
            BorderLight = palette.BorderLight;
            TextDark = palette.TextDark;
            TextMuted = palette.TextMuted;
            Secondary = palette.Secondary;
            Green = palette.Green;
            GreenBg = palette.GreenBg;
            Red = palette.Red;
            RedBg = palette.RedBg;
            HeaderBg = palette.HeaderBg;
            RowHover = palette.RowHover;
            AccentSoft = palette.AccentSoft;
            AccentBorder = palette.AccentBorder;
            AccentIcon = palette.AccentIcon;
            SelectionBg = palette.SelectionBg;
            BackColor = BgApp;
        }

        private bool ResolveDark()
        {
            if (_themeMode == "dark") return true;
            if (_themeMode == "light") return false;
            return SafeExecution.Ignore(() =>
            {
                using RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                object v = key?.GetValue("AppsUseLightTheme");
                return v is int i && i == 0;
            }, fallback: false, context: "ResolveDark");
        }

        private void LoadThemeMode()
        {
            SafeExecution.Ignore(() =>
            {
                if (!File.Exists(ThemePath)) return;
                string mode = File.ReadAllText(ThemePath).Trim().ToLowerInvariant();
                if (mode == "light" || mode == "dark" || mode == "system")
                    _themeMode = mode;
            }, context: "LoadThemeMode");
        }

        private void SaveThemeMode()
        {
            SafeExecution.Ignore(() => File.WriteAllText(ThemePath, _themeMode), context: "SaveThemeMode");
        }

        /// <summary>
        /// Applique un nouveau mode de thème (light, dark, system) et reconstruit l'interface.
        /// Bloqué pendant un import en cours.
        /// </summary>
        private void ApplyTheme(string mode)
        {
            if (_isImporting)
            {
                MessageBox.Show(
                    "Impossible de changer le thème pendant un import.",
                    "Import en cours", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            _themeMode = mode;
            SaveThemeMode();
            _dark = ResolveDark();
            BeginInvoke(new Action(RebuildUI));
        }

        private void RebuildUI()
        {
            string statusText = statusLabel?.Text;
            AppView view = _view;

            SuspendLayout();
            ViderControles(this);
            Text = Appellations.Texte(TitreFenetre);
            ApplyPalette();
            BuildUI();
            if (statusText != null) statusLabel.Text = statusText;
            Navigate(view);
            ResumeLayout();
        }

        /// <summary>Titre de la fenêtre ; {Client} est le nom du client des Paramètres (carte Client et ERP).</summary>
        private const string TitreFenetre = "{Client} — Connecteur Sage V12";

        private void InitializeForm()
        {
            Text = Appellations.Texte(TitreFenetre);
            Size = new Size(1240, 840);
            MinimumSize = new Size(1080, 720);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgApp;
            Font = new Font("Segoe UI", 10F);
            DoubleBuffered = true;

            SafeExecution.Ignore(() =>
            {
                string iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Fichiers", "altais.ico");
                if (!File.Exists(iconPath)) return;
                Icon = new Icon(iconPath);
            }, context: "LoadAppIcon");
        }
    }
}
