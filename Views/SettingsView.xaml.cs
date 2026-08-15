using System.Windows;
using System.Windows.Controls;
using BackupTool.Models;

namespace BackupTool.Views;

public partial class SettingsView : UserControl
{
    private readonly MainWindow _window;

    public SettingsView(MainWindow window)
    {
        InitializeComponent();
        _window = window;
        Load();
    }

    private void Load()
    {
        var s = App.Orchestrator.Settings;
        SldConcurrent.Value = s.MaxConcurrentJobs;
        SldRetention.Value = s.RetentionCount;
        TxtDefaultDest.Text = s.DefaultDestination;
        ChkDark.IsChecked = s.DarkMode;
        ChkTray.IsChecked = s.MinimizeToTray;
        TxtConcurrent.Text = s.MaxConcurrentJobs.ToString();
        TxtRetention.Text = s.RetentionCount.ToString();
    }

    private void SldConcurrent_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TxtConcurrent != null) TxtConcurrent.Text = ((int)SldConcurrent.Value).ToString();
    }

    private void SldRetention_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TxtRetention != null) TxtRetention.Text = ((int)SldRetention.Value).ToString();
    }

    private void BtnBrowseDefault_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog { Title = "选择默认备份目标" };
        if (dlg.ShowDialog() == true) TxtDefaultDest.Text = dlg.FolderName;
    }

    private void ChkDark_Changed(object sender, RoutedEventArgs e)
    {
        // 实时提示：需要重启窗口以应用主题
    }

    private void BtnSave_Click(object sender, RoutedEventArgs e)
    {
        var s = App.Orchestrator.Settings;
        s.MaxConcurrentJobs = (int)SldConcurrent.Value;
        s.RetentionCount = (int)SldRetention.Value;
        s.DefaultDestination = TxtDefaultDest.Text;
        s.DarkMode = ChkDark.IsChecked == true;
        s.MinimizeToTray = ChkTray.IsChecked == true;
        App.Orchestrator.Persist();
        MessageBox.Show("设置已保存。", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
