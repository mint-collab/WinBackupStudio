using System.Windows;

namespace BackupTool;

public partial class App : Application
{
    public static Services.BackupOrchestrator Orchestrator { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var repo = new Services.JobRepository();
        Orchestrator = new Services.BackupOrchestrator(repo, Current.Dispatcher);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Orchestrator?.Shutdown();
        base.OnExit(e);
    }
}
