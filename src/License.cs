using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace EtabsTools
{
    /// <summary>
    /// Access control for colleagues.
    ///   * Each PC has a Machine ID (from Windows' MachineGuid, hashed).
    ///   * The owner keeps the allowed IDs in licenses.txt in the GitHub repo:
    ///         A1B2-C3D4-E5F6-0718 | Name | 2027-12-31
    ///     Remove the line (or set the date in the past) to stop that PC.
    ///   * The list is checked on every start. Without internet the last OK keeps working for
    ///     OfflineDays days, then the user must connect once.
    /// </summary>
    public static class License
    {
        public const int OfflineDays = 14;

        static string ListUrl =>
            $"https://raw.githubusercontent.com/{AppInfo.GitHubOwner}/{AppInfo.GitHubRepo}/{AppInfo.Branch}/licenses.txt";

        static string CacheFile =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EtabsTools", "license.dat");

        static string _id;
        public static string MachineId
        {
            get
            {
                if (_id != null) return _id;
                string guid = null;
                try
                {
                    using (var k = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)
                                              .OpenSubKey(@"SOFTWARE\Microsoft\Cryptography"))
                        guid = k?.GetValue("MachineGuid") as string;
                }
                catch { }
                if (string.IsNullOrEmpty(guid)) guid = Environment.MachineName;
                using (var sha = SHA256.Create())
                {
                    var h = sha.ComputeHash(Encoding.UTF8.GetBytes("EtabsTools|" + guid.ToUpperInvariant()));
                    var hex = BitConverter.ToString(h, 0, 8).Replace("-", "");
                    _id = string.Join("-", Enumerable.Range(0, 4).Select(i => hex.Substring(i * 4, 4)));
                }
                return _id;
            }
        }

        public enum State { Allowed, AllowedOffline, NotAllowed, Expired, NeedInternet }

        public class Result
        {
            public State State;
            public string Name;
            public DateTime? Expires;
            public string Note;
            public bool Ok => State == State.Allowed || State == State.AllowedOffline;
        }

        public static Result Check()
        {
            string list = null;
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                using (var wc = new TimeoutWebClient { Timeout = 6000 })
                {
                    wc.Headers.Add("User-Agent", "EtabsTools");
                    wc.Headers.Add("Cache-Control", "no-cache");
                    list = wc.DownloadString(ListUrl + "?t=" + DateTime.UtcNow.Ticks);
                }
            }
            catch { }

            if (list != null)
            {
                var entry = Parse(list).FirstOrDefault(e => string.Equals(e.Id, MachineId, StringComparison.OrdinalIgnoreCase));
                if (entry == null) { ClearCache(); return new Result { State = State.NotAllowed }; }
                if (entry.Expires.HasValue && entry.Expires.Value.Date < DateTime.Today)
                { ClearCache(); return new Result { State = State.Expired, Name = entry.Name, Expires = entry.Expires }; }
                SaveCache(entry);
                return new Result { State = State.Allowed, Name = entry.Name, Expires = entry.Expires };
            }

            // offline: use the last successful check
            var c = LoadCache();
            if (c != null && c.Until >= DateTime.Now && (!c.Expires.HasValue || c.Expires.Value.Date >= DateTime.Today))
                return new Result { State = State.AllowedOffline, Name = c.Name, Expires = c.Expires, Note = "offline until " + c.Until.ToString("yyyy-MM-dd") };
            return new Result { State = State.NeedInternet };
        }

        // ---------------------------------------------------------------- list parsing
        class Entry { public string Id, Name; public DateTime? Expires; }

        static IEnumerable<Entry> Parse(string text)
        {
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var p = line.Split('|').Select(s => s.Trim()).ToArray();
                if (!Regex.IsMatch(p[0], @"^[0-9A-Fa-f]{4}(-[0-9A-Fa-f]{4}){3}$")) continue;
                DateTime d;
                yield return new Entry
                {
                    Id = p[0],
                    Name = p.Length > 1 ? p[1] : "",
                    Expires = p.Length > 2 && DateTime.TryParseExact(p[2], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d : (DateTime?)null
                };
            }
        }

        // ---------------------------------------------------------------- offline cache (encrypted for this Windows user, bound to this PC)
        class Cache { public string Name; public DateTime Until; public DateTime? Expires; }

        static void SaveCache(Entry e)
        {
            try
            {
                string s = string.Join("|", MachineId, e.Name ?? "", DateTime.Now.AddDays(OfflineDays).ToString("o"),
                                       e.Expires.HasValue ? e.Expires.Value.ToString("yyyy-MM-dd") : "");
                var data = ProtectedData.Protect(Encoding.UTF8.GetBytes(s), Encoding.UTF8.GetBytes("EtabsTools"), DataProtectionScope.CurrentUser);
                Directory.CreateDirectory(Path.GetDirectoryName(CacheFile));
                File.WriteAllBytes(CacheFile, data);
            }
            catch { }
        }

        static Cache LoadCache()
        {
            try
            {
                if (!File.Exists(CacheFile)) return null;
                var s = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(CacheFile), Encoding.UTF8.GetBytes("EtabsTools"), DataProtectionScope.CurrentUser));
                var p = s.Split('|');
                if (p.Length < 4 || p[0] != MachineId) return null;
                DateTime ex;
                return new Cache
                {
                    Name = p[1],
                    Until = DateTime.Parse(p[2], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                    Expires = DateTime.TryParseExact(p[3], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out ex) ? ex : (DateTime?)null
                };
            }
            catch { return null; }
        }

        static void ClearCache() { try { if (File.Exists(CacheFile)) File.Delete(CacheFile); } catch { } }

        class TimeoutWebClient : WebClient
        {
            public int Timeout = 6000;
            protected override WebRequest GetWebRequest(Uri address)
            {
                var r = base.GetWebRequest(address);
                if (r != null) r.Timeout = Timeout;
                return r;
            }
        }

        // ---------------------------------------------------------------- gate used by the plugin
        /// <summary>Returns true if the tool may run. Shows the activation window when it may not.</summary>
        public static bool EnsureAllowed(out Result result)
        {
            Cursor.Current = Cursors.WaitCursor;
            result = Check();
            Cursor.Current = Cursors.Default;
            if (result.Ok) return true;
            using (var f = new ActivationForm(result))
            {
                f.ShowDialog();
                result = f.Result;
            }
            return result.Ok;
        }
    }

    /// <summary>Shown when this PC is not on the list (or offline too long).</summary>
    class ActivationForm : Form
    {
        public License.Result Result;
        readonly Label _status;

        public ActivationForm(License.Result r)
        {
            Result = r;
            Text = "ETABS Tools — Activation";
            Size = new Size(560, 400);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Back; Font = Theme.F(9.5f);

            var head = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Theme.Navy };
            head.Controls.Add(new Label { Text = "Activation required", ForeColor = Color.White, Font = Theme.F(15f, FontStyle.Bold), AutoSize = true, Location = new Point(18, 8) });
            head.Controls.Add(new Label { Text = "ETABS Tools  •  Created by " + AppInfo.Author, ForeColor = Theme.NavySub, AutoSize = true, Location = new Point(21, 40) });

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(22, 18, 22, 10) };
            _status = new Label { AutoSize = true, MaximumSize = new Size(500, 0), Location = new Point(22, 16), ForeColor = Theme.Bad, Font = Theme.F(10f, FontStyle.Bold) };
            var how = new Label
            {
                Text = "Send this Machine ID to " + AppInfo.Author + " to get access:",
                AutoSize = true, Location = new Point(22, 66), ForeColor = Theme.Text
            };
            var idBox = new TextBox
            {
                Text = License.MachineId, ReadOnly = true, Font = new Font("Consolas", 20f, FontStyle.Bold), BorderStyle = BorderStyle.FixedSingle,
                Location = new Point(22, 94), Width = 360, TextAlign = HorizontalAlignment.Center, BackColor = Color.White
            };
            var copy = Theme.Secondary("Copy", 110, Color.White, Theme.Accent, Theme.Border);
            copy.Location = new Point(392, 96); copy.Height = 40;
            copy.Click += (s, e) => { Clipboard.SetText(License.MachineId); copy.Text = "Copied ✓"; };
            var note = new Label
            {
                Text = "After you are added, press \"Check again\". An internet connection is needed for the first check;\n" +
                       "after that the tool also works offline for " + License.OfflineDays + " days.",
                AutoSize = false, Size = new Size(500, 48), Location = new Point(22, 150), ForeColor = Theme.Muted, Font = Theme.F(8.75f)
            };
            body.Controls.AddRange(new Control[] { _status, how, idBox, copy, note });

            var foot = new Panel { Dock = DockStyle.Bottom, Height = 60 };
            var again = Theme.Primary("Check again", 140);
            var close = Theme.Secondary("Close", 100, Color.White, Theme.Text, Theme.Border);
            again.Click += (s, e) =>
            {
                Cursor = Cursors.WaitCursor;
                Result = License.Check();
                Cursor = Cursors.Default;
                if (Result.Ok) { DialogResult = DialogResult.OK; Close(); } else ShowStatus();
            };
            close.Click += (s, e) => Close();
            foot.Controls.Add(again); foot.Controls.Add(close);
            foot.Resize += (s, e) => { again.Location = new Point(foot.Width - again.Width - 18, 10); close.Location = new Point(again.Left - close.Width - 10, 10); };

            Controls.Add(body); Controls.Add(foot); Controls.Add(head);
            ShowStatus();
        }

        void ShowStatus()
        {
            switch (Result.State)
            {
                case License.State.Expired: _status.Text = "Access for this PC ended on " + Result.Expires?.ToString("yyyy-MM-dd") + "."; break;
                case License.State.NeedInternet: _status.Text = "Could not reach the access list. Connect to the internet and press \"Check again\"."; break;
                default: _status.Text = "This PC is not activated yet."; break;
            }
        }
    }
}
