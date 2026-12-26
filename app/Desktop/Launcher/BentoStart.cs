// Portable Windows entry point. The in-process engine keeps its original
// file name so existing hotkey sessions can check the exact executable path.
using System;
using System.Diagnostics;
using System.IO;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
[assembly: AssemblyTitle("小刻的肉鸽便当")]
[assembly: AssemblyProduct("小刻的肉鸽便当")]
[assembly: AssemblyVersion("0.36.1.0")]
[assembly: AssemblyFileVersion("0.36.1.0")]

internal static class BentoStart
{
    [STAThread]
    private static int Main(string[] args)
    {
        bool verify = args.Length > 0 && args[0] == "--check-ui";
        bool quiet = verify || Array.IndexOf(args,"--background") >= 0;
        try
        {
            string home = AppDomain.CurrentDomain.BaseDirectory;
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
            return FirstRunHelp.Start(home,arguments,verify,quiet,Array.IndexOf(args,"--offline") >= 0);
        }
        catch (Exception e)
        {
            if (!quiet) MessageBox.Show(e.Message,"小刻的肉鸽便当",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return 1;
        }
    }
}

// This launcher targets Windows .NET Framework and does not load WPF or the
// optional desktop runtime before it can explain a failed start.
internal static class FirstRunHelp
{
    internal const string Microsoft = "https://dotnet.microsoft.com/zh-cn/download/dotnet/10.0";
    internal const string Title = "小刻的肉鸽便当";
    internal const string Runtime = "未找到兼容的 .NET 桌面运行库";
    internal const string Bundle = "随包运行库不完整";
    internal const string Files = "启动文件不完整";
    internal const string Broken = "启动配置或运行库未能加载";
    internal const string Guide = "00-第一次使用请先看.txt";

    // Only check the files needed to start. Never execute a dotnet found on PATH.
    static bool Ready(string dir, params string[] names)
    {
        foreach (string file in names)
        {
            FileInfo info = new FileInfo(Path.Combine(dir, file));
            if (!info.Exists || info.Length == 0) return false;
        }
        return true;
    }
    static bool Expected(string home)
    {
        string sums = Path.Combine(home,"SHA256SUMS.txt");
        if (File.Exists(sums))
            foreach (string line in File.ReadLines(sums))
                if (line.EndsWith("  dotnet/dotnet.exe",StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
    internal static string Inspect(string home, out bool bundled)
    {
        string root = Path.Combine(home,"dotnet");
        bundled = Directory.Exists(root);
        if (!Ready(home,"Tide.exe","Tide.dll","Tide.runtimeconfig.json","Tide.deps.json")) return Files;
        if (!bundled) return Expected(home) ? Bundle : null;
        string host = Path.Combine(root,"host","fxr");
        string desktop = Path.Combine(root,"shared","Microsoft.WindowsDesktop.App");
        if (!Ready(root,"dotnet.exe") || !Directory.Exists(host) || !Directory.Exists(desktop)) return Bundle;
        bool fxr = false;
        foreach (string path in Directory.GetDirectories(host))
            if (Ready(path,"hostfxr.dll")) fxr = true;
        if (!fxr) return Bundle;
        foreach (string path in Directory.GetDirectories(desktop))
        {
            Version v;
            if (!Version.TryParse(Path.GetFileName(path),out v) || v.Major < 6) continue;
            string core = Path.Combine(root,"shared","Microsoft.NETCore.App",Path.GetFileName(path));
            if (Ready(core,"hostpolicy.dll","coreclr.dll","System.Private.CoreLib.dll","Microsoft.NETCore.App.deps.json")
                && Ready(path,"WindowsBase.dll","PresentationFramework.dll","PresentationCore.dll",
                         "wpfgfx_cor3.dll","Microsoft.WindowsDesktop.App.deps.json")) return null;
        }
        return Bundle;
    }
    internal static string Diagnose(int exit, bool bundled)
    {
        switch (unchecked((uint)exit))
        {
            case 0x80008083:  // CoreHostLibMissingFailure
            case 0x80008096:  // FrameworkMissingFailure
                return bundled ? Bundle : Runtime;
            case 0x80008082: case 0x80008093: case 0x80008098:
                return Broken;
            default: return null;
        }
    }
    internal static string Detail(string issue, bool offline)
    {
        string repair = "请保留原文件夹和存档。将完整的 win-x64.zip 全部解压到一个新文件夹，再双击里面的「小刻的肉鸽便当.exe」。";
        if (issue == Runtime)
            return "博士，优先用自带运行库的 Windows 完整包，先试中文启动器。请勿直接打开 Tide.exe。\n\n"
                + (offline ? "本次严格离线。请使用已下载的完整包，或退出后再安装 Windows x64 的 .NET 10 桌面运行时。"
                           : "若使用不带运行库的版本，请在微软页面找到「.NET 桌面运行时 10.0」，选 Windows 下的 x64。装好后回到这里重新检测。");
        return (issue == Bundle ? "博士，随包的 dotnet 文件夹缺失或不完整。单装系统运行库可能无法修复这个文件夹。"
                                : "博士，请检查是否只解压了部分文件，或单独移动了启动程序。") + "\n\n" + repair;
    }
    static Button Action(string text, DialogResult result, bool primary)
    {
        Button b = new Button();
        b.AutoSize = true; b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        b.Padding = new Padding(13,6,13,6); b.Margin = new Padding(8,0,0,0);
        b.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        b.Text = text; b.DialogResult = result; b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 1; b.UseVisualStyleBackColor = false;
        if (!SystemInformation.HighContrast)
        {
            b.BackColor = primary ? Color.FromArgb(83,224,238) : Color.FromArgb(34,57,74);
            b.ForeColor = primary ? Color.FromArgb(6,27,42) : Color.White;
            b.FlatAppearance.BorderColor = b.BackColor;
        }
        return b;
    }
    static Label Row(string s, Font font, Color ink, int bottom)
    {
        Label label = new Label();
        label.Text = s; label.UseMnemonic = false; label.AutoSize = true;
        label.MaximumSize = new Size(496,0); label.Margin = new Padding(0,0,0,bottom);
        label.Font = font; label.ForeColor = SystemInformation.HighContrast ? SystemColors.WindowText : ink;
        return label;
    }
    internal static Form Create(string issue, bool offline)
    {
        Form f = new Form();
        f.Text = Title + "  ·  启动帮助";
        f.StartPosition = FormStartPosition.CenterScreen;
        f.FormBorderStyle = FormBorderStyle.FixedDialog; f.MinimizeBox = false; f.MaximizeBox = false;
        f.Font = new Font("Microsoft YaHei UI",10f);
        f.BackColor = SystemInformation.HighContrast ? SystemColors.Window : Color.FromArgb(12,29,44);
        f.AutoScaleMode = AutoScaleMode.Font;
        f.AutoSize = true; f.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        f.Padding = new Padding(24,22,24,22);
        TableLayoutPanel box = new TableLayoutPanel();
        box.AutoSize = true; box.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        box.ColumnCount = 1; box.Margin = Padding.Empty; box.Dock = DockStyle.Fill;
        box.Controls.Add(Row("小刻提示    /    启动检查",f.Font,Color.FromArgb(94,227,240),9));
        box.Controls.Add(Row(issue,new Font(f.Font.FontFamily,16f,FontStyle.Bold),Color.White,14));
        box.Controls.Add(Row(Detail(issue,offline),f.Font,Color.FromArgb(226,237,245),14));
        box.Controls.Add(Row("详细步骤请看同目录的「" + Guide + "」", f.Font,Color.FromArgb(170,194,211),20));
        FlowLayoutPanel buttons = new FlowLayoutPanel();
        buttons.WrapContents = false; buttons.AutoSize = true;
        buttons.Margin = Padding.Empty; buttons.Anchor = AnchorStyles.Right;
        Button later = Action("稍后",DialogResult.Cancel,false);
        Button retry = Action("重新检测",DialogResult.Retry,true);
        buttons.Controls.Add(later);
        if (!offline && issue == Runtime)
        {
            Button link = Action("前往微软官网", DialogResult.None, false);
            link.Click += delegate {
                try { using (Process browser = Process.Start(new ProcessStartInfo(Microsoft) { UseShellExecute = true })) {} }
                catch (Exception) { MessageBox.Show(f,"请复制到浏览器打开：\n"+Microsoft,Title); }
            };
            buttons.Controls.Add(link);
        }
        buttons.Controls.Add(retry);
        f.CancelButton = later; f.AcceptButton = retry;
        box.Controls.Add(buttons); f.Controls.Add(box);
        buttons.PerformLayout(); box.PerformLayout(); f.PerformLayout();
        return f;
    }
    internal static int Start(string home, string arguments, bool verify, bool quiet, bool offline)
    {
        while (true)
        {
            bool bundled;
            string issue = Inspect(home, out bundled);
            if (issue == null)
            {
                var info = new ProcessStartInfo(Path.Combine(home,"Tide.exe"), arguments) { WorkingDirectory = home, UseShellExecute = false };
                if (bundled)
                {
                    info.EnvironmentVariables["DOTNET_ROOT"] = Path.Combine(home,"dotnet");
                    info.EnvironmentVariables["DOTNET_ROOT_X64"] = Path.Combine(home,"dotnet");
                    info.EnvironmentVariables["DOTNET_MULTILEVEL_LOOKUP"] = "0";
                }
                // The actual x64 apphost resolves framework versions and overrides.
                // Do not infer system support from the SDK, PATH or a registry key.
                info.EnvironmentVariables["DOTNET_DISABLE_GUI_ERRORS"] = "1";
                using (var child = Process.Start(info))
                {
                    if (child == null) return 4;
                    if (verify) return child.WaitForExit(90000) ? child.ExitCode : 5;
                    try { child.WaitForInputIdle(8000); }
                    catch (InvalidOperationException) { /* host failed before creating a window */ }
                    catch (System.ComponentModel.Win32Exception) { /* handle already closed */ }
                    if (!child.WaitForExit(100)) return 0;
                    int exit = child.ExitCode;
                    issue = Diagnose(exit, bundled);
                    if (issue == null || quiet) return exit;
                }
            }
            if (verify || quiet) return 1;
            using (Form dialog = Create(issue,offline))
                if (dialog.ShowDialog() != DialogResult.Retry) return 1;
        }
    }
}
