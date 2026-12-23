using Access = Windows.Security.Authorization.AppCapabilityAccess.AppCapabilityAccessStatus;
using static Tide.V2;

namespace Tide;

public sealed partial class Shell
{
    // Only the active process can carry an explicit grant across its theme windows.
    // Nothing is inferred from the account, user directory or imported settings.
    bool omitBorder, askingBorder;
    string borderNotice = "";
    Border? borderBox;
    Func<Task<Access>>? simulatedConsent;
    bool? simulatedSupport;

    bool BorderSupported => testing && simulatedSupport.HasValue ? simulatedSupport.Value : GameCapture.CanAsk;
    bool CanChangeBorder => BorderSupported && (!example && !testing || testing && simulatedConsent != null);

    void AddBorderOption(StackPanel panel)
    {
        panel.Children.Add(borderBox = new Border());
        panel.Children.Add(Rule(13));
        PaintBorderOption();
    }

    void PaintBorderOption()
    {
        if (borderBox == null || closed) return;
        string detail = !BorderSupported ? "当前 Windows 版本不支持，继续使用带黄框的窗口识别。" :
            !CanChangeBorder ? "独立演示不会申请权限。请在正常启动后设置。" :
            askingBorder ? "等待 Windows 授权。若出现系统提示，请自行选择。" :
            borderNotice.Length != 0 ? borderNotice :
            omitBorder ? "已获授权，本次运行四个主题通用。其他软件同时采集时仍可能出现黄框。" :
            "开启时向 Windows 申请隐藏所选窗口的黄色采集框。仅本次运行有效，不改变读取范围。";
        var toggle = StateSwitch("无黄框识别", omitBorder, () => _ = ToggleBorderAsync(),
            "已开启", askingBorder ? "申请中" : !CanChangeBorder ? "不可用" : "已关闭");
        toggle.IsEnabled = CanChangeBorder && !askingBorder;
        borderBox.Child = Pair(V(T("无黄框识别", 15, Ink, true),
            WrapText(detail, 12, borderNotice.Length > 0 ? Amber : Sub, M(0, 4, 18))), toggle);
    }

    async Task ToggleBorderAsync()
    {
        if (closed || askingBorder || !CanChangeBorder) return;
        borderNotice = "";
        if (omitBorder)
        {
            SetBorderMode(false);
            return;
        }
        askingBorder = true;
        PaintBorderOption();
        try
        {
            var answer = testing ? await simulatedConsent!() : await GameCapture.RequestBorderlessAsync();
            if (closed) return;
            if (answer == Access.Allowed) SetBorderMode(true);
            else borderNotice = answer switch
            {
                Access.DeniedByUser => "未授权，已保留普通识别。需要时可在这里重新申请。",
                Access.NotDeclaredByApp => "此版本未取得无边框权限，继续使用普通识别。",
                _ => "Windows 未允许隐藏黄框，继续使用普通识别。"
            };
        }
        catch (Exception)
        {
            borderNotice = "暂时无法申请无边框权限，已保留普通识别。";
        }
        finally
        {
            askingBorder = false;
            PaintBorderOption();
        }
    }

    void SetBorderMode(bool withoutBorder)
    {
        omitBorder = withoutBorder;
        // Invalidate any queued frame before changing how the next session is opened.
        epoch++;
        capture?.Dispose();
        capture = null;
        nextCapture = 0;
        PaintBorderOption();
    }

    void ObserveBorderMode(GameCapture.BorderMode mode)
    {
        if (!omitBorder || mode != GameCapture.BorderMode.Fallback) return;
        omitBorder = false;
        borderNotice = "此窗口未接受无边框设置，已恢复普通识别。";
        PaintBorderOption();
        Say(borderNotice);
    }
}