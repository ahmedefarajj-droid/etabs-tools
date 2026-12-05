namespace EtabsTools
{
    /// <summary>Version + where updates come from. Bump Version and version.txt together for each release.</summary>
    public static class AppInfo
    {
        public const string Version = "1.3.0";
        public const string Author = "Ahmed Elsayed";

        // GitHub repository that holds this source code (public).
        // The Update button reads version.txt from it and, if newer, reinstalls from the branch zip.
        public const string GitHubOwner = "ahmedefarajj-droid";
        public const string GitHubRepo = "etabs-tools";
        public const string Branch = "main";
    }
}
