/*
 * ---------------------------------------------------------------------------
 * Fichier : Pilotage/Pilote.cs
 * Rôle : Outils de pilotage de l'interface en mémoire.
 * Responsabilité : Lire un champ ou appeler une méthode privée de l'interface (réflexion), déclencher un clic par son
 *   gestionnaire, retrouver un contrôle dans l'arbre, attendre l'ouverture et la fermeture d'une fenêtre modale.
 * Utilité : Ouvrir chaque vue et chaque fenêtre par le même chemin de code que l'utilisateur. Tout élément introuvable
 *   arrête l'outil avec un message clair : jamais de capture fausse en silence.
 * Interactions : Scenario.
 * ---------------------------------------------------------------------------
 */
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FlorenceDore.Connecteur.Outils.CapturesGuide
{
    internal static class Pilote
    {
        private const BindingFlags Membres = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        // ─── Réflexion ──────────────────────────────────────────────────────────

        /// <summary>Valeur d'un champ (privé ou non) ; échec si le champ n'existe plus ou vaut null.</summary>
        public static T Champ<T>(object cible, string nom)
        {
            FieldInfo champ = null;
            for (Type type = cible.GetType(); type != null && champ == null; type = type.BaseType)
                champ = type.GetField(nom, Membres | BindingFlags.DeclaredOnly);
            if (champ == null)
                throw new EchecOutil("Champ introuvable : " + cible.GetType().Name + "." + nom + " (interface modifiée ?).");
            object valeur = champ.GetValue(cible);
            if (valeur == null)
                throw new EchecOutil("Champ vide : " + cible.GetType().Name + "." + nom + ".");
            if (!(valeur is T))
                throw new EchecOutil("Champ " + cible.GetType().Name + "." + nom + " : type " + valeur.GetType().Name + " inattendu.");
            return (T)valeur;
        }

        /// <summary>Valeur d'un champ statique privé (ex. police partagée d'un contrôle dessiné).</summary>
        public static T ChampStatique<T>(Type type, string nom)
        {
            FieldInfo champ = type.GetField(nom, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (champ == null || !(champ.GetValue(null) is T valeur))
                throw new EchecOutil("Champ statique introuvable : " + type.Name + "." + nom + ".");
            return valeur;
        }

        /// <summary>Valeur d'une constante privée (ex. hauteur de ligne du tableau du détail).</summary>
        public static int Constante(Type type, string nom)
        {
            FieldInfo champ = type.GetField(nom, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (champ == null || !champ.IsLiteral)
                throw new EchecOutil("Constante introuvable : " + type.Name + "." + nom + ".");
            return Convert.ToInt32(champ.GetRawConstantValue());
        }

        /// <summary>Appelle une méthode d'instance (privée ou non) par son nom et son nombre d'arguments.</summary>
        public static object Appeler(object cible, string nom, params object[] arguments)
        {
            MethodInfo methode = cible.GetType().GetMethods(Membres)
                .SingleOrDefault(m => m.Name == nom && m.GetParameters().Length == arguments.Length);
            if (methode == null)
                throw new EchecOutil("Méthode introuvable : " + cible.GetType().Name + "." + nom + " (interface modifiée ?).");
            try
            {
                return methode.Invoke(cible, arguments);
            }
            catch (TargetInvocationException ex)
            {
                throw new EchecOutil(cible.GetType().Name + "." + nom + " a échoué : " + ex.InnerException?.Message, ex.InnerException);
            }
        }

        /// <summary>Valeur d'une propriété (privée ou non).</summary>
        public static T Propriete<T>(object cible, string nom)
        {
            PropertyInfo propriete = cible.GetType().GetProperty(nom, Membres);
            if (propriete == null)
                throw new EchecOutil("Propriété introuvable : " + cible.GetType().Name + "." + nom + ".");
            return (T)propriete.GetValue(cible);
        }

        /// <summary>Valeur d'une énumération imbriquée privée (ex. MainForm.AppView.Settings).</summary>
        public static object Enumeration(Type conteneur, string nomType, string valeur)
        {
            Type type = conteneur.GetNestedType(nomType, BindingFlags.NonPublic | BindingFlags.Public);
            if (type == null || !type.IsEnum || !Enum.IsDefined(type, valeur))
                throw new EchecOutil("Valeur introuvable : " + conteneur.Name + "." + nomType + "." + valeur + ".");
            return Enum.Parse(type, valeur);
        }

        /// <summary>Déclenche le clic d'un contrôle par son gestionnaire (OnClick), comme un clic de l'utilisateur, sans souris.</summary>
        public static void Cliquer(Control controle)
        {
            MethodInfo onClick = typeof(Control).GetMethod("OnClick", Membres);
            onClick.Invoke(controle, new object[] { EventArgs.Empty });
        }

        // ─── Arbre des contrôles ────────────────────────────────────────────────

        public static IEnumerable<Control> Descendants(Control racine)
        {
            foreach (Control enfant in racine.Controls)
            {
                yield return enfant;
                foreach (Control petit in Descendants(enfant))
                    yield return petit;
            }
        }

        /// <summary>Le seul contrôle visible qui répond au critère ; échec s'il n'y en a aucun ou plusieurs.</summary>
        public static T Unique<T>(Control racine, Func<T, bool> critere, string description) where T : Control
        {
            List<T> trouves = Descendants(racine).OfType<T>().Where(c => c.Visible && critere(c)).ToList();
            if (trouves.Count != 1)
                throw new EchecOutil((trouves.Count == 0 ? "Introuvable : " : trouves.Count + " contrôles pour : ") + description + ".");
            return trouves[0];
        }

        /// <summary>Contrôle dont le texte est exactement celui-ci (libellé, bouton, lien).</summary>
        public static Control ParTexte(Control racine, string texte) =>
            Unique<Control>(racine, c => c.Text == texte, "« " + texte + " »");

        /// <summary>Contrôle dessiné à la main, repéré par son nom accessible.</summary>
        public static Control ParNomAccessible(Control racine, string nom) =>
            Unique<Control>(racine, c => c.AccessibleName == nom, "bouton « " + nom + " »");

        public static T Ancetre<T>(Control controle) where T : Control
        {
            for (Control c = controle.Parent; c != null; c = c.Parent)
                if (c is T trouve) return trouve;
            throw new EchecOutil("Conteneur " + typeof(T).Name + " introuvable autour de « " + controle.Text + " ».");
        }

        /// <summary>Rectangle du contrôle dans les coordonnées clientes de la référence (fenêtre capturée).</summary>
        public static Rectangle Zone(Control controle, Control reference) =>
            reference.RectangleToClient(controle.RectangleToScreen(controle.ClientRectangle));

        /// <summary>
        /// Fait défiler une vue pour amener le contrôle en haut, à <paramref name="marge"/> pixels du bord
        /// (comme la molette de la souris).
        /// </summary>
        public static Task Defiler(ScrollableControl vue, Control cible, int marge = 16)
        {
            int affiche = vue.RectangleToClient(cible.RectangleToScreen(cible.ClientRectangle)).Top;
            int contenu = affiche - vue.AutoScrollPosition.Y;
            vue.AutoScrollPosition = new Point(0, Math.Max(0, contenu - marge));
            return Pause(300);
        }

        /// <summary>Fait défiler une zone de texte multiligne pour que la ligne donnée soit la première visible.</summary>
        public static void DefilerTexte(TextBox zone, int premiereLigne)
        {
            int actuelle = (int)SendMessage(zone.Handle, EmGetFirstVisibleLine, IntPtr.Zero, IntPtr.Zero);
            SendMessage(zone.Handle, EmLineScroll, IntPtr.Zero, (IntPtr)(premiereLigne - actuelle));
        }

        public static int PremiereLigneVisible(TextBox zone) =>
            (int)SendMessage(zone.Handle, EmGetFirstVisibleLine, IntPtr.Zero, IntPtr.Zero);

        private const int EmGetFirstVisibleLine = 0x00CE;
        private const int EmLineScroll = 0x00B6;

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

        // ─── Attente ────────────────────────────────────────────────────────────

        /// <summary>Laisse l'interface se mettre en page et se dessiner (la suite reprend sur le thread de l'interface).</summary>
        public static Task Pause(int millisecondes = 250) => Task.Delay(millisecondes);

        /// <summary>
        /// Lance l'ouverture d'une fenêtre modale (méthode appelée par le clic) sans bloquer le scénario, puis attend
        /// qu'elle soit affichée. Le scénario continue dans la boucle de messages de la fenêtre modale.
        /// </summary>
        public static async Task<Form> OuvrirModale(Control proprietaire, Action ouverture, Func<Form, bool> filtre, string description)
        {
            List<Form> avant = Application.OpenForms.Cast<Form>().ToList();
            proprietaire.BeginInvoke(ouverture);
            Stopwatch chrono = Stopwatch.StartNew();
            while (chrono.ElapsedMilliseconds < 15000)
            {
                await Task.Delay(50);
                Form fenetre = Application.OpenForms.Cast<Form>()
                    .FirstOrDefault(f => !avant.Contains(f) && f.Visible && f.IsHandleCreated && filtre(f));
                if (fenetre != null)
                {
                    await Pause(600);
                    return fenetre;
                }
            }
            throw new EchecOutil("La fenêtre « " + description + " » ne s'est pas ouverte.");
        }

        /// <summary>Ferme une fenêtre modale par code et attend la fin de sa boucle de messages.</summary>
        public static async Task Fermer(Form fenetre)
        {
            fenetre.Close();
            Stopwatch chrono = Stopwatch.StartNew();
            while (Application.OpenForms.Cast<Form>().Contains(fenetre))
            {
                if (chrono.ElapsedMilliseconds > 10000)
                    throw new EchecOutil("La fenêtre « " + fenetre.Text + " » ne se ferme pas.");
                await Task.Delay(50);
            }
            await Pause(200);
        }
    }
}
