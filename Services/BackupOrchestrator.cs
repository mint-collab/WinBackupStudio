using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using BackupTool.Core;
using BackupTool.Models;

namespace BackupTool.Services;

/// <summary>备份编排器：管理任务队列、优先级、并发、取消与进度回调到 UI。</summary>
public sealed class BackupOrchestrator : INotifyPropertyChanged
{
    private readonly JobRepository _repo;
    private readonly BackupEngine _engine = new();
    private readonly Logger _log = Logger.Instance;
    private readonly Dispatcher _dispatcher;
    private readonly SemaphoreSlim _slot;
    private readonly PriorityQueue<BackupJob, int> _queue = new();
    private readonly object _queueGate = new();
    private readonly AutoResetEvent _queueSignal = new(initialState: false);
    private readonly CancellationTokenSource _shutdownCts = new();
    private readonly Thread _worker;
    private readonly Dictionary<Guid, CancellationTokenSource> _cancelTokens = new();

    public ObservableCollection<BackupJob> Jobs { get; } = new();
    public AppSettings Settings { get; private set; }
    public Scheduler Scheduler { get; }

    public bool IsBusy => Jobs.Any(j => j.Status is BackupStatus.Running or BackupStatus.Queued);
    private int _activeCount;
    public int ActiveCount { get => _activeCount; private set { _activeCount = value; OnProp(); } }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action<BackupJob, Exception>? JobFailed;

    public BackupOrchestrator(JobRepository repo, Dispatcher dispatcher)
    {
        _repo = repo;
        _dispatcher = dispatcher;
        Settings = repo.LoadSettings();
        _slot = new SemaphoreSlim(Math.Max(1, Settings.MaxConcurrentJobs));
        foreach (var j in repo.LoadJobs()) Jobs.Add(j);

        Scheduler = new Scheduler(
            () => Jobs.Where(j => j.IsEnabled && j.Frequency != ScheduleFrequency.None),
            OnScheduledDue);

        _worker = new Thread(ProcessQueue) { IsBackground = true, Name = "BackupWorker" };
        _worker.Start();
    }

    private async Task OnScheduledDue(BackupJob job)
    {
        if (job.Status is BackupStatus.Running or BackupStatus.Queued) return;
        await _dispatcher.InvokeAsync(() => Enqueue(job));
    }

    /// <summary>入队任务。</summary>
    public void Enqueue(BackupJob job)
    {
        if (job.Status is BackupStatus.Running or BackupStatus.Queued) return;
        job.Status = BackupStatus.Queued;
        job.StatusMessage = "排队中…";
        lock (_queueGate)
        {
            // 优先级越高越先出：用负值让 PriorityQueue（最小堆）优先弹出高优先级
            _queue.Enqueue(job, -(int)job.Priority);
        }
        _queueSignal.Set();
        Persist();
    }

    public void Cancel(Guid jobId)
    {
        if (_cancelTokens.TryGetValue(jobId, out var cts))
        {
            cts.Cancel();
            _log.Info($"已请求取消任务 {jobId}", "Orchestrator");
        }
    }

    public void DeleteJob(BackupJob job)
    {
        Cancel(job.Id);
        Jobs.Remove(job);
        Persist();
    }

    public void SaveJob(BackupJob job)
    {
        var existing = Jobs.FirstOrDefault(j => j.Id == job.Id);
        if (existing == null) Jobs.Add(job);
        else
        {
            int idx = Jobs.IndexOf(existing);
            Jobs[idx] = job;
        }
        Persist();
    }

    public void Persist()
    {
        try { _repo.SaveJobs(Jobs); _repo.SaveSettings(Settings); }
        catch (Exception ex) { _log.Error("持久化失败", "Orchestrator", ex); }
    }

    private void ProcessQueue()
    {
        var handles = new[] { _queueSignal, _shutdownCts.Token.WaitHandle };
        while (!_shutdownCts.IsCancellationRequested)
        {
            BackupJob? job = null;
            lock (_queueGate)
            {
                if (_queue.Count > 0) _queue.TryDequeue(out job, out _);
            }
            if (job == null)
            {
                WaitHandle.WaitAny(handles, TimeSpan.FromSeconds(30));
                continue;
            }

            try { _slot.Wait(_shutdownCts.Token); }
            catch { break; }

            var cts = CancellationTokenSource.CreateLinkedTokenSource(_shutdownCts.Token);
            _cancelTokens[job.Id] = cts;
            ActiveCount++;

            Task.Run(async () =>
            {
                try
                {
                    await RunJobAsync(job, cts.Token);
                }
                catch (OperationCanceledException)
                {
                    _dispatcher.Invoke(() =>
                    {
                        job.Status = BackupStatus.Cancelled;
                        job.StatusMessage = "已取消";
                    });
                    _log.Warn($"任务已取消：{job.Name}", job.Name);
                }
                catch (Exception ex)
                {
                    _dispatcher.Invoke(() =>
                    {
                        job.Status = BackupStatus.Failed;
                        job.StatusMessage = "失败：" + ex.Message;
                    });
                    _log.Error($"任务失败：{job.Name}", job.Name, ex);
                    JobFailed?.Invoke(job, ex);
                }
                finally
                {
                    _cancelTokens.Remove(job.Id);
                    _slot.Release();
                    ActiveCount--;
                    _dispatcher.Invoke(Persist);
                }
            }, cts.Token);
        }
    }

    private async Task RunJobAsync(BackupJob job, CancellationToken ct)
    {
        var progress = new Progress<BackupProgressInfo>(p =>
        {
            _dispatcher.BeginInvoke(new Action(() =>
            {
                job.Progress = p.Percent;
                job.StatusMessage = $"{p.CurrentFile}  ({p.FilesProcessed}/{p.TotalFiles})";
            }));
        });

        await _dispatcher.InvokeAsync(() =>
        {
            job.Status = BackupStatus.Running;
            job.Progress = 0;
            job.StatusMessage = "初始化…";
        });

        await _engine.RunAsync(job, progress, ct);

        // 备份后验证
        if (job.VerifyAfterBackup && !string.IsNullOrEmpty(job.Destination))
        {
            var archive = job.LastAnyArchiveName;
            if (!string.IsNullOrEmpty(archive))
            {
                await _dispatcher.InvokeAsync(() =>
                {
                    job.Status = BackupStatus.Verifying;
                    job.StatusMessage = "验证中…";
                });
                var verifier = new BackupVerifier();
                var vProgress = new Progress<int>(p => _dispatcher.BeginInvoke(new Action(() =>
                {
                    job.Progress = p;
                })));
                var res = await verifier.VerifyAsync(
                    Path.Combine(job.Destination, archive), job.Password, false, vProgress, ct);
                if (!res.Success)
                {
                    _log.Warn($"验证未通过：{res.Message}", job.Name);
                    await _dispatcher.InvokeAsync(() => job.StatusMessage = "验证未通过：" + res.Message);
                }
            }
        }

        Scheduler.RefreshNextRun(job);
    }

    private void OnProp([System.Runtime.CompilerServices.CallerMemberName] string? n = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));

    public void Shutdown()
    {
        _shutdownCts.Cancel();
        _queueSignal.Set();
        Scheduler.Dispose();
        Persist();
    }
}
