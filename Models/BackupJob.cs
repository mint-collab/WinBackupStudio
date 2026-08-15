using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace BackupTool.Models;

/// <summary>备份任务定义</summary>
public sealed class BackupJob : INotifyPropertyChanged
{
    private string _name = string.Empty;
    private BackupType _type = BackupType.Full;
    private JobPriority _priority = JobPriority.Normal;
    private BackupStatus _status = BackupStatus.Idle;
    private int _progress;
    private string _statusMessage = string.Empty;
    private DateTime? _lastRun;
    private DateTime? _nextRun;
    private long _lastSizeBytes;
    private bool _isEnabled = true;

    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name
    {
        get => _name;
        set => SetField(ref _name, value);
    }

    public BackupType Type
    {
        get => _type;
        set => SetField(ref _type, value);
    }

    public JobPriority Priority
    {
        get => _priority;
        set => SetField(ref _priority, value);
    }

    /// <summary>需要备份的源路径集合</summary>
    public ObservableCollection<string> Sources { get; set; } = new();

    /// <summary>选择性备份时被勾选的文件相对路径（相对首个源）</summary>
    public ObservableCollection<string> SelectedFiles { get; set; } = new();

    /// <summary>备份目标目录</summary>
    public string Destination { get; set; } = string.Empty;

    /// <summary>是否启用压缩</summary>
    public bool EnableCompression { get; set; } = true;

    /// <summary>是否启用加密</summary>
    public bool EnableEncryption { get; set; }

    public CompressionLevel CompressionLevel { get; set; } = CompressionLevel.Optimal;

    /// <summary>加密口令（运行期内存中，不持久化明文）</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? Password { get; set; }

    public bool VerifyAfterBackup { get; set; } = true;

    // 调度
    public ScheduleFrequency Frequency { get; set; } = ScheduleFrequency.None;
    public DateTime ScheduleTime { get; set; } = DateTime.Now;
    /// <summary>周调度时的星期（0=周日）</summary>
    public int DayOfWeek { get; set; } = 1;
    /// <summary>月调度时的日期</summary>
    public int DayOfMonth { get; set; } = 1;

    public bool IsEnabled
    {
        get => _isEnabled;
        set => SetField(ref _isEnabled, value);
    }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    // 运行期状态
    public BackupStatus Status
    {
        get => _status;
        set => SetField(ref _status, value);
    }

    public int Progress
    {
        get => _progress;
        set => SetField(ref _progress, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetField(ref _statusMessage, value);
    }

    public DateTime? LastRun
    {
        get => _lastRun;
        set => SetField(ref _lastRun, value);
    }

    public DateTime? NextRun
    {
        get => _nextRun;
        set => SetField(ref _nextRun, value);
    }

    public long LastSizeBytes
    {
        get => _lastSizeBytes;
        set => SetField(ref _lastSizeBytes, value);
    }

    /// <summary>上一次完整备份的目录名（用于差异/增量基准）</summary>
    public string? LastFullArchiveName { get; set; }
    public string? LastAnyArchiveName { get; set; }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public BackupJob Clone()
    {
        var clone = new BackupJob
        {
            Id = Id,
            Name = Name,
            Type = Type,
            Priority = Priority,
            Destination = Destination,
            EnableCompression = EnableCompression,
            EnableEncryption = EnableEncryption,
            CompressionLevel = CompressionLevel,
            Password = Password,
            VerifyAfterBackup = VerifyAfterBackup,
            Frequency = Frequency,
            ScheduleTime = ScheduleTime,
            DayOfWeek = DayOfWeek,
            DayOfMonth = DayOfMonth,
            IsEnabled = IsEnabled,
            CreatedAt = CreatedAt,
            LastFullArchiveName = LastFullArchiveName,
            LastAnyArchiveName = LastAnyArchiveName
        };
        foreach (var s in Sources) clone.Sources.Add(s);
        foreach (var s in SelectedFiles) clone.SelectedFiles.Add(s);
        return clone;
    }
}
