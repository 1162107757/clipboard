using System.Threading;
using System.Windows;
using ClipFlow.Services;

namespace ClipFlow;

public partial class App : System.Windows.Application
{
    private const string MutexName = "ClipFlow-58E8719A-92F0-45AF-9AC3-0FF30AB8EE0C";
    private Mutex? _singleInstanceMutex;
    private bool _ownsSingleInstanceMutex;
    private TrayIconService? _trayIcon;

    protected override void OnStartup(StartupEventArgs e)
    {
        _singleInstanceMutex = new Mutex(true, MutexName, out var isFirstInstance);
        _ownsSingleInstanceMutex = isFirstInstance;
        if (!isFirstInstance)
        {
            System.Windows.MessageBox.Show("ClipFlow 已经在运行。请使用 Alt+V 打开。", "ClipFlow",
                MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        base.OnStartup(e);

        var window = new MainWindow();
        MainWindow = window;
        _trayIcon = new TrayIconService(
            showAction: window.ShowPanel,
            exitAction: window.RequestExit);

        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _trayIcon?.Dispose();
        if (_ownsSingleInstanceMutex)
            _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }
}
