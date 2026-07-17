using System.Drawing;
using System.Windows.Forms;

namespace ClipFlow.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;

    public TrayIconService(Action showAction, Action exitAction)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("打开 ClipFlow", null, (_, _) => showAction());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("退出", null, (_, _) => exitAction());

        _notifyIcon = new NotifyIcon
        {
            Text = "ClipFlow",
            Icon = SystemIcons.Application,
            Visible = true,
            ContextMenuStrip = menu
        };
        _notifyIcon.DoubleClick += (_, _) => showAction();
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.ContextMenuStrip?.Dispose();
        _notifyIcon.Dispose();
    }
}
