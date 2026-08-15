using System.IO;
using System.Text.Json;
using System.Threading;
using BackupTool.Models;

namespace BackupTool.Core;

/// <summary>恢复引擎：从归档（含增量/差异链）还原到指定目录。</summary>
public sealed class RestoreEngine
{
    private readonly Logger _log = Logger.Instance;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task RestoreAsync(string archivePath, string destination, string? password,
        IProgress<(int percent, string file)>? progress, CancellationToken ct = default)
    {
        var dir = Path.GetDirectoryName(archivePath)!;
        var archiveName = Path.GetFileName(archivePath);
        var manifestPath = Path.Combine(dir, archiveName + ".manifest.json");
        if (!File.Exists(manifestPath)) throw new FileNotFoundException("缺少清单文件。", manifestPath);

        var manifest = JsonSerializer.Deserialize<BackupManifest>(
            await File.ReadAllTextAsync(manifestPath, ct), JsonOpts)!;

        Directory.CreateDirectory(destination);

        // 若是增量/差异，先恢复基准完整备份
        if (!string.IsNullOrEmpty(manifest.ParentArchive))
        {
            var parentPath = Path.Combine(dir, manifest.ParentArchive);
            _log.Info($"恢复基准归档：{manifest.ParentArchive}", "Restore");
            await RestoreSingleAsync(parentPath, destination, password, progress, ct);
        }

        // 再恢复当前归档（覆盖较新的文件）
        await RestoreSingleAsync(archivePath, destination, password, progress, ct);
        _log.Info($"恢复完成：{archiveName} -> {destination}", "Restore");
    }

    private async Task RestoreSingleAsync(string archivePath, string destination, string? password,
        IProgress<(int percent, string file)>? progress, CancellationToken ct)
    {
        var dir = Path.GetDirectoryName(archivePath)!;
        var archiveName = Path.GetFileName(archivePath);
        var manifestPath = Path.Combine(dir, archiveName + ".manifest.json");
        var manifest = File.Exists(manifestPath)
            ? JsonSerializer.Deserialize<BackupManifest>(File.ReadAllText(manifestPath), JsonOpts)!
            : new BackupManifest { ArchiveName = archiveName };

        string workZip = archivePath;
        bool tempCreated = false;
        if (manifest.Encrypted)
        {
            if (string.IsNullOrEmpty(password)) throw new InvalidOperationException("归档已加密，需要口令。");
            workZip = Path.Combine(Path.GetTempPath(), $"wbs_restore_{Guid.NewGuid():N}.zip");
            await Task.Run(() => CryptoHelper.DecryptFile(archivePath, workZip, password!), ct);
            tempCreated = true;
        }

        try
        {
            await Task.Run(() =>
            {
                var p = new Progress<(int current, int total)>(v =>
                {
                    var pct = v.total == 0 ? 100 : v.current * 100 / v.total;
                    progress?.Report((pct, $"恢复 {v.current}/{v.total}"));
                });
                ArchiveHelper.ExtractZip(workZip, destination, p, ct);
            }, ct);
        }
        finally
        {
            if (tempCreated) try { File.Delete(workZip); } catch { }
        }
    }
}
