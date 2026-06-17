using System.ComponentModel;

namespace MicTrayToggle;

internal sealed class MicTrayApplicationContext : ApplicationContext
{
    private readonly CoreAudioMicrophoneController _microphoneController = new();
    private readonly ContextMenuStrip _contextMenu;
    private readonly ToolStripMenuItem _toggleMenuItem;
    private readonly NotifyIcon _notifyIcon;
    private Icon? _currentIcon;
    private MicrophoneStatus _currentStatus = MicrophoneStatus.Unknown;

    public MicTrayApplicationContext()
    {
        _toggleMenuItem = new ToolStripMenuItem("切换麦克风", null, ToggleMicrophone);
        ToolStripMenuItem exitMenuItem = new("退出", null, ExitApplication);

        _contextMenu = new ContextMenuStrip();
        _contextMenu.Items.Add(_toggleMenuItem);
        _contextMenu.Items.Add(new ToolStripSeparator());
        _contextMenu.Items.Add(exitMenuItem);
        _contextMenu.Opening += RefreshMenuBeforeOpening;

        _notifyIcon = new NotifyIcon
        {
            ContextMenuStrip = _contextMenu,
            Visible = true
        };
        _notifyIcon.MouseUp += NotifyIconMouseUp;

        RefreshTrayState();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _notifyIcon.Visible = false;
            _notifyIcon.MouseUp -= NotifyIconMouseUp;
            _notifyIcon.Dispose();
            _currentIcon?.Dispose();
            _contextMenu.Dispose();
        }

        base.Dispose(disposing);
    }

    private void NotifyIconMouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            ToggleMicrophone(sender, EventArgs.Empty);
        }
    }

    private void RefreshMenuBeforeOpening(object? sender, CancelEventArgs e)
    {
        RefreshTrayState();
    }

    private void ToggleMicrophone(object? sender, EventArgs e)
    {
        try
        {
            MicrophoneStatus status = _microphoneController.GetStatus();

            if (status == MicrophoneStatus.Unknown)
            {
                throw new InvalidOperationException("无法读取当前默认麦克风状态，不能判断要开启还是关闭。");
            }

            bool targetMuted = status == MicrophoneStatus.On;
            CoreAudioMicrophoneController.SetMuteResult result =
                _microphoneController.SetMuteForDefaultCaptureEndpoints(targetMuted);

            RefreshTrayState();
            ShowToggleBalloonTip(targetMuted);

            if (result.Errors.Count > 0)
            {
                ShowWarning("麦克风状态已部分切换，但有些默认录音角色处理失败。", result.Errors);
            }
        }
        catch (Exception ex)
        {
            RefreshTrayState();
            ShowError("切换麦克风失败", ex);
        }
    }

    private void RefreshTrayState()
    {
        _currentStatus = _microphoneController.GetStatus();
        _toggleMenuItem.Text = _currentStatus switch
        {
            MicrophoneStatus.On => "关闭麦克风",
            MicrophoneStatus.Off => "开启麦克风",
            _ => "切换麦克风"
        };

        _notifyIcon.Text = _currentStatus switch
        {
            MicrophoneStatus.On => "麦克风：已开启",
            MicrophoneStatus.Off => "麦克风：已关闭",
            _ => "麦克风：状态未知"
        };

        Icon newIcon = TrayIconFactory.Create(_currentStatus);
        _notifyIcon.Icon = newIcon;
        _currentIcon?.Dispose();
        _currentIcon = newIcon;
    }

    private void ShowToggleBalloonTip(bool muted)
    {
        string message = muted ? "麦克风已关闭" : "麦克风已开启";
        _notifyIcon.ShowBalloonTip(800, "MicTrayToggle", message, ToolTipIcon.Info);
    }

    private static void ShowWarning(string message, IReadOnlyList<string> details)
    {
        MessageBox.Show(
            $"{message}{Environment.NewLine}{Environment.NewLine}{string.Join(Environment.NewLine, details)}",
            "MicTrayToggle",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
    }

    private static void ShowError(string message, Exception exception)
    {
        MessageBox.Show(
            $"{message}{Environment.NewLine}{Environment.NewLine}{exception.Message}",
            "MicTrayToggle",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }

    private void ExitApplication(object? sender, EventArgs e)
    {
        _notifyIcon.Visible = false;
        ExitThread();
    }
}
