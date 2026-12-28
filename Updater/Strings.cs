using System.Globalization;

namespace MultiXIVLauncher.Updater
{
    /// <summary>
    /// Texts of the updater in English, French and German.
    /// They are kept in the code so that the updater stays a single file.
    /// </summary>
    internal static class Strings
    {
        private static string _lang = "en";

        public static string WindowTitle => T(
            "Update — MultiXIVLauncher",
            "Mise à jour — MultiXIVLauncher",
            "Update — MultiXIVLauncher");

        public static string Heading => T(
            "Update in progress",
            "Mise à jour en cours",
            "Update läuft");

        public static string Preparing => T(
            "Preparing…",
            "Préparation…",
            "Vorbereitung…");

        public static string Waiting => T(
            "Waiting for the application to close…",
            "En attente de la fermeture de l'application…",
            "Warte auf das Beenden der Anwendung…");

        public static string StillRunning => T(
            "The application is still running; continuing anyway.",
            "L'application tourne encore ; on continue quand même.",
            "Die Anwendung läuft noch; es wird trotzdem fortgefahren.");

        public static string Verifying => T(
            "Verifying package…",
            "Vérification du paquet…",
            "Paket wird geprüft…");

        public static string Installing => T(
            "Installing files…",
            "Installation des fichiers…",
            "Dateien werden installiert…");

        public static string Relaunching => T(
            "Relaunching the application…",
            "Relance de l'application…",
            "Anwendung wird neu gestartet…");

        public static string Done => T(
            "Update completed ✔",
            "Mise à jour terminée ✔",
            "Update abgeschlossen ✔");

        public static string Failed => T(
            "Update failed — previous version restored",
            "Échec de la mise à jour — version précédente restaurée",
            "Update fehlgeschlagen — vorherige Version wiederhergestellt");

        public static string BadChecksum => T(
            "The downloaded file is corrupted or has been tampered with (invalid SHA-256).",
            "Le fichier téléchargé est corrompu ou a été modifié (SHA-256 invalide).",
            "Die heruntergeladene Datei ist beschädigt oder manipuliert (ungültige SHA-256).");

        public static string NeedsAdmin => T(
            "Administrator rights are required to write in this folder.",
            "Des droits administrateur sont nécessaires pour écrire dans ce dossier.",
            "Für diesen Ordner sind Administratorrechte erforderlich.");

        public static string Close => T(
            "Close",
            "Fermer",
            "Schließen");

        public static string Usage => "Usage:\nMultiXIVUpdater.exe <pid> <appDir> <zipPath> <exeToRelaunch> [sha256] [--lang=fr]";

        /// <summary>
        /// Chooses the language: the one given by the launcher, or else that of Windows. English when it is not known.
        /// </summary>
        public static void Init(string? lang)
        {
            string code = (lang ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName).ToLowerInvariant();
            _lang = code is "fr" or "de" ? code : "en";
        }

        public static string CrashLog(string path) => T(
            "The update failed. Details: " + path,
            "La mise à jour a échoué. Détails : " + path,
            "Das Update ist fehlgeschlagen. Details: " + path);

        private static string T(string en, string fr, string de) => _lang switch
        {
            "fr" => fr,
            "de" => de,
            _ => en
        };
    }
}
