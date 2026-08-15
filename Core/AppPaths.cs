using System.IO;

namespace BackupTool.Core;

/// <summary>解析可写的数据/日志目录，优先 LocalApplicationData，
/// 不可写时回退到可执行文件旁的 portable 目录。</summary>
public static class AppPaths
{
    public static string DataDir { get; } = Resolve("Data");
    public static string LogDir { get; } = Resolve("Logs");

    private static string Resolve(string sub)
    {
        // 1. 首选：用户 LocalApplicationData
        var primary = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WinBackupStudio", sub);
        if (TryEnsure(primary)) return primary;

        // 2. 回退：可执行文件旁的 portable 目录
        var exeDir = AppContext.BaseDirectory;
        var fallback = Path.Combine(exeDir, "portable", sub);
        TryEnsure(fallback);
        return fallback;
    }

    private static bool TryEnsure(string dir)
    {
        try
        {
            Directory.CreateDirectory(dir);
            // 探测可写性
            var probe = Path.Combine(dir, $".wbs_probe_{Guid.NewGuid():N}");
            File.WriteAllText(probe, "1");
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
