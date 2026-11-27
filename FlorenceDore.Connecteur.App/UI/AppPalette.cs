/*
 * AppPalette.cs — Palette de couleurs centralisée de l'application (valeurs reprises à l'identique de Plastem Import).
 *
 * Rôle : définir les teintes sémantiques (primaire, succès, erreur, texte, fond) pour chaque thème.
 * Responsabilité : exposer deux jeux de couleurs cohérents (clair et sombre) sous forme de struct immuable.
 * Utilité : garantir l'homogénéité visuelle de tous les composants WinForms personnalisés.
 * Interactions : consommée par les vues principales, HistoryRowBuilder, ImportCardFactory et NavItem.
 */
using System.Drawing;

namespace FlorenceDore.Connecteur.App.UI
{
    /// <summary>
    /// Palette de couleurs regroupant les teintes sémantiques pour un thème donné (clair ou sombre).
    /// </summary>
    internal readonly struct AppPalette
    {
        /// <summary>Arrière-plan de la barre latérale de navigation.</summary>
        public Color SidebarBg { get; init; }

        /// <summary>Survol d'un élément de la barre latérale.</summary>
        public Color SidebarHover { get; init; }

        /// <summary>Bordure de la barre latérale.</summary>
        public Color SidebarBorder { get; init; }

        /// <summary>Texte atténué dans la barre latérale.</summary>
        public Color SidebarTextDim { get; init; }

        /// <summary>Fond de l'élément de navigation actif.</summary>
        public Color SidebarAccent { get; init; }

        /// <summary>Texte de l'élément de navigation actif.</summary>
        public Color SidebarAccentFg { get; init; }

        /// <summary>Couleur d'action principale (boutons, liens).</summary>
        public Color Primary { get; init; }

        /// <summary>Survol de l'action principale.</summary>
        public Color PrimaryHover { get; init; }

        /// <summary>Action principale désactivée.</summary>
        public Color PrimaryDisabled { get; init; }

        /// <summary>Couleur de marque Altaïs (magenta du logo) — seule teinte qui diffère de Plastem.</summary>
        public Color Brand { get; init; }

        /// <summary>Fond d'accentuation générique.</summary>
        public Color Accent { get; init; }

        /// <summary>Teinte indigo pour les éléments secondaires.</summary>
        public Color Indigo { get; init; }

        /// <summary>Teinte turquoise pour les éléments informatifs.</summary>
        public Color Teal { get; init; }

        /// <summary>Arrière-plan global de l'application.</summary>
        public Color BgApp { get; init; }

        /// <summary>Arrière-plan des surfaces (cartes, panneaux).</summary>
        public Color BgWhite { get; init; }

        /// <summary>Couleur des bordures légères.</summary>
        public Color BorderLight { get; init; }

        /// <summary>Texte principal.</summary>
        public Color TextDark { get; init; }

        /// <summary>Texte secondaire atténué.</summary>
        public Color TextMuted { get; init; }

        /// <summary>Texte très discret (métadonnées).</summary>
        public Color TextFaint { get; init; }

        /// <summary>Fond des zones secondaires.</summary>
        public Color Secondary { get; init; }

        /// <summary>Couleur de succès (vert).</summary>
        public Color Green { get; init; }

        /// <summary>Fond des badges de succès.</summary>
        public Color GreenBg { get; init; }

        /// <summary>Couleur d'erreur (rouge).</summary>
        public Color Red { get; init; }

        /// <summary>Fond des badges d'erreur.</summary>
        public Color RedBg { get; init; }

        /// <summary>Couleur d'avertissement (orange).</summary>
        public Color Orange { get; init; }

        /// <summary>Palette complète pour le thème sombre.</summary>
        public static AppPalette Dark => new()
        {
            SidebarBg = Color.FromArgb(33, 39, 56),
            SidebarHover = Color.FromArgb(44, 51, 70),
            SidebarBorder = Color.FromArgb(50, 58, 78),
            SidebarTextDim = Color.FromArgb(158, 168, 186),
            SidebarAccent = Color.FromArgb(44, 51, 70),
            SidebarAccentFg = Color.FromArgb(233, 236, 242),
            Primary = Color.FromArgb(92, 79, 224),
            PrimaryHover = Color.FromArgb(78, 66, 200),
            PrimaryDisabled = Color.FromArgb(70, 62, 120),
            Brand = Color.FromArgb(222, 40, 118),
            Accent = Color.FromArgb(44, 51, 70),
            Indigo = Color.FromArgb(122, 114, 236),
            Teal = Color.FromArgb(58, 172, 192),
            BgApp = Color.FromArgb(24, 28, 42),
            BgWhite = Color.FromArgb(33, 39, 56),
            BorderLight = Color.FromArgb(50, 58, 78),
            TextDark = Color.FromArgb(233, 236, 242),
            TextMuted = Color.FromArgb(158, 168, 186),
            TextFaint = Color.FromArgb(120, 130, 150),
            Secondary = Color.FromArgb(44, 51, 70),
            Green = Color.FromArgb(74, 200, 130),
            GreenBg = Color.FromArgb(30, 52, 42),
            Red = Color.FromArgb(240, 104, 104),
            RedBg = Color.FromArgb(58, 36, 40),
            Orange = Color.FromArgb(236, 150, 44)
        };

        /// <summary>Palette complète pour le thème clair.</summary>
        public static AppPalette Light => new()
        {
            SidebarBg = Color.FromArgb(30, 36, 54),
            SidebarHover = Color.FromArgb(42, 50, 72),
            SidebarBorder = Color.FromArgb(44, 52, 74),
            SidebarTextDim = Color.FromArgb(170, 180, 200),
            SidebarAccent = Color.FromArgb(42, 50, 72),
            SidebarAccentFg = Color.White,
            Primary = Color.FromArgb(92, 79, 224),
            PrimaryHover = Color.FromArgb(78, 66, 200),
            PrimaryDisabled = Color.FromArgb(180, 175, 220),
            Brand = Color.FromArgb(206, 1, 95),
            Accent = Color.FromArgb(238, 240, 252),
            Indigo = Color.FromArgb(92, 79, 224),
            Teal = Color.FromArgb(38, 148, 172),
            BgApp = Color.FromArgb(252, 253, 255),
            BgWhite = Color.White,
            BorderLight = Color.FromArgb(228, 231, 236),
            TextDark = Color.FromArgb(45, 51, 68),
            TextMuted = Color.FromArgb(107, 114, 128),
            TextFaint = Color.FromArgb(150, 160, 175),
            Secondary = Color.FromArgb(246, 247, 250),
            Green = Color.FromArgb(61, 184, 122),
            GreenBg = Color.FromArgb(232, 248, 240),
            Red = Color.FromArgb(224, 82, 82),
            RedBg = Color.FromArgb(252, 236, 236),
            Orange = Color.FromArgb(232, 148, 46)
        };
    }
}
