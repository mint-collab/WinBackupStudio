using System.IO;
using System.Text.Json;
using BackupTool.Core;
using BackupTool.Models;

namespace BackupTool.Services;

/// <summary>任务与设置的 JSON 持久化。</summary>
public sealed class JobRepository
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly string _dataDir;
    private readonly string _jobsFile;
    private readonly string _settingsFile;

    public JobRepository()
    {
        _dataDir = AppPaths.DataDir;
        _jobsFile = Path.Combine(_dataDir, "jobs.json");
        _settingsFile = Path.Combine(_dataDir, "settings.json");
    }

    public List<BackupJob> LoadJobs()
    {
        if (!File.Exists(_jobsFile)) return new();
        try
        {
            return JsonSerializer.Deserialize<List<BackupJob>>(File.ReadAllText(_jobsFile), JsonOpts) ?? new();
        }
        catch { return new(); }
    }

    public void SaveJobs(IEnumerable<BackupJob> jobs)
    {
        // 注意：不保存运行期口令到磁盘
        var toSave = jobs.Select(j =>
        {
            var c = j.Clone();
            c.Password = null;
            c.Status = BackupStatus.Idle;
            c.Progress = 0;
            c.StatusMessage = string.Empty;
            return c;
        }).ToList();
        File.WriteAllText(_jobsFile, JsonSerializer.Serialize(toSave, JsonOpts));
    }

    public AppSettings LoadSettings()
    {
        if (!File.Exists(_settingsFile)) return new AppSettings();
        try
        {
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_settingsFile), JsonOpts) ?? new();
        }
        catch { return new(); }
    }

    public void SaveSettings(AppSettings settings) =>
        File.WriteAllText(_settingsFile, JsonSerializer.Serialize(settings, JsonOpts));
}
