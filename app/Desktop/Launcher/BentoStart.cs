// Portable Windows entry point. The in-process engine keeps its original
// file name so existing hotkey sessions can check the exact executable path.
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
[assembly: AssemblyTitle("小刻的肉鸽便当")]
[assembly: AssemblyProduct("小刻的肉鸽便当")]
[assembly: AssemblyVersion("0.35.1.0")]
[assembly: AssemblyFileVersion("0.35.1.0")]

internal static class BentoStart
{
    [STAThread]
    private static int Main(string[] args)
    {
        bool verify = args.Length > 0 && args[0] == "--check-ui";
        try
        {
            string home = AppDomain.CurrentDomain.BaseDirectory;
            string exe = Path.Combine(home,"Tide.exe");
            string arguments;
            if (args.Length >= 2 && args[0] == "--after-update")
            {
                int pid;
                if (!Int32.TryParse(args[1],out pid) || pid <= 0) return 2;
                try
                {
                    using (var previous = Process.GetProcessById(pid))
                        if (!previous.WaitForExit(30000)) throw new IOException("旧版仍在运行，请退出旧版后重新打开新版。");
                }
                catch (ArgumentException) { /* old process has already exited */ }
                var flags = new string[args.Length-2];
                Array.Copy(args,2,flags,0,flags.Length); args=flags;
            }
            if (verify)
            {
                if (args.Length != 3 || args[2] != "handoff" || String.IsNullOrWhiteSpace(args[1])) return 2;
                string dir = Path.GetFullPath(args[1]).TrimEnd('\\','/');
                if (dir.Length < 3 || dir.IndexOf('"') >= 0 || Directory.Exists(dir) || File.Exists(dir)) return 3;
                arguments = "--check-ui \"" + dir + "\" handoff";
            }
            else
            {
                foreach (string flag in args)
                {
                    switch (flag)
                    {
                        case "--sami": case "--sui": case "--sarkaz": case "--blackflow":
                        case "--arm": case "--background": case "--map": case "--demo": case "--hud": case "--offline":
                            break;
                        default: return 2;
                    }
                }
                arguments = String.Join(" ", args);
            }
            if (!File.Exists(exe) || !File.Exists(Path.Combine(home, "Tide.dll")))
                throw new FileNotFoundException("请先把整个软件包解压到同一个文件夹。");
            var info = new ProcessStartInfo(exe, arguments) { WorkingDirectory = home, UseShellExecute = false };
            string local = Path.Combine(home, "dotnet");
            if (Directory.Exists(local))
            {
                if (!File.Exists(Path.Combine(local,"dotnet.exe")) || !Directory.Exists(Path.Combine(local,"host","fxr")))
                    throw new FileNotFoundException("自带运行时不完整。请重新解压 Windows 完整包。");
                info.EnvironmentVariables["DOTNET_ROOT"] = local;
                info.EnvironmentVariables["DOTNET_ROOT_X64"] = local;
                info.EnvironmentVariables["DOTNET_MULTILEVEL_LOOKUP"] = "0";
            }
            using (var child = Process.Start(info))
            {
                if (child == null) return 4;
                if (!verify) return 0;
                if (!child.WaitForExit(90000)) return 5;
                return child.ExitCode;
            }
        }
        catch (Exception e)
        {
            if (!verify) MessageBox.Show(e.Message,"小刻的肉鸽便当",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return 1;
        }
    }
}
