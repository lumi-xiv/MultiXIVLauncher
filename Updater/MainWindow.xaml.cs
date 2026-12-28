using MultiXIVLauncher.Core.Services;
using MultiXIVLauncher.Core.Update;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace MultiXIVLauncher.Updater
{
    /// <summary>
    /// Waits for the launcher to close, installs the new version or puts the previous one back, then opens the launcher again.
    /// </summary>
    public partial class MainWindow : Window
    {
        /// <summary>
        /// Longest wait for the launcher to close, then for the lock it holds during a download.
        /// </summary>
        private static readonly TimeSpan LauncherLimit = TimeSpan.FromSeconds(30);

        private static readonly TimeSpan FilePatience = TimeSpan.FromSeconds(5);

        private readonly UpdaterCommand _command;
        private readonly UpdateFolder _folder;

        /// <summary>
        /// Kept until the program ends, so that the launcher does not clean up too early.
        /// </summary>
        private FileLock? _lock;

        /// <summary>
        /// Closing the window now would leave files of both versions.
        /// </summary>
        private bool _working = true;

        /// <summary>
        /// After a failure, the launcher waits until the message was read.
        /// </summary>
        private bool _openLauncherOnClose;

        public MainWindow(UpdaterCommand command, UpdateFolder folder)
        {
            InitializeComponent();
            _command = command;
            _folder = folder;

            Title = Strings.WindowTitle;
            HeadingText.Text = Strings.Heading;
            StatusText.Text = Strings.Preparing;
            CloseBtn.Content = Strings.Close;

            Loaded += async (_, _) => await RunAsync();
        }

        private async Task RunAsync()
        {
            try
            {
                StatusText.Text = Strings.Waiting;
                await WaitForLauncherAsync(_command.LauncherId);

                _lock = await TakeLockAsync();
                if (_lock == null)
                {
                    Stop(Strings.AlreadyRunning);
                    return;
                }

                if (_command.Mode == UpdaterMode.Install)
                {
                    StatusText.Text = Strings.Installing;
                    var progress = new Progress<double>(value => Progress.Value = value * 100);
                    await Task.Run(() => UpdateApplier.Install(_folder, _command.Sha256, _command.Version!, FilePatience, progress, Log));
                    StatusText.Text = Strings.Done;
                }
                else
                {
                    // Does nothing when another updater has just finished.
                    StatusText.Text = Strings.Repairing;
                    await Task.Run(() => UpdateApplier.Repair(_folder, FilePatience, Log));
                    StatusText.Text = Strings.Repaired;
                }

                Progress.Value = 100;
                _working = false;
                CloseBtn.IsEnabled = true;
                OpenLauncher();
                await Task.Delay(2500);
                Close();
            }
            catch (UpdateException ex) when (ex.Problem == UpdateProblem.RestoreFailed)
            {
                // The launcher would only ask for the same repair again.
                Fail(Strings.RestoreFailed(ex.File ?? _folder.Old), ex, openLauncher: false);
            }
            catch (UpdateException ex)
            {
                string message = ex.Problem switch
                {
                    UpdateProblem.BadPackage => Strings.NothingChanged + "\n" + Strings.BadPackage,
                    UpdateProblem.FileInUse => Strings.NothingChanged + "\n" + Strings.InUse(ex.File ?? ""),
                    UpdateProblem.RolledBack => Strings.RolledBack + "\n" + ex.Message,
                    _ => Strings.NothingChanged + "\n" + ex.Message
                };
                Fail(message, ex, openLauncher: true);
            }
            catch (Exception ex)
            {
                // A repair that cannot start, or a launcher that cannot be opened afterwards.
                Fail(ex.Message, ex, openLauncher: false);
            }
        }

        private static async Task WaitForLauncherAsync(int id)
        {
            if (id <= 0)
                return;

            using var limit = new CancellationTokenSource(LauncherLimit);
            try
            {
                using var launcher = Process.GetProcessById(id);
                await launcher.WaitForExitAsync(limit.Token);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception or OperationCanceledException)
            {
                // Already closed. If it is still open, its files are in use, and the installation says so.
            }
        }

        /// <returns>Null when another updater is at work.</returns>
        private async Task<FileLock?> TakeLockAsync()
        {
            if (_command.Mode != UpdaterMode.Install)
                return FileLock.TryAcquire(_folder.LockFile);

            using var limit = new CancellationTokenSource(LauncherLimit);
            try
            {
                return await FileLock.AcquireAsync(_folder.LockFile, limit.Token);
            }
            catch (OperationCanceledException)
            {
                return null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new UpdateException(UpdateProblem.NotInstalled, ex.Message, null, ex);
            }
        }

        private void Fail(string message, Exception ex, bool openLauncher)
        {
            Log(Strings.CrashLog(WriteCrashLog(ex)));
            _openLauncherOnClose = openLauncher;
            Stop(message);
        }

        private void Stop(string message)
        {
            HeadingText.Text = Strings.WindowTitle;
            Progress.Value = 0;
            StatusText.Text = message;
            _working = false;
            CloseBtn.IsEnabled = true;
        }

        private void Log(string line)
        {
            Dispatcher.BeginInvoke(() =>
            {
                LogBox.AppendText(line + Environment.NewLine);
                LogBox.ScrollToEnd();
            });
        }

        private void OpenLauncher()
        {
            Process.Start(new ProcessStartInfo(Path.Combine(_folder.AppDir, "MultiXIVLauncher.exe")) { WorkingDirectory = _folder.AppDir })?.Dispose();
        }

        /// <summary>
        /// Writes the details to %TEMP% for troubleshooting, and returns the path of the file.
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

        protected override void OnClosing(CancelEventArgs e)
        {
            e.Cancel = _working;
            base.OnClosing(e);
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            if (!_openLauncherOnClose)
                return;
            try
            {
                OpenLauncher();
            }
            catch (Exception ex) when (ex is Win32Exception or IOException)
            {
                MessageBox.Show(ex.Message, "MultiXIVUpdater", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();
    }
}
