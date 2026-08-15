using System.ComponentModel;
using System.Windows.Media;
using BackupTool.Models;
using BackupTool.Core;

namespace BackupTool.ViewModels;

/// <summary>用于在列表中展示一个备份任务（监听底层 BackupJob 属性变化）。</summary>
public sealed class JobViewModel : ViewModelBase
{
    public BackupJob Job { get; }
    public JobViewModel(BackupJob job)
    {
        Job = job;
        job.PropertyChanged += (_, _) => Refresh();
        Refresh();
    }

    public string Name => Job.Name;
    public string StatusMessage => Job.StatusMessage;
    public int Progress => Job.Progress;

    public string StatusText => Job.Status switch
    {
        BackupStatus.Idle => "空闲",
        BackupStatus.Queued => "排队",
        BackupStatus.Running => "运行中",
        BackupStatus.Paused => "已暂停",
        BackupStatus.Completed => "已完成",
        BackupStatus.Failed => "失败",
        BackupStatus.Cancelled => "已取消",
        BackupStatus.Verifying => "验证中",
        _ => Job.Status.ToString()
    };

    public string TypeText => Job.Type switch
    {
        BackupType.Full => "完整备份",
        BackupType.Incremental => "增量备份",
        BackupType.Differential => "差异备份",
        BackupType.Selective => "选择性备份",
        _ => Job.Type.ToString()
    };

    public string ProgressText => Job.Status is BackupStatus.Running or BackupStatus.Verifying
        ? $"{Job.Progress}%"
        : (Job.LastRun?.ToString("yyyy-MM-dd HH:mm") ?? "未运行");

    public string SizeText => Job.LastSizeBytes > 0
        ? $"大小 {BackupEngine.FormatBytes(Job.LastSizeBytes)}"
        : "";

    public string SourceSummary => $"源 {Job.Sources.Count} 项";

    public string NextRunText
    {
        get
        {
            if (Job.Frequency == Models.ScheduleFrequency.None) return "手动";
            return Job.NextRun.HasValue ? $"下次 {Job.NextRun:MM-dd HH:mm}" : "待调度";
        }
    }

    public Brush BadgeColor => Job.Status switch
    {
        BackupStatus.Completed => new SolidColorBrush(Color.FromRgb(0x6B, 0xCB, 0x77)),
        BackupStatus.Running => new SolidColorBrush(Color.FromRgb(0x4D, 0x96, 0xFF)),
        BackupStatus.Verifying => new SolidColorBrush(Color.FromRgb(0x4D, 0x96, 0xFF)),
        BackupStatus.Queued => new SolidColorBrush(Color.FromRgb(0xFF, 0xD9, 0x3D)),
        BackupStatus.Failed => new SolidColorBrush(Color.FromRgb(0xFF, 0x6B, 0x6B)),
        BackupStatus.Cancelled => new SolidColorBrush(Color.FromRgb(0x8A, 0x8A, 0x8A)),
        _ => new SolidColorBrush(Color.FromRgb(0x8A, 0x8A, 0x8A))
    };

    public void Refresh()
    {
        OnProp(nameof(Name));
        OnProp(nameof(StatusMessage));
        OnProp(nameof(Progress));
        OnProp(nameof(StatusText));
        OnProp(nameof(TypeText));
        OnProp(nameof(ProgressText));
        OnProp(nameof(SizeText));
        OnProp(nameof(SourceSummary));
        OnProp(nameof(NextRunText));
        OnProp(nameof(BadgeColor));
    }
}
