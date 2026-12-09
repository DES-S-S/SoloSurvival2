using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using Debug = UnityEngine.Debug;

// Packs the Windows build into a zip and pushes it to a GitHub repo with the git installed on this PC.
// Settings live in Builds/github_remote.txt: line 1 = repo URL, line 2 = author name, line 3 = author email.
public static class GitPublish
{
    static string ProjectRoot => Directory.GetParent(UnityEngine.Application.dataPath).FullName;
    static string BuildDir => Path.Combine(ProjectRoot, "Builds", "Windows");
    static string RepoDir => Path.Combine(ProjectRoot, "Builds", "GitHubRepo");
    static string RemoteFile => Path.Combine(ProjectRoot, "Builds", "github_remote.txt");

    [MenuItem("Solo Survival/Git: Check")]
    public static void Check()
    {
        string git = FindGit();
        if (git == null) { Debug.LogError("[Solo Survival] Git not found. Install Git for Windows: https://git-scm.com"); return; }
        var v = Run(git, "--version", ProjectRoot, 20000);
        var n = Run(git, "config --global user.name", ProjectRoot, 20000);
        var e = Run(git, "config --global user.email", ProjectRoot, 20000);
        var h = Run(git, "config --global credential.helper", ProjectRoot, 20000);
        Debug.Log($"[Solo Survival] Git OK: {git} | {v.output.Trim()} | name='{n.output.Trim()}' email='{e.output.Trim()}' helper='{h.output.Trim()}'");
    }

    [MenuItem("Solo Survival/Git: Publish Build")]
    public static void Publish()
    {
        string git = FindGit();
        if (git == null) { Debug.LogError("[Solo Survival] Git not found."); return; }
        if (!File.Exists(RemoteFile)) { Debug.LogError("[Solo Survival] Missing " + RemoteFile); return; }
        var lines = File.ReadAllLines(RemoteFile);
        string url = lines.Length > 0 ? lines[0].Trim() : "";
        string name = lines.Length > 1 ? lines[1].Trim() : "";
        string email = lines.Length > 2 ? lines[2].Trim() : "";
        if (!url.StartsWith("https://github.com/")) { Debug.LogError("[Solo Survival] Bad repo URL in github_remote.txt"); return; }
        if (!File.Exists(Path.Combine(BuildDir, "SoloSurvival.exe"))) { Debug.LogError("[Solo Survival] No build. Run Build Windows EXE first."); return; }

        if (!MakeZip()) return;

        if (!Directory.Exists(Path.Combine(RepoDir, ".git")))
        {
            Log(Run(git, "init -b main", RepoDir, 30000), "init");
            Log(Run(git, $"remote add origin {url}", RepoDir, 30000), "remote");
        }
        else Log(Run(git, $"remote set-url origin {url}", RepoDir, 30000), "remote");

        if (name.Length > 0) Run(git, $"config user.name \"{name}\"", RepoDir, 30000);
        if (email.Length > 0) Run(git, $"config user.email \"{email}\"", RepoDir, 30000);

        Log(Run(git, "add -A", RepoDir, 120000), "add");
        string msgFile = Path.Combine(Path.GetTempPath(), "solo_commit_msg.txt");
        File.WriteAllText(msgFile,
            "Перший білд Solo Survival для Windows\n\n" +
            "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>\n" +
            "Claude-Session: https://claude.ai/code/session_014NgfnJVBE8Qd4v5uJse8Hc\n", new UTF8Encoding(false));
        Log(Run(git, $"commit -F \"{msgFile}\"", RepoDir, 120000), "commit");

        Debug.Log("[Solo Survival] Pushing to GitHub... A GitHub sign-in window may appear.");
        var psi = new ProcessStartInfo(git, "push -u origin main")
        {
            WorkingDirectory = RepoDir, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
        var sb = new StringBuilder();
        proc.OutputDataReceived += (s, a) => { if (a.Data != null) lock (sb) sb.AppendLine(a.Data); };
        proc.ErrorDataReceived += (s, a) => { if (a.Data != null) lock (sb) sb.AppendLine(a.Data); };
        proc.Exited += (s, a) =>
        {
            string o; lock (sb) o = sb.ToString();
            if (proc.ExitCode == 0) Debug.Log("[Solo Survival] Push OK: " + url + "\n" + o);
            else Debug.LogError("[Solo Survival] Push failed (" + proc.ExitCode + "):\n" + o);
        };
        proc.Start(); proc.BeginOutputReadLine(); proc.BeginErrorReadLine();
    }

    [MenuItem("Solo Survival/Zip Build For GitHub")]
    public static void ZipOnly()
    {
        if (MakeZip()) EditorUtility.RevealInFinder(Path.Combine(RepoDir, "Build", "SoloSurvival_Windows.zip"));
    }

    static bool MakeZip()
    {
        if (!File.Exists(Path.Combine(BuildDir, "SoloSurvival.exe"))) { Debug.LogError("[Solo Survival] No build. Run Build Windows EXE first."); return false; }
        Directory.CreateDirectory(Path.Combine(RepoDir, "Build"));
        string zip = Path.Combine(RepoDir, "Build", "SoloSurvival_Windows.zip");
        if (File.Exists(zip)) File.Delete(zip);

        // Zip everything from the build folder except Unity's "don't ship" backup folder.
        var items = new StringBuilder();
        foreach (var p in Directory.GetFileSystemEntries(BuildDir))
        {
            if (Path.GetFileName(p).Contains("DontShip")) continue;
            if (items.Length > 0) items.Append(",");
            items.Append("'").Append(p.Replace("'", "''")).Append("'");
        }
        string ps = $"-NoProfile -ExecutionPolicy Bypass -Command \"Compress-Archive -Path {items} -DestinationPath '{zip.Replace("'", "''")}' -CompressionLevel Optimal -Force\"";
        EditorUtility.DisplayProgressBar("Solo Survival", "Zipping build...", 0.3f);
        var z = Run("powershell.exe", ps, RepoDir, 300000);
        EditorUtility.ClearProgressBar();
        if (!File.Exists(zip)) { Debug.LogError("[Solo Survival] Zip failed: " + z.output); return false; }
        Debug.Log($"[Solo Survival] Zip OK: {zip} ({new FileInfo(zip).Length / 1048576f:0.0} MB)");

        return true;
    }

    static void Log((int code, string output) r, string step)
    {
        if (r.code == 0) Debug.Log($"[Solo Survival] git {step} ok");
        else Debug.LogWarning($"[Solo Survival] git {step} exit {r.code}: {r.output}");
    }

    static string FindGit()
    {
        try { if (Run("git", "--version", ProjectRoot, 15000).code == 0) return "git"; } catch { }
        string[] c =
        {
            @"C:\Program Files\Git\cmd\git.exe",
            @"C:\Program Files (x86)\Git\cmd\git.exe",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Git\cmd\git.exe")
        };
        foreach (var p in c) if (File.Exists(p)) return p;
        return null;
    }

    static (int code, string output) Run(string exe, string args, string dir, int timeoutMs)
    {
        var psi = new ProcessStartInfo(exe, args)
        {
            WorkingDirectory = dir, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        using (var p = Process.Start(psi))
        {
            var outTask = p.StandardOutput.ReadToEndAsync();
            var errTask = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } return (-1, "timeout"); }
            return (p.ExitCode, outTask.Result + errTask.Result);
        }
    }
}
