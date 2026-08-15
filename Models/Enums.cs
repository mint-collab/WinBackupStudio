namespace BackupTool.Models;

/// <summary>备份类型</summary>
public enum BackupType
{
    /// <summary>完整备份：备份全部选定内容</summary>
    Full,
    /// <summary>增量备份：仅备份自上次任意备份后变化的文件</summary>
    Incremental,
    /// <summary>差异备份：仅备份自上次完整备份后变化的文件</summary>
    Differential,
    /// <summary>选择性备份：仅备份用户在界面中勾选的文件/文件夹</summary>
    Selective
}

/// <summary>任务优先级</summary>
public enum JobPriority
{
    Low = 0,
    Normal = 1,
    High = 2,
    Critical = 3
}

/// <summary>任务状态</summary>
public enum BackupStatus
{
    Idle,
    Queued,
    Running,
    Paused,
    Completed,
    Failed,
    Cancelled,
    Verifying
}

/// <summary>调度频率</summary>
public enum ScheduleFrequency
{
    None,
    Once,
    Hourly,
    Daily,
    Weekly,
    Monthly
}

/// <summary>压缩级别</summary>
public enum CompressionLevel
{
    None = 0,
    Fastest = 1,
    Optimal = 2,
    SmallestSize = 3
}
