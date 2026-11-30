using System;
using ClosedXML.Excel;

namespace FlorenceDore.Connecteur.Excel
{
    /// <summary>
    /// Fichier retour pour Flowork : le classeur reçu, avec deux colonnes ajoutées à la fin de chaque onglet.
    /// </summary>
    public static class FichierRetour
    {
        public const string Ok = "OK";
        public const string Rejet = "REJET";
        /// <summary>Document déjà présent dans Sage : ni créé ni modifié (anti-doublon), ce n'est pas une erreur.</summary>
        public const string DejaImporte = "DEJA IMPORTE";

        /// <summary>Ajoute les en-têtes STATUT et REMARQUE ; retourne le numéro de la colonne STATUT.</summary>
        public static int AjouterColonnes(IXLWorksheet onglet, int nbColonnes)
        {
            int colonneStatut = nbColonnes + 1;
            onglet.Cell(1, colonneStatut).Value = "STATUT";
            onglet.Cell(1, colonneStatut + 1).Value = "REMARQUE";
            return colonneStatut;
        }

        public static void Ecrire(IXLRow ligne, int colonneStatut, string statut, string remarque)
        {
            ligne.Cell(colonneStatut).Value = statut;
            ligne.Cell(colonneStatut + 1).Value = remarque ?? string.Empty;
        }

        /// <summary>Message d'onglet rejeté en entier (onglet absent ou en-têtes non conformes).</summary>
        public static void RejeterOnglet(IXLWorksheet onglet, int colonne, string message)
        {
            onglet.Cell(1, colonne).Value = Rejet + " : " + message;
        }

        /// <summary>Numéro attribué par Sage (LI_No, CT_No), renvoyé à Flowork dans la colonne prévue.</summary>
        public static void EcrireNumero(IXLRow ligne, int colonne, int numero)
        {
            ligne.Cell(colonne).Value = numero;
        }

        public static void EcrireDate(IXLRow ligne, int colonne, DateTime date)
        {
            IXLCell cellule = ligne.Cell(colonne);
            cellule.Value = date;
            cellule.Style.DateFormat.Format = "dd/MM/yyyy HH:mm";
        }
    }
}
