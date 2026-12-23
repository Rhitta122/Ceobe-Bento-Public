using Access = Windows.Security.Authorization.AppCapabilityAccess.AppCapabilityAccessStatus;
using System.Windows.Threading;
using System.Runtime.InteropServices;
namespace Tide;

public sealed partial class Shell
{
    // --check-ui <fresh directory> border quick. No OS prompt, live window or player archive.
    void CheckBorderOption(Action<bool,string> check, Action<string,int,int> shot, Action<string> tap, Func<string,Button> find)
    {
        if (!testing || !example || target != null) throw new InvalidOperationException("仅隔离检查");
        string before = JsonSerializer.Serialize(run);
        bool scan = autoScan;
        int requests = 0;
        const string off = "无黄框识别，已关闭", on = "无黄框识别，已开启", disabled = "无黄框识别，不可用";
        const string waiting = "无黄框识别，申请中";
        simulatedSupport = true;
        Nav(5);
        tap("设置 · 识图与浮栏");
        shot("demo", 1366, 768);
        check(!find(disabled).IsEnabled && !omitBorder, "独立演示不能发起系统请求");
        simulatedConsent = () => { requests++; return Task.FromResult(Access.Allowed); };
        simulatedSupport = false;
        PaintBorderOption();
        check(!find(disabled).IsEnabled && !omitBorder && requests == 0, "旧系统保持普通读取");
        shot("unsupported", 950, 580);
        simulatedSupport = true;
        PaintBorderOption();
        check(requests == 0 && find(off).IsEnabled && capture == null, "打开设置不申请和取图");
        shot("ready", 1366, 768);
        int start = epoch;
        foreach (var deny in new[] { Access.NotDeclaredByApp, Access.DeniedByUser, Access.DeniedBySystem, Access.UserPromptRequired })
        {
            simulatedConsent = () => { requests++; return Task.FromResult(deny); };
            tap(off);
            check(!omitBorder && !askingBorder && borderNotice.Length > 0 && epoch == start, "未授权不改动采集 " + deny);
            if (deny == Access.DeniedByUser) shot("denied", 1366, 768);
        }
        simulatedConsent = () => throw new COMException();
        tap(off);
        check(!omitBorder && !askingBorder && borderNotice.Contains("普通识别"), "系统调用失败可继续识别");
        var pending = new TaskCompletionSource<Access>();
        simulatedConsent = () => { requests++; return pending.Task; };
        tap(off);
        _ = ToggleBorderAsync();
        check(askingBorder && !find(waiting).IsEnabled && !omitBorder && requests == 5, "等待授权时不接受重复请求");
        shot("waiting", 1366, 768);
        pending.SetResult(Access.Allowed);
        Dispatcher.Invoke(() => {}, DispatcherPriority.Background);
        check(omitBorder && !askingBorder && find(on).IsEnabled && epoch == start + 1 && requests == 5, "明确授权后启用");
        shot("active", 1366, 768);
        shot("compact", 950, 580);
        var next = new Shell(db,true,true,true) {ShowActivated=false, ShowInTaskbar=false};
        check(!next.omitBorder, "全新进程不从用户档恢复授权");
        next.RestoreSection(this);
        check(next.omitBorder, "主题窗口沿用本次授权");
        next.Close();
        tap(on);
        check(!omitBorder && epoch == start + 2 && requests == 5, "关闭不重新申请，失效旧会话");
        simulatedConsent = () => { requests++; return Task.FromResult(Access.Allowed); };
        tap(off);
        ObserveBorderMode(GameCapture.BorderMode.Requested);
        check(omitBorder, "系统正常回读");
        ObserveBorderMode(GameCapture.BorderMode.Fallback);
        check(!omitBorder && find(off).IsEnabled && borderNotice.Contains("恢复普通"), "窗口不接受时说明回退");
        shot("fallback", 1366, 768);
        check(requests == 6 && autoScan == scan && capture == null && before == JsonSerializer.Serialize(run),
              "模拟核验未触碰窗口、当局及自动读取偏好");
    }
}