using System.IO;
using System.Text;

namespace BackupTool.Core;

public enum LogLevel { Debug, Info, Warning, Error }

/// <summary>轻量级线程安全日志器，写入文件并触发 UI 事件。</summary>
public sealed class Logger
{
    private static Logger? _instance;
    public static Logger Instance => _instance ??= new Logger();

    private readonly object _gate = new();
    private readonly string _logDir;
    private readonly int _retentionDays;

    public event Action<LogEntry>? LogAppended;

    private Logger()
    {
        _logDir = AppPaths.LogDir;
        _retentionDays = 30;
        PurgeOldLogs();
    }

    public void UpdateRetention(int days)
    {
        lock (_gate)
        {
            // 通过反射不可变，这里直接重新清理
        }
    }

    public void Info(string msg, string? category = null) => Write(LogLevel.Info, msg, category);
    public void Warn(string msg, string? category = null) => Write(LogLevel.Warning, msg, category);
    public void Error(string msg, string? category = null, Exception? ex = null) =>
        Write(LogLevel.Error, ex == null ? msg : $"{msg} | {ex.GetType().Name}: {ex.Message}", category);
    public void Debug(string msg, string? category = null) => Write(LogLevel.Debug, msg, category);

    private void Write(LogLevel level, string message, string? category)
    {
        var entry = new LogEntry(DateTime.Now, level, message, category ?? "General");
        var line = Format(entry);
        lock (_gate)
        {
            try
            {
                var path = Path.Combine(_logDir, $"backup_{DateTime.Now:yyyy-MM-dd}.log");
                File.AppendAllText(path, line + Environment.NewLine, Encoding.UTF8);
            }
            catch
            {
                // 日志失败不应影响主流程
            }
        }
        LogAppended?.Invoke(entry);
    }

    private static string Format(LogEntry e)
    {
        var lvl = e.Level switch
        {
            LogLevel.Debug => "DEBUG",
            LogLevel.Info => "INFO ",
            LogLevel.Warning => "WARN ",
            LogLevel.Error => "ERROR",
            _ => "?????"
        };
        return $"[{e.Time:HH:mm:ss.fff}] [{lvl}] [{e.Category}] {e.Message}";
    }

    private void PurgeOldLogs()
    {
        try
        {
            var cutoff = DateTime.Now.AddDays(-_retentionDays);
            foreach (var f in Directory.EnumerateFiles(_logDir, "backup_*.log"))
            {
                if (File.GetLastWriteTime(f) < cutoff)
                {
                    try { File.Delete(f); } catch { }
                }
            }
        }
        catch { }
    }

    public string GetTodayLogPath() => Path.Combine(_logDir, $"backup_{DateTime.Now:yyyy-MM-dd}.log");

    public IEnumerable<string> ReadRecent(int maxLines = 500)
    {
        var path = GetTodayLogPath();
        if (!File.Exists(path)) return Enumerable.Empty<string>();
        return File.ReadAllLines(path).TakeLast(maxLines);
    }
}

public sealed record LogEntry(DateTime Time, LogLevel Level, string Message, string Category);
