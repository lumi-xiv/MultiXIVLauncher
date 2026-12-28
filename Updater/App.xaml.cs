using System;
using System.Linq;
using System.Windows;

namespace MultiXIVLauncher.Updater
{
    /// <summary>
    /// Entry point of the updater. Reads the command line written by the launcher and opens the update window.
    /// </summary>
    public partial class App : Application
    {
        /// <summary>
        /// Expects <c>&lt;pid&gt; &lt;appDir&gt; &lt;zipPath&gt; &lt;exeToRelaunch&gt; [sha256] [--lang=fr]</c>.
        /// If arguments are missing, shows an error and exits with code 2.
        /// </summary>
        /// <param name="e">Startup event args carrying the command-line parameters.</param>
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            const string langOption = "--lang=";
            var values = e.Args.Where(a => !a.StartsWith("--", StringComparison.Ordinal)).ToList();
            Strings.Init(e.Args
                .FirstOrDefault(a => a.StartsWith(langOption, StringComparison.OrdinalIgnoreCase))
                ?.Substring(langOption.Length));

            if (values.Count < 4)
            {
                MessageBox.Show(
                    $"Missing arguments ({values.Count}/4).\n{Strings.Usage}",
                    "MultiXIVUpdater", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown(2);
                return;
            }

            string? sha256 = values.Count > 4 ? values[4] : null;
            var window = new MainWindow(values[0], values[1], values[2], values[3], sha256, e.Args);
            MainWindow = window;
            window.Show();
        }
    }
}
