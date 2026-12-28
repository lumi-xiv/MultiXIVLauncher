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

        public static string Installing => T(
            "Installing files…",
            "Installation des fichiers…",
            "Dateien werden installiert…");

        public static string Done => T(
            "Update completed ✔",
            "Mise à jour terminée ✔",
            "Update abgeschlossen ✔");

        public static string NothingChanged => T(
            "Update failed. Nothing was changed.",
            "Échec de la mise à jour. Rien n'a été modifié.",
            "Update fehlgeschlagen. Es wurde nichts geändert.");

        public static string RolledBack => T(
            "Update failed. The previous version is back.",
            "Échec de la mise à jour. La version précédente est de retour.",
            "Update fehlgeschlagen. Die vorherige Version ist wiederhergestellt.");

        public static string RestoreFailed(string path) => T(
            $"The previous version could not be put back completely. Close every launcher, then open MultiXIVUpdater.exe. The saved files are in: {path}",
            $"La version précédente n'a pas pu être remise en entier. Fermez tous les lanceurs, puis ouvrez MultiXIVUpdater.exe. Les fichiers sauvegardés sont dans : {path}",
            $"Die vorherige Version konnte nicht vollständig wiederhergestellt werden. Schließen Sie alle Launcher und öffnen Sie dann MultiXIVUpdater.exe. Die gesicherten Dateien liegen in: {path}");

        public static string BadPackage => T(
            "The downloaded package is damaged or is not the expected version.",
            "Le paquet téléchargé est abîmé ou n'est pas la version attendue.",
            "Das heruntergeladene Paket ist beschädigt oder nicht die erwartete Version.");

        public static string InUse(string file) => T(
            $"{file} is in use. Close the other launchers, then try again.",
            $"{file} est utilisé. Fermez les autres lanceurs, puis réessayez.",
            $"{file} wird verwendet. Schließen Sie die anderen Launcher und versuchen Sie es erneut.");

        public static string Repairing => T(
            "An update was interrupted. Putting the previous version back…",
            "Une mise à jour a été interrompue. Remise en place de la version précédente…",
            "Ein Update wurde unterbrochen. Die vorherige Version wird wiederhergestellt…");

        public static string Repaired => T(
            "The previous version is back.",
            "La version précédente est de retour.",
            "Die vorherige Version ist wiederhergestellt.");

        public static string NothingToRepair => T(
            "There is nothing to repair. New versions are installed from the launcher.",
            "Il n'y a rien à réparer. Les nouvelles versions s'installent depuis le lanceur.",
            "Es gibt nichts zu reparieren. Neue Versionen werden über den Launcher installiert.");

        public static string AlreadyRunning => T(
            "An update is already in progress.",
            "Une mise à jour est déjà en cours.",
            "Ein Update läuft bereits.");

        public static string Close => T(
            "Close",
            "Fermer",
            "Schließen");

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
