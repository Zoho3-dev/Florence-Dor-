/*
 * ImportRecord.cs — Fiche résumée d'un import terminé, persistée sur disque.
 *
 * Rôle : mémoriser les métadonnées et compteurs d'une exécution d'import.
 * Responsabilité : identifier de façon unique chaque import et exposer son statut global.
 * Utilité : alimente la liste d'historique et les cartes de dernier lancement.
 * Interactions : construite par ImportHistoryStore depuis l'historique JSON du moteur ; consommée par HistoryRowBuilder et l'UI.
 */
using System;

namespace FlorenceDore.Connecteur.App.Models
{
    /// <summary>
    /// Enregistrement d'un traitement terminé, lu dans l'historique du moteur (un JSON par traitement).
    /// </summary>
    public class ImportRecord
    {
        /// <summary>Identifiant unique de l'import (GUID).</summary>
        public string Id { get; set; } = Guid.NewGuid().ToString();

        /// <summary>Date et heure de fin d'exécution.</summary>
        public DateTime Date { get; set; }

        /// <summary>Nom du type d'import exécuté (ex. « Import Articles »).</summary>
        public string Import { get; set; } = "";

        /// <summary>Nom du fichier source importé.</summary>
        public string Fichier { get; set; } = "";

        /// <summary>Nombre total de lignes traitées.</summary>
        public int Lignes { get; set; }

        /// <summary>Nombre de créations effectuées.</summary>
        public int Creations { get; set; }

        /// <summary>Nombre de mises à jour effectuées.</summary>
        public int Maj { get; set; }

        /// <summary>Nombre de lignes en erreur.</summary>
        public int Erreurs { get; set; }

        /// <summary>Statut textuel : « ok » ou « erreur ».</summary>
        public string Statut { get; set; } = "ok";

        /// <summary>Indique si l'import s'est terminé sans erreur.</summary>
        public bool IsOk => Statut == "ok";
    }
}
