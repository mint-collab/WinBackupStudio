using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace BackupTool.Models;

/// <summary>全局应用设置</summary>
public sealed class AppSettings : INotifyPropertyChanged
{
    private int _maxConcurrentJobs = 1;
    private bool _minimizeToTray = true;
    private bool _darkMode = true;
    private int _retentionCount = 10;
    private string _defaultDestination = string.Empty;

    public int MaxConcurrentJobs
    {
        get => _maxConcurrentJobs;
        set => SetField(ref _maxConcurrentJobs, Math.Clamp(value, 1, 4));
    }

    public bool MinimizeToTray
    {
        get => _minimizeToTray;
        set => SetField(ref _minimizeToTray, value);
    }

    public bool DarkMode
    {
        get => _darkMode;
        set => SetField(ref _darkMode, value);
    }

    /// <summary>每个任务保留的归档份数（0=不限制）</summary>
    public int RetentionCount
    {
        get => _retentionCount;
        set => SetField(ref _retentionCount, Math.Max(0, value));
    }

    public string DefaultDestination
    {
        get => _defaultDestination;
        set => SetField(ref _defaultDestination, value);
    }

    /// <summary>日志保留天数</summary>
    public int LogRetentionDays { get; set; } = 30;

    public event PropertyChangedEventHandler? PropertyChanged;
    private void SetField<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}

/// <summary>备份归档清单（每个归档文件附带的元数据）</summary>
public sealed class BackupManifest
{
    public string ArchiveName { get; set; } = string.Empty;
    public Guid JobId { get; set; }
    public string JobName { get; set; } = string.Empty;
    public BackupType Type { get; set; }
    public DateTime CreatedAt { get; set; }
    public string ParentArchive { get; set; } = string.Empty; // 增量/差异的基准
    public bool Encrypted { get; set; }
    public bool Compressed { get; set; }
    public List<ManifestEntry> Entries { get; set; } = new();
}

public sealed class ManifestEntry
{
    public string RelativePath { get; set; } = string.Empty;
    public long Size { get; set; }
    public DateTime LastWrite { get; set; }
    public string Sha256 { get; set; } = string.Empty;
}
