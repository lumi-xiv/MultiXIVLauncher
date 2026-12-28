using MultiXIVLauncher.Core.Update;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace MultiXIVLauncher.Updater
{
    /// <summary>
    /// Entry point of the updater. The launcher starts it from its copy in the ".update" folder, to install a new version
    /// or to repair one that was interrupted. Opened by hand, it repairs a launcher that no longer starts.
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            var command = UpdaterCommand.Parse(e.Args);
            Strings.Init(command.Language);
            string programDir = Path.GetDirectoryName(Environment.ProcessPath)!;
            var folder = UpdateFolder.FromProgram(programDir);

            if (command.Mode == UpdaterMode.None)
            {
                if (!folder.NeedsRepair)
                {
                    MessageBox.Show(Strings.NothingToRepair, "MultiXIVUpdater", MessageBoxButton.OK, MessageBoxImage.Information);
                    Shutdown();
                    return;
                }
                command = command with { Mode = UpdaterMode.Repair };
            }

            if (command.Mode == UpdaterMode.Repair && !string.Equals(programDir, folder.Dir, StringComparison.OrdinalIgnoreCase)
                && HandOver(command, folder))
            {
                Shutdown();
                return;
            }

            MainWindow = new MainWindow(command, folder);
            MainWindow.Show();
        }

        /// <summary>
        /// The installed updater may have to be replaced too: its copy does the repair. A copy that does not start is made again.
        /// </summary>
        /// <returns>False when the copy cannot be started. The repair is then tried from here.</returns>
        private static bool HandOver(UpdaterCommand command, UpdateFolder folder)
        {
            foreach (bool overwrite in new[] { false, true })
            {
                try
                {
                    folder.CopyUpdater(overwrite);
                    Process.Start(new ProcessStartInfo(folder.Updater, command.ToArguments()))?.Dispose();
                    return true;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception)
                {
                }
            }
            return false;
        }
    }
}
