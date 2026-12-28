using MultiXIVLauncher.Services;
using System;
using System.Windows;

namespace MultiXIVLauncher
{
    public partial class App : Application
    {
#if DEBUG
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern bool AllocConsole();
#endif
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
#if DEBUG
            AllocConsole();
#endif

            ErrorManager.Initialize();
            ConfigManager.Load();
            LanguageManager.Initialize(ConfigManager.Current.Launcher.Language);

            new LauncherWindow().Show();
            Logger.Info("Application startup complete.");
        }
    }
}
