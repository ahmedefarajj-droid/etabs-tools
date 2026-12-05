using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;

namespace EtabsTools
{
    /// <summary>
    /// Update flow:
    ///   1) read version.txt from the GitHub repo and compare with AppInfo.Version
    ///   2) download the branch zip and extract it to %TEMP%
    ///   3) start install.ps1 -WaitForEtabs : it waits until ETABS is closed (the DLL is locked while
    ///      ETABS runs), rebuilds for every ETABS version on the PC and replaces the installed DLLs.
    /// </summary>
    public static class UpdateService
    {
        public static bool IsConfigured => !string.IsNullOrWhiteSpace(AppInfo.GitHubOwner);

        static string RawUrl(string file) =>
            $"https://raw.githubusercontent.com/{AppInfo.GitHubOwner}/{AppInfo.GitHubRepo}/{AppInfo.Branch}/{file}";

        static string ZipUrl =>
            $"https://github.com/{AppInfo.GitHubOwner}/{AppInfo.GitHubRepo}/archive/refs/heads/{AppInfo.Branch}.zip";

        static WebClient Client()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var wc = new WebClient();
            wc.Headers.Add("User-Agent", "EtabsTools-Updater");
            return wc;
        }

        /// <returns>The newer version string, or null if already up to date.</returns>
        public static string CheckForUpdate()
        {
            if (!IsConfigured) throw new InvalidOperationException("Update source is not set up yet.");
            string remote;
            using (var wc = Client())
                remote = wc.DownloadString(RawUrl("version.txt")).Trim();
            Version r, l;
            if (!System.Version.TryParse(remote, out r)) throw new InvalidDataException("Bad version.txt: " + remote);
            System.Version.TryParse(AppInfo.Version, out l);
            return r > l ? remote : null;
        }

        /// <summary>Downloads the new source and starts the installer (it waits for ETABS to close).</summary>
        public static void DownloadAndScheduleInstall()
        {
            string work = Path.Combine(Path.GetTempPath(), "EtabsTools-update-" + DateTime.Now.ToString("yyyyMMddHHmmss"));
            Directory.CreateDirectory(work);
            string zip = Path.Combine(work, "src.zip");
            using (var wc = Client()) wc.DownloadFile(ZipUrl, zip);
            ZipFile.ExtractToDirectory(zip, work);

            string script = Directory.GetFiles(work, "install.ps1", SearchOption.AllDirectories).FirstOrDefault();
            if (script == null) throw new FileNotFoundException("install.ps1 not found in the downloaded update.");

            Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\" -WaitForEtabs",
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(script)
            });
        }
    }
}
