using System.Windows;
using System.Windows.Interop;
using BackupTool.Interop;
using BackupTool.Services;
using BackupTool.Views;

namespace BackupTool;

public partial class MainWindow : Window
{
    private DashboardView? _dashboard;
    private NewJobView? _newJob;
    private RestoreView? _restore;
    private ScheduleView? _schedule;
    private LogsView? _logs;
    private SettingsView? _settings;
    private HelpView? _help;

    public BackupOrchestrator Orchestrator => App.Orchestrator;

    public MainWindow()
    {
        InitializeComponent();
        NavigateTo("dashboard");
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        Win11.ApplyBackdrop(this, Orchestrator.Settings.DarkMode);
    }

    private void Nav_Changed(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe) return;
        if (fe.Tag is string tag) NavigateTo(tag);
    }

    public void NavigateTo(string tag)
    {
        ContentHost.Content = tag switch
        {
            "dashboard" => _dashboard ??= new DashboardView(this),
            "newjob" => _newJob ??= new NewJobView(this),
            "restore" => _restore ??= new RestoreView(this),
            "schedule" => _schedule ??= new ScheduleView(this),
            "logs" => _logs ??= new LogsView(this),
            "settings" => _settings ??= new SettingsView(this),
            "help" => _help ??= new HelpView(),
            _ => _dashboard
        };
    }

    public void SelectNav(string tag)
    {
        foreach (var rb in new[] { NavDashboard, NavNewJob, NavRestore, NavSchedule, NavLogs, NavSettings, NavHelp })
        {
            if (rb.Tag as string == tag) rb.IsChecked = true;
        }
        NavigateTo(tag);
    }
}
