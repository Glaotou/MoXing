using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static class SingleExe
{
    const string PayloadName = "MoXing.Payload.zip";

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            string runtime = PrepareRuntime();
            ProcessStartInfo start = new ProcessStartInfo(Path.Combine(runtime, "MoXing.App.exe"));
            start.WorkingDirectory = runtime;
            start.UseShellExecute = false;
            start.Arguments = JoinArguments(args);
            Process.Start(start);
            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "墨行启动失败：\n" + ex.Message,
                "墨行",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return 1;
        }
    }

    static string PrepareRuntime()
    {
        Assembly self = Assembly.GetExecutingAssembly();
        using (Stream resource = self.GetManifestResourceStream(PayloadName))
        {
            if (resource == null) throw new InvalidOperationException("安装包内容缺失");

            string id;
            using (SHA256 hash = SHA256.Create())
            {
                byte[] digest = hash.ComputeHash(resource);
                id = BitConverter.ToString(digest, 0, 8).Replace("-", "");
            }
            resource.Position = 0;

            string baseDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MoXing",
                "Runtime");
            try
            {
                Directory.CreateDirectory(baseDir);
            }
            catch (UnauthorizedAccessException)
            {
                baseDir = Path.Combine(Path.GetTempPath(), "MoXing", "Runtime");
                Directory.CreateDirectory(baseDir);
            }
            string runtime = Path.Combine(baseDir, id);
            string ready = Path.Combine(runtime, ".ready");
            using (Mutex gate = new Mutex(false, "Local\\MoXing.Runtime." + id))
            {
                bool held = false;
                try
                {
                    try { held = gate.WaitOne(30000); }
                    catch (AbandonedMutexException) { held = true; }
                    if (!held) throw new TimeoutException("等待运行文件准备超时");

                    if (!File.Exists(ready) || File.ReadAllText(ready) != id)
                    {
                        if (Directory.Exists(runtime)) Directory.Delete(runtime, true);
                        Directory.CreateDirectory(runtime);
                        string root = Path.GetFullPath(runtime).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                        using (ZipArchive archive = new ZipArchive(resource, ZipArchiveMode.Read, true))
                        {
                            foreach (ZipArchiveEntry entry in archive.Entries)
                            {
                                string target = Path.GetFullPath(Path.Combine(runtime, entry.FullName));
                                if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                                    throw new InvalidDataException("安装包路径无效");
                                if (String.IsNullOrEmpty(entry.Name))
                                {
                                    Directory.CreateDirectory(target);
                                    continue;
                                }
                                Directory.CreateDirectory(Path.GetDirectoryName(target));
                                entry.ExtractToFile(target, true);
                            }
                        }
                        File.WriteAllText(ready, id);
                    }
                    return runtime;
                }
                finally
                {
                    if (held) gate.ReleaseMutex();
                }
            }
        }
    }

    static string JoinArguments(string[] args)
    {
        StringBuilder result = new StringBuilder();
        foreach (string arg in args)
        {
            if (result.Length > 0) result.Append(' ');
            result.Append(Quote(arg));
        }
        return result.ToString();
    }

    static string Quote(string arg)
    {
        if (arg.Length > 0 && arg.IndexOfAny(new[] { ' ', '\t', '\n', '\v', '"' }) < 0) return arg;
        StringBuilder result = new StringBuilder("\"");
        int slashes = 0;
        foreach (char c in arg)
        {
            if (c == '\\')
            {
                slashes++;
                continue;
            }
            if (c == '"')
            {
                result.Append('\\', slashes * 2 + 1);
                result.Append('"');
                slashes = 0;
                continue;
            }
            result.Append('\\', slashes);
            slashes = 0;
            result.Append(c);
        }
        result.Append('\\', slashes * 2);
        result.Append('"');
        return result.ToString();
    }
}
