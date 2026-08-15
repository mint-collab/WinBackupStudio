using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using BackupTool.Models;
using Microsoft.Win32;

namespace BackupTool.Views;

public partial class NewJobView : UserControl
{
    private readonly MainWindow _window;
    private readonly ObservableCollection<string> _sources = new();
    private BackupJob? _editing;
    private bool _isSelectiveMode;

    public NewJobView(MainWindow window)
    {
        InitializeComponent();
        _window = window;
        LstSources.ItemsSource = _sources;
        for (int d = 1; d <= 28; d++) CmbDom.Items.Add(new ComboBoxItem { Content = d.ToString() + " 日", Tag = d });
        CmbType.SelectedIndex = 0;
        UpdateTypeHint();
    }

    private void UpdateTypeHint()
    {
        TxtTypeHint.Text = _isSelectiveMode
            ? "选择性备份：仅备份你勾选的文件，适合只备份少量重要文件。"
            : CmbType.SelectedIndex switch
            {
                0 => "完整备份：备份所有选定内容，作为增量/差异备份的基准。",
                1 => "增量备份：仅备份自上次任意备份后变化的文件，速度快、体积小。",
                2 => "差异备份：仅备份自上次完整备份后变化的文件，恢复只需两个归档。",
                _ => ""
            };
        TxtSelectiveHint.Visibility = _isSelectiveMode ? Visibility.Visible : Visibility.Collapsed;
    }

    public void LoadForEdit(BackupJob job)
    {
        _editing = job;
        TxtName.Text = job.Name;
        SelectComboByTag(CmbType, job.Type.ToString());
        SelectComboByTag(CmbPriority, job.Priority.ToString());
        _sources.Clear();
        foreach (var s in job.Sources) _sources.Add(s);
        TxtDestination.Text = job.Destination;
        ChkCompress.IsChecked = job.EnableCompression;
        SelectComboByTag(CmbLevel, job.CompressionLevel.ToString());
        ChkEncrypt.IsChecked = job.EnableEncryption;
        if (job.EnableEncryption)
        {
            PnlPassword.Visibility = Visibility.Visible;
            TxtPassword.Password = job.Password ?? "";
            TxtPasswordConfirm.Password = job.Password ?? "";
        }
        ChkVerify.IsChecked = job.VerifyAfterBackup;
        SelectComboByTag(CmbFreq, job.Frequency.ToString());
        TxtTime.Text = job.ScheduleTime.ToString("HH:mm");
        if (job.Frequency == ScheduleFrequency.Weekly) SelectComboByTag(CmbDow, job.DayOfWeek.ToString());
        if (job.Frequency == ScheduleFrequency.Monthly) SelectComboByTag(CmbDom, job.DayOfMonth.ToString());
        CmbFreq_Changed(this, null!);
        ChkCompress_Changed(this, null!);
        ChkEncrypt_Changed(this, null!);
        BtnSave.Content = "保存修改";
    }

    private static void SelectComboByTag(ComboBox cb, string tag)
    {
        foreach (var item in cb.Items)
        {
            if (item is ComboBoxItem ci && ci.Tag?.ToString() == tag)
            {
                cb.SelectedItem = ci;
                return;
            }
        }
    }

    private void CmbType_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (CmbType.SelectedItem is ComboBoxItem ci)
            _isSelectiveMode = ci.Tag?.ToString() == "Selective";
        UpdateTypeHint();
    }

    private void BtnAddFolder_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog { Title = "选择要备份的文件夹" };
        if (dlg.ShowDialog() == true) _sources.Add(dlg.FolderName);
    }

    private void BtnAddFile_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Multiselect = true, Title = "选择要备份的文件" };
        if (dlg.ShowDialog() == true)
            foreach (var f in dlg.FileNames) _sources.Add(f);
    }

    private void BtnRemoveSource_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string s) _sources.Remove(s);
    }

    private void BtnBrowseDest_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog { Title = "选择备份目标文件夹" };
        if (dlg.ShowDialog() == true) TxtDestination.Text = dlg.FolderName;
    }

    private void ChkCompress_Changed(object sender, RoutedEventArgs e)
    {
        if (CmbLevel != null) CmbLevel.IsEnabled = ChkCompress.IsChecked == true;
    }

    private void ChkEncrypt_Changed(object sender, RoutedEventArgs e)
    {
        if (PnlPassword != null)
            PnlPassword.Visibility = ChkEncrypt.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private void CmbFreq_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (CmbFreq == null || PnlWeekly == null) return;
        var tag = (CmbFreq.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        PnlWeekly.Visibility = tag == "Weekly" ? Visibility.Visible : Visibility.Collapsed;
        PnlMonthly.Visibility = tag == "Monthly" ? Visibility.Visible : Visibility.Collapsed;
        TxtTime.IsEnabled = tag is "Once" or "Hourly" or "Daily" or "Weekly" or "Monthly";
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e) => _window.SelectNav("dashboard");

    private void BtnSave_Click(object sender, RoutedEventArgs e)
    {
        // 校验
        if (string.IsNullOrWhiteSpace(TxtName.Text))
        { MessageBox.Show("请输入任务名称。", "提示"); return; }
        if (_sources.Count == 0)
        { MessageBox.Show("请至少添加一个备份源。", "提示"); return; }
        if (string.IsNullOrWhiteSpace(TxtDestination.Text))
        { MessageBox.Show("请选择备份目标。", "提示"); return; }

        string? pwd = null;
        if (ChkEncrypt.IsChecked == true)
        {
            if (string.IsNullOrEmpty(TxtPassword.Password))
            { MessageBox.Show("请输入加密口令。", "提示"); return; }
            if (TxtPassword.Password != TxtPasswordConfirm.Password)
            { MessageBox.Show("两次输入的口令不一致。", "提示"); return; }
            pwd = TxtPassword.Password;
        }

        var job = _editing ?? new BackupJob();
        job.Name = TxtName.Text.Trim();
        job.Type = ParseEnum<BackupType>((CmbType.SelectedItem as ComboBoxItem)?.Tag);
        job.Priority = ParseEnum<JobPriority>((CmbPriority.SelectedItem as ComboBoxItem)?.Tag);
        job.Sources.Clear();
        foreach (var s in _sources) job.Sources.Add(s);
        job.Destination = TxtDestination.Text.Trim();
        job.EnableCompression = ChkCompress.IsChecked == true;
        job.CompressionLevel = ParseEnum<CompressionLevel>((CmbLevel.SelectedItem as ComboBoxItem)?.Tag);
        job.EnableEncryption = ChkEncrypt.IsChecked == true;
        job.Password = pwd;
        job.VerifyAfterBackup = ChkVerify.IsChecked == true;
        job.Frequency = ParseEnum<ScheduleFrequency>((CmbFreq.SelectedItem as ComboBoxItem)?.Tag);
        if (TimeSpan.TryParse(TxtTime.Text, out var ts))
            job.ScheduleTime = DateTime.Today + ts;
        if (job.Frequency == ScheduleFrequency.Weekly)
            job.DayOfWeek = int.Parse((CmbDow.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "1");
        if (job.Frequency == ScheduleFrequency.Monthly)
            job.DayOfMonth = int.Parse((CmbDom.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "1");

        // 校验增量/差异是否具备基准
        if (job.Type is BackupType.Incremental or BackupType.Differential
            && string.IsNullOrEmpty(job.LastFullArchiveName))
        {
            var r = MessageBox.Show(
                "当前任务尚无完整备份基准，首次运行将自动转为完整备份。是否继续？",
                "提示", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (r != MessageBoxResult.Yes) return;
        }

        App.Orchestrator.SaveJob(job);
        App.Orchestrator.Scheduler.RefreshNextRun(job);
        _editing = null;
        // 重置表单
        ResetForm();
        MessageBox.Show("任务已保存。", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
        _window.SelectNav("dashboard");
    }

    private void ResetForm()
    {
        TxtName.Text = "";
        _sources.Clear();
        TxtDestination.Text = "";
        TxtPassword.Password = "";
        TxtPasswordConfirm.Password = "";
        ChkEncrypt.IsChecked = false;
        BtnSave.Content = "保存任务";
    }

    private static T ParseEnum<T>(object? tag) where T : struct =>
        Enum.TryParse<T>(tag?.ToString() ?? "", out var v) ? v : default;
}
