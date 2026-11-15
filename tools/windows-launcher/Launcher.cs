// SPDX-License-Identifier: MIT OR Apache-2.0
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal static class Launcher
{
    private static readonly Dictionary<string, Version> Versions =
        new Dictionary<string, Version>(StringComparer.OrdinalIgnoreCase) {
            {"PdfCraft", new Version(0, 13, 0)}, {"DesignCraft", new Version(0, 12, 0)},
            {"PhotoCraft", new Version(0, 15, 1)}, {"VectorCraft", new Version(0, 16, 0)},
            {"FilmCraft", new Version(0, 12, 0)}
        };

    private sealed class ReleaseClient : WebClient
    {
        protected override WebRequest GetWebRequest(Uri address)
        {
            WebRequest request = base.GetWebRequest(address);
            request.Timeout = 5000;
            HttpWebRequest http = request as HttpWebRequest;
            if (http != null) http.ReadWriteTimeout = 5000;
            return request;
        }
    }

    internal static Version StableVersion(string tag)
    {
        Version version;
        return Regex.IsMatch(tag ?? "", @"^[vV]?[0-9]+\.[0-9]+\.[0-9]+$") &&
            Version.TryParse(tag.TrimStart('v', 'V'), out version) ? version : null;
    }

    private static Version Latest(string app)
    {
        using (var client = new ReleaseClient()) {
            client.Headers[HttpRequestHeader.UserAgent] = "Craft-Korean-Release-Launcher";
            client.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
            var url = "https://api.github.com/repos/storytold/" + app.ToLowerInvariant() + "/releases/latest";
            var data = new JavaScriptSerializer().DeserializeObject(client.DownloadString(url))
                as Dictionary<string, object>;
            object value;
            var version = data != null && data.TryGetValue("tag_name", out value)
                ? StableVersion(value as string) : null;
            if (version == null) throw new InvalidDataException();
            return version;
        }
    }

    private static string Releases(string app)
    {
        return "https://github.com/storytold/" + app.ToLowerInvariant() + "/releases";
    }

    private static void Launch(string app)
    {
        var directory = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
            "..", app.ToLowerInvariant(), "dist", "korean"));
        var start = new ProcessStartInfo(Path.Combine(directory, app.ToLowerInvariant() + ".exe"));
        start.WorkingDirectory = directory;
        start.UseShellExecute = false;
        if (app == "PdfCraft") start.Arguments = "--language ko";
        using (Process process = Process.Start(start)) { }
    }

    private static void CheckAfterLaunch(string app)
    {
        try {
            var state = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "CraftKoreanLauncher");
            Directory.CreateDirectory(state);
            var checkedFile = Path.Combine(state, app + ".checked");
            var seenFile = Path.Combine(state, app + ".seen");
            if (File.Exists(checkedFile) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(checkedFile)).TotalHours < 24)
                return;
            File.WriteAllText(checkedFile, "");
            var latest = Latest(app);
            if (latest <= Versions[app] || (File.Exists(seenFile) && File.ReadAllText(seenFile) == latest.ToString()))
                return;
            var choice = MessageBox.Show(
                app + " 공식 버전 " + latest + "이(가) 나왔습니다.\n한국어판의 기준 버전: " + Versions[app] +
                "\n\n공식 변경 사항을 열까요? 한국어판은 별도로 업데이트해야 합니다.",
                "Craft 한국어 · 새 버전", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            File.WriteAllText(seenFile, latest.ToString());
            if (choice == DialogResult.Yes) Process.Start(Releases(app));
        } catch (Exception) {
            // A failed release check must never interrupt normal app use.
        }
    }

    private static int CheckAll(bool probe)
    {
        var report = new StringBuilder();
        bool success = true;
        foreach (var app in Versions.Keys) {
            try {
                var version = Latest(app);
                report.AppendLine(app + ": 한국어판 " + Versions[app] + " / 공식 " + version +
                    (version > Versions[app] ? " · 새 공식 버전" : ""));
            } catch (Exception) {
                success = false;
                report.AppendLine(app + ": 공식 버전을 확인할 수 없습니다.");
            }
        }
        if (probe) Console.Write(report.ToString());
        else MessageBox.Show(report.ToString(), "Craft 한국어 · 업데이트 확인",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
        return success ? 0 : 1;
    }

    [STAThread]
    private static int Main(string[] args)
    {
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
        if (args.Length == 1 && args[0] == "--check") return CheckAll(false);
        if (args.Length == 1 && args[0] == "--probe") return CheckAll(true);
        bool launchOnly = args.Length == 2 && args[1] == "--launch-only";
        if (!(args.Length == 1 || launchOnly) || !Versions.ContainsKey(args[0])) return 2;
        foreach (var app in Versions.Keys) {
            if (!String.Equals(app, args[0], StringComparison.OrdinalIgnoreCase)) continue;
            try { Launch(app); }
            catch (Exception) {
                MessageBox.Show(app + " 한국어판 실행 파일을 열 수 없습니다.", "Craft 한국어",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
            if (!launchOnly) CheckAfterLaunch(app);
            return 0;
        }
        return 2;
    }
}
