using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using BackupTool.Core;

namespace BackupTool.Views;

public partial class LogsView : UserControl
{
    private readonly MainWindow _window;

    public LogsView(MainWindow window)
    {
        InitializeComponent();
        _window = window;
        Logger.Instance.LogAppended += OnLog;
        Refresh();
    }

    private void OnLog(LogEntry e) => Dispatcher.BeginInvoke(new Action(() =>
    {
        if (!ChkDebug.IsChecked.GetValueOrDefault() && e.Level == LogLevel.Debug) return;
        AppendLine(Format(e));
    }));

    private static string Format(LogEntry e)
    {
        var prefix = e.Level switch
        {
            LogLevel.Error => "[错误]",
            LogLevel.Warning => "[警告]",
            LogLevel.Debug => "[调试]",
            _ => "[信息]"
        };
        return $"[{e.Time:HH:mm:ss}] {prefix} [{e.Category}] {e.Message}";
    }

    private void AppendLine(string line)
    {
        TxtLog.AppendText(line + Environment.NewLine);
        if (ChkAutoScroll.IsChecked == true)
            TxtLog.ScrollToEnd();
    }

    private void Refresh()
    {
        TxtLog.Clear();
        foreach (var line in Logger.Instance.ReadRecent(800))
        {
            if (!ChkDebug.IsChecked.GetValueOrDefault() && line.Contains("[调试]")) continue;
            AppendLine(line);
        }
    }

    private void BtnRefresh_Click(object sender, RoutedEventArgs e) => Refresh();

    private void BtnOpenFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dir = Path.GetDirectoryName(Logger.Instance.GetTodayLogPath())!;
            Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
        }
        catch { }
    }

    private void ChkDebug_Changed(object sender, RoutedEventArgs e) => Refresh();
}
