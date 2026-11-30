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
    private static readonly string[] Apps = {
        "PdfCraft", "DesignCraft", "PhotoCraft", "VectorCraft", "FilmCraft"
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

    private static string AppExecutable(string app)
    {
        return Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
            "..", app.ToLowerInvariant(), "dist", "korean", app.ToLowerInvariant() + ".exe"));
    }

    internal static Version InstalledVersion(string executable)
    {
        if (!File.Exists(executable)) return null;
        var info = FileVersionInfo.GetVersionInfo(executable);
        foreach (var value in new[] { info.ProductVersion, info.FileVersion }) {
            var match = Regex.Match(value ?? "", @"^([0-9]+\.[0-9]+\.[0-9]+)(?:\.0)?$");
            var version = match.Success ? StableVersion(match.Groups[1].Value) : null;
            if (version != null && version > new Version(0, 0, 0)) return version;
        }
        var marker = Path.Combine(Path.GetDirectoryName(executable), "version.txt");
        return File.Exists(marker) ? StableVersion(File.ReadAllText(marker).Trim()) : null;
    }

    internal static ProcessStartInfo BuildStartInfo(string app, string file)
    {
        var executable = AppExecutable(app);
        var start = new ProcessStartInfo(executable) {
            WorkingDirectory = Path.GetDirectoryName(executable),
            UseShellExecute = false,
            CreateNoWindow = true
        };
        if (app == "PdfCraft") {
            start.Arguments = "--language ko";
            start.EnvironmentVariables["PDFCRAFT_KOREAN_LAUNCHER"] = "1";
            var tesseract = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Tesseract-OCR", "tesseract.exe");
            var tessdata = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Craft", "OCR", "tessdata");
            if (File.Exists(tesseract) && String.IsNullOrEmpty(start.EnvironmentVariables["PDFCRAFT_TESSERACT"]))
                start.EnvironmentVariables["PDFCRAFT_TESSERACT"] = tesseract;
            if (Directory.Exists(tessdata) && String.IsNullOrEmpty(start.EnvironmentVariables["TESSDATA_PREFIX"]))
                start.EnvironmentVariables["TESSDATA_PREFIX"] = tessdata;
        }
        if (file != null) {
            var fullPath = Path.GetFullPath(file);
            if (!File.Exists(fullPath)) throw new FileNotFoundException();
            start.Arguments += " \"" + fullPath + "\"";
        }
        return start;
    }

    private static void Launch(string app, string file)
    {
        using (Process process = Process.Start(BuildStartInfo(app, file))) { }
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
            var installed = InstalledVersion(AppExecutable(app));
            if (installed == null) return;
            var latest = Latest(app);
            if (latest <= installed || (File.Exists(seenFile) && File.ReadAllText(seenFile) == latest.ToString()))
                return;
            var choice = MessageBox.Show(
                app + " 공식 버전 " + latest + "이(가) 나왔습니다.\n한국어판의 기준 버전: " + installed +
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
        foreach (var app in Apps) {
            Version installed = null;
            try { installed = InstalledVersion(AppExecutable(app)); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            var local = app + ": 한국어판 " + (installed == null ? "버전 확인 불가" : installed.ToString());
            if (installed == null) success = false;
            try {
                var version = Latest(app);
                report.AppendLine(local + " / 공식 " + version +
                    (installed != null && version > installed ? " · 새 공식 버전" : ""));
            } catch (Exception) {
                success = false;
                report.AppendLine(local + " / 공식 버전 확인 불가");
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
        bool openFile = args.Length == 3 && args[1] == "--open";
        if (!(args.Length == 1 || launchOnly || openFile)) return 2;
        foreach (var app in Apps) {
            if (!String.Equals(app, args[0], StringComparison.OrdinalIgnoreCase)) continue;
            try { Launch(app, openFile ? args[2] : null); }
            catch (Exception) {
                MessageBox.Show(app + " 한국어판 실행 파일을 열 수 없습니다.", "Craft 한국어",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
            if (!launchOnly && !openFile) CheckAfterLaunch(app);
            return 0;
        }
        return 2;
    }
}
