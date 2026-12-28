using MultiXIVLauncher.Core.Update;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace MultiXIVLauncher.Services
{
    /// <summary>
    /// Looks for an update that was interrupted, before anything else. The files may then be of two versions:
    /// only .NET is used here. From Core, only constants are, which the compiler copies.
    /// </summary>
    public static class InterruptedUpdate
    {
        /// <returns>True when the updater was started to repair it: the launcher must close at once.</returns>
        public static bool StartRepair()
        {
            string appDir = AppDomain.CurrentDomain.BaseDirectory;
            string updateDir = Path.Combine(appDir, UpdateFolder.Name);
            if (!File.Exists(Path.Combine(updateDir, UpdateFolder.MarkerName)))
                return false;

            foreach (string dir in new[] { updateDir, appDir })
            {
                string updater = Path.Combine(dir, LegacyCleanup.UpdaterExeName);
                if (!File.Exists(updater))
                    continue;
                try
                {
                    Process.Start(new ProcessStartInfo(updater, "--repair " + Environment.ProcessId))?.Dispose();
                    return true;
                }
                catch (Win32Exception ex)
                {
                    Logger.Warn(updater + " cannot be started: " + ex.Message);
                }
            }

            Logger.Warn("An update was interrupted, and there is no updater to repair it. Install the latest version by hand.");
            return false;
        }
    }
}
