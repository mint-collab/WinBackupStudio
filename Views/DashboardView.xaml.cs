using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using BackupTool.Models;
using BackupTool.ViewModels;

namespace BackupTool.Views;

public partial class DashboardView : UserControl
{
    private readonly MainWindow _window;
    private readonly ObservableCollection<JobViewModel> _views = new();
    private readonly DispatcherTimer _refreshTimer;

    public DashboardView(MainWindow window)
    {
        InitializeComponent();
        _window = window;
        JobsList.ItemsSource = _views;
        LoadJobs();

        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _refreshTimer.Tick += (_, _) => UpdateStats();
        _refreshTimer.Start();

        App.Orchestrator.Jobs.CollectionChanged += (_, _) => LoadJobs();
        UpdateStats();
    }

    private void LoadJobs()
    {
        _views.Clear();
        foreach (var j in App.Orchestrator.Jobs) _views.Add(new JobViewModel(j));
        TxtEmpty.Visibility = _views.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateStats();
    }

    private void UpdateStats()
    {
        var jobs = App.Orchestrator.Jobs;
        StatTotal.Text = jobs.Count.ToString();
        StatCompleted.Text = jobs.Count(j => j.Status == BackupStatus.Completed).ToString();
        StatRunning.Text = jobs.Count(j => j.Status is BackupStatus.Running or BackupStatus.Queued or BackupStatus.Verifying).ToString();
        StatFailed.Text = jobs.Count(j => j.Status == BackupStatus.Failed).ToString();
        foreach (var v in _views) v.Refresh();
    }

    private void BtnNew_Click(object sender, RoutedEventArgs e) => _window.SelectNav("newjob");

    private void BtnRun_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is BackupJob job)
        {
            if (job.Type == BackupType.Selective)
            {
                var dlg = new Microsoft.Win32.OpenFileDialog
                {
                    Multiselect = true,
                    Title = "选择要备份的文件（选择性备份）"
                };
                if (dlg.ShowDialog() != true) return;
                job.SelectedFiles.Clear();
                foreach (var f in dlg.FileNames) job.SelectedFiles.Add(f);
            }
            App.Orchestrator.Enqueue(job);
        }
    }

    private void BtnEdit_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is BackupJob job)
        {
            _window.SelectNav("newjob");
            if (_window.ContentHost.Content is NewJobView njv) njv.LoadForEdit(job);
        }
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is BackupJob job)
        {
            if (job.Status is BackupStatus.Running or BackupStatus.Queued)
                App.Orchestrator.Cancel(job.Id);
        }
    }

    private void BtnDelete_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is BackupJob job)
        {
            var r = MessageBox.Show($"确定删除任务「{job.Name}」吗？此操作不会删除已生成的归档文件。",
                "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (r == MessageBoxResult.Yes)
            {
                App.Orchestrator.DeleteJob(job);
                LoadJobs();
            }
        }
    }
}
