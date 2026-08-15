using System.Threading;
using BackupTool.Models;

namespace BackupTool.Core;

/// <summary>定时调度器：每分钟检查到点任务并触发回调。</summary>
public sealed class Scheduler : IDisposable
{
    private readonly Logger _log = Logger.Instance;
    private readonly Timer _timer;
    private readonly Func<BackupJob, Task> _onDue;
    private readonly Func<IEnumerable<BackupJob>> _getJobs;
    private bool _running = true;

    public Scheduler(Func<IEnumerable<BackupJob>> getJobs, Func<BackupJob, Task> onDue)
    {
        _getJobs = getJobs;
        _onDue = onDue;
        _timer = new Timer(Tick, null, TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(1));
        _log.Info("调度器已启动。", "Scheduler");
    }

    private async void Tick(object? _)
    {
        if (!_running) return;
        try
        {
            var now = DateTime.Now;
            foreach (var job in _getJobs())
            {
                if (!job.IsEnabled) continue;
                if (job.Frequency == ScheduleFrequency.None) continue;
                if (job.Status is BackupStatus.Running or BackupStatus.Queued) continue;

                if (IsDue(job, now))
                {
                    job.NextRun = ComputeNext(job, now);
                    _log.Info($"调度触发任务：{job.Name}", "Scheduler");
                    await _onDue(job);
                }
            }
        }
        catch (Exception ex)
        {
            _log.Error("调度器异常", "Scheduler", ex);
        }
    }

    public static bool IsDue(BackupJob job, DateTime now)
    {
        if (job.LastRun is { } last)
        {
            // 已运行过，按下次计划时间判断
            var next = ComputeNext(job, last);
            return now >= next;
        }
        // 从未运行：按 ScheduleTime 判断首次
        return now >= job.ScheduleTime;
    }

    public static DateTime? ComputeNext(BackupJob job, DateTime from)
    {
        return job.Frequency switch
        {
            ScheduleFrequency.Once => null,
            ScheduleFrequency.Hourly => from.AddHours(1),
            ScheduleFrequency.Daily => from.Date.AddDays(1).Add(job.ScheduleTime.TimeOfDay),
            ScheduleFrequency.Weekly => NextWeekday(from, job.DayOfWeek, job.ScheduleTime),
            ScheduleFrequency.Monthly => NextMonthDay(from, job.DayOfMonth, job.ScheduleTime),
            _ => null
        };
    }

    private static DateTime NextWeekday(DateTime from, int dow, DateTime time)
    {
        var d = from.Date;
        for (int i = 1; i <= 7; i++)
        {
            d = d.AddDays(1);
            if ((int)d.DayOfWeek == dow) return d.Add(time.TimeOfDay);
        }
        return from.AddDays(7);
    }

    private static DateTime NextMonthDay(DateTime from, int day, DateTime time)
    {
        var d = from.Date;
        for (int i = 1; i <= 31; i++)
        {
            d = d.AddDays(1);
            if (d.Day == day) return d.Add(time.TimeOfDay);
        }
        return from.AddMonths(1);
    }

    public void RefreshNextRun(BackupJob job)
    {
        var next = ComputeNext(job, job.LastRun ?? DateTime.Now);
        job.NextRun = job.Frequency == ScheduleFrequency.Once
            ? (job.LastRun == null ? job.ScheduleTime : null)
            : next;
    }

    public void Dispose()
    {
        _running = false;
        _timer.Dispose();
        _log.Info("调度器已停止。", "Scheduler");
    }
}
