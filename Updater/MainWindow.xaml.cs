using MultiXIVLauncher.Core.Update;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Windows;

namespace MultiXIVLauncher.Updater
{
    /// <summary>
    /// Waits for the launcher to close, checks the downloaded package, installs it with progress,
    /// and starts the launcher again. The previous version is restored if something fails.
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly int _pid;
        private readonly string _appDir;
        private readonly string _zipPath;
        private readonly string _exeToRelaunch;
        private readonly string? _sha256;
        private readonly string[] _allArgs;

        /// <summary>
        /// Creates the updater window with all required execution parameters.
        /// </summary>
        /// <param name="pid">PID of the running launcher to wait for.</param>
        /// <param name="appDir">Application directory where files will be replaced.</param>
        /// <param name="zipPath">Absolute path to the downloaded update ZIP.</param>
        /// <param name="exeToRelaunch">Executable to relaunch after update.</param>
        /// <param name="sha256">Expected SHA-256 of the ZIP, or null to skip the check.</param>
        /// <param name="allArgs">Full command line, used to start again as administrator.</param>
        public MainWindow(string pid, string appDir, string zipPath, string exeToRelaunch, string? sha256, string[] allArgs)
        {
            InitializeComponent();

            if (!int.TryParse(pid, out _pid)) _pid = -1;
            _appDir = appDir;
            _zipPath = zipPath;
            _exeToRelaunch = exeToRelaunch;
            _sha256 = string.IsNullOrWhiteSpace(sha256) ? null : sha256;
            _allArgs = allArgs;

            Title = Strings.WindowTitle;
            HeadingText.Text = Strings.Heading;
            StatusText.Text = Strings.Preparing;
            CloseBtn.Content = Strings.Close;

            Loaded += async (_, __) => await RunUpdateAsync();
        }

        /// <summary>
        /// Main update flow: wait for the launcher to exit, check, install, relaunch.
        /// </summary>
        private async Task RunUpdateAsync()
        {
            bool updated = false;
            try
            {
                SetStatus(Strings.Waiting);
                if (!await WaitForProcessToExitAsync(_pid, 30000))
                    Log(Strings.StillRunning);

                // Program Files, for example, needs administrator rights.
                if (!IsWritable(_appDir) && !IsAdministrator())
                {
                    Log(Strings.NeedsAdmin);
                    RestartElevated();
                    return;
                }

                if (_sha256 != null)
                {
                    SetStatus(Strings.Verifying);
                    if (!await UpdateApplier.VerifySha256Async(_zipPath, _sha256))
                        throw new InvalidDataException(Strings.BadChecksum);
                }

                SetStatus(Strings.Installing);
                var progress = new Progress<double>(p => Progress.Value = p * 100.0);
                int count = await Task.Run(() => UpdateApplier.Apply(_zipPath, _appDir, progress, Log));
                Log($"{count} file(s).");
                updated = true;

                TryDeleteFile(_zipPath);

                SetStatus(Strings.Relaunching);
                RelaunchApp();

                SetStatus(Strings.Done);
                Progress.Value = 100;
                CloseBtn.IsEnabled = true;
                await Task.Delay(2500);
                Close();
            }
            catch (Exception ex)
            {
                Progress.Value = 0;
                SetStatus(Strings.Failed);
                Log("ERROR: " + ex.Message);
                string crashLog = WriteCrashLog(ex);
                CloseBtn.IsEnabled = true;
                MessageBox.Show(this, Strings.CrashLog(crashLog) + "\n\n" + ex.Message,
                    "MultiXIVUpdater", MessageBoxButton.OK, MessageBoxImage.Error);

                // Nothing was replaced: the previous version can start again.
                if (!updated)
                {
                    try { RelaunchApp(); } catch { }
                }
            }
        }

        /// <summary>
        /// Updates the status text on the UI thread.
        /// </summary>
        private void SetStatus(string msg) => Dispatcher.Invoke(() => StatusText.Text = msg);

        /// <summary>
        /// Appends a log line to the on-screen log box.
        /// </summary>
        private void Log(string line)
        {
            Dispatcher.Invoke(() =>
            {
                LogBox.AppendText(line + Environment.NewLine);
                LogBox.ScrollToEnd();
            });
        }

        /// <summary>
        /// Waits for a process to exit.
        /// </summary>
        /// <returns>False when it is still running after the timeout.</returns>
        private static async Task<bool> WaitForProcessToExitAsync(int pid, int timeoutMs)
        {
            if (pid <= 0) return true;
            try
            {
                using var proc = Process.GetProcessById(pid);
                bool exited = await Task.Run(() => proc.WaitForExit(timeoutMs));
                await Task.Delay(250);
                return exited;
            }
            catch
            {
                return true; // already closed or inaccessible
            }
        }

        /// <summary>
        /// Quick write test to detect if the target directory is writable.
        /// </summary>
        private static bool IsWritable(string path)
        {
            try
            {
                var test = Path.Combine(path, ".write_test.tmp");
                File.WriteAllText(test, "ok");
                File.Delete(test);
                return true;
            }
            catch { return false; }
        }

        private static bool IsAdministrator()
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }

        /// <summary>
        /// Starts the updater again with administrator rights and closes this one.
        /// </summary>
        private void RestartElevated()
        {
            var psi = new ProcessStartInfo(Environment.ProcessPath!)
            {
                UseShellExecute = true,
                Verb = "runas"
            };
            foreach (string arg in _allArgs)
                psi.ArgumentList.Add(arg);

            try
            {
                Process.Start(psi);
                Close();
            }
            catch (Win32Exception)
            {
                // The user refused.
                throw new UnauthorizedAccessException(Strings.NeedsAdmin);
            }
        }

        /// <summary>
        /// Best-effort deletion of a file.
        /// </summary>
        private static void TryDeleteFile(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }

        /// <summary>
        /// Relaunches the main application executable.
        /// </summary>
        private void RelaunchApp()
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = _exeToRelaunch,
                WorkingDirectory = _appDir,
                UseShellExecute = true
            });
        }

        /// <summary>
        /// Writes a crash log to %TEMP% for troubleshooting, and returns its path.
        /// </summary>
        private static string WriteCrashLog(Exception ex)
        {
            string path = Path.Combine(Path.GetTempPath(), "mxivl_updater_error.txt");
            try
            {
                File.WriteAllText(path, DateTime.Now + Environment.NewLine + ex);
            }
            catch { }
            return path;
        }

        private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();
    }
}
