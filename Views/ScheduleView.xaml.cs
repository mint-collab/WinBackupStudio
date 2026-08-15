using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using BackupTool.Models;

namespace BackupTool.Views;

public partial class ScheduleView : UserControl
{
    private readonly MainWindow _window;
    private readonly ObservableCollection<SchedRow> _rows = new();

    public ScheduleView(MainWindow window)
    {
        InitializeComponent();
        _window = window;
        SchedList.ItemsSource = _rows;
        Load();
    }

    public void Load()
    {
        _rows.Clear();
        foreach (var j in App.Orchestrator.Jobs)
        {
            App.Orchestrator.Scheduler.RefreshNextRun(j);
            _rows.Add(new SchedRow(j));
        }
        TxtEmpty.Visibility = _rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void BtnEdit_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is BackupJob job)
        {
            _window.SelectNav("newjob");
            if (_window.ContentHost.Content is NewJobView njv) njv.LoadForEdit(job);
        }
    }

    private void Chk_Changed(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox cb && cb.Tag is BackupJob job)
        {
            job.IsEnabled = cb.IsChecked == true;
            App.Orchestrator.Scheduler.RefreshNextRun(job);
            App.Orchestrator.Persist();
        }
    }

    public sealed class SchedRow : INotifyPropertyChanged
    {
        private readonly BackupJob _j;
        public SchedRow(BackupJob j)
        {
            _j = j;
            _j.PropertyChanged += (_, _) => Refresh();
            Refresh();
        }
        public BackupJob Job => _j;
        public string Name => _j.Name;
        public bool IsEnabled { get => _j.IsEnabled; set { _j.IsEnabled = value; Refresh(); } }
        public string FreqText => _j.Frequency switch
        {
            ScheduleFrequency.None => "手动",
            ScheduleFrequency.Once => "仅一次",
            ScheduleFrequency.Hourly => "每小时",
            ScheduleFrequency.Daily => "每天 " + _j.ScheduleTime.ToString("HH:mm"),
            ScheduleFrequency.Weekly => "每周" + WeekText(_j.DayOfWeek) + " " + _j.ScheduleTime.ToString("HH:mm"),
            ScheduleFrequency.Monthly => "每月" + _j.DayOfMonth + "日 " + _j.ScheduleTime.ToString("HH:mm"),
            _ => ""
        };
        public string NextRunText => _j.Frequency == ScheduleFrequency.None ? "手动运行" :
            (_j.NextRun.HasValue ? $"下次运行：{_j.NextRun:yyyy-MM-dd HH:mm}" : "待计算");
        public string LastRunText => _j.LastRun.HasValue ? $"上次运行：{_j.LastRun:yyyy-MM-dd HH:mm}" : "从未运行";

        private static string WeekText(int d) => d switch
        { 0 => "日", 1 => "一", 2 => "二", 3 => "三", 4 => "四", 5 => "五", 6 => "六", _ => "" };

        public event PropertyChangedEventHandler? PropertyChanged;
        private void Refresh() { PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("")); }
    }
}
