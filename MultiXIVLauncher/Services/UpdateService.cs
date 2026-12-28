using System.Threading.Tasks;

namespace MultiXIVLauncher.Services
{
    /// <summary>
    /// Offers a new version of the launcher and hands it over to MultiXIVUpdater.exe, which installs it.
    /// </summary>
    public static class UpdateService
    {
        /// <summary>
        /// Looks for a new version. Off for now: the installation is being rewritten.
        /// </summary>
        /// <returns>True when the updater was started: the launcher must close at once.</returns>
        public static Task<bool> CheckAndOfferAsync() => Task.FromResult(false);
    }
}
