using System.Collections.Concurrent;
using System.IO;
using System.Text.Json;
using System.Threading;
using BackupTool.Models;

namespace BackupTool.Core;

/// <summary>进度报告。</summary>
public sealed class BackupProgressInfo
{
    public int Percent { get; init; }
    public string CurrentFile { get; init; } = string.Empty;
    public long BytesProcessed { get; init; }
    public long TotalBytes { get; init; }
    public int FilesProcessed { get; init; }
    public int TotalFiles { get; init; }
    public long BytesPerSecond { get; init; }
}

/// <summary>核心备份引擎。支持完整/增量/差异/选择性备份，含压缩、加密、清单。</summary>
public sealed class BackupEngine
{
    private readonly Logger _log = Logger.Instance;

    public async Task<string> RunAsync(BackupJob job, IProgress<BackupProgressInfo>? progress,
        CancellationToken ct)
    {
        job.Status = BackupStatus.Running;
        job.StatusMessage = "正在准备备份…";
        _log.Info($"开始备份任务 [{job.Name}] 类型={job.Type}", job.Name);

        if (job.Sources.Count == 0) throw new InvalidOperationException("未指定备份源。");
        if (string.IsNullOrWhiteSpace(job.Destination)) throw new InvalidOperationException("未指定备份目标。");
        Directory.CreateDirectory(job.Destination);

        // 1. 决定基准清单（用于增量/差异）
        BackupManifest? baseManifest = null;
        string parentArchive = string.Empty;
        if (job.Type is BackupType.Incremental or BackupType.Differential)
        {
            baseManifest = LoadBaseManifest(job, out parentArchive);
            if (baseManifest == null)
            {
                _log.Warn("未找到基准完整备份，自动转为完整备份。", job.Name);
                job.Type = BackupType.Full;
            }
        }

        // 2. 枚举需要备份的文件
        job.StatusMessage = "正在扫描文件…";
        var allFiles = EnumerateSources(job);
        var baseIndex = baseManifest?.Entries.ToDictionary(e => e.RelativePath, e => e) ?? new();
        var targets = FilterFiles(job, allFiles, baseIndex);

        if (targets.Count == 0)
        {
            _log.Info("没有需要备份的文件。", job.Name);
            job.Status = BackupStatus.Completed;
            job.StatusMessage = "没有需要备份的文件";
            job.LastRun = DateTime.Now;
            return string.Empty;
        }

        // 3. 计算清单（含哈希）
        job.StatusMessage = "正在计算校验值…";
        var manifest = new BackupManifest
        {
            JobId = job.Id,
            JobName = job.Name,
            Type = job.Type,
            CreatedAt = DateTime.Now,
            ParentArchive = parentArchive,
            Encrypted = job.EnableEncryption,
            Compressed = job.EnableCompression,
            ArchiveName = string.Empty
        };

        long totalBytes = targets.Sum(p => new FileInfo(p).Length);
        long doneBytes = 0;
        int fileIndex = 0;
        var entriesMap = new Dictionary<string, string>(targets.Count);
        var sw = System.Diagnostics.Stopwatch.StartNew();

        foreach (var abs in targets)
        {
            ct.ThrowIfCancellationRequested();
            var rel = MakeRelative(job, abs);
            var fi = new FileInfo(abs);
            var hash = job.VerifyAfterBackup ? CryptoHelper.Sha256File(abs) : "";
            manifest.Entries.Add(new ManifestEntry
            {
                RelativePath = rel,
                Size = fi.Length,
                LastWrite = fi.LastWriteTime,
                Sha256 = hash
            });
            entriesMap[rel] = abs;
            doneBytes += fi.Length;
            fileIndex++;
            var bps = sw.Elapsed.TotalSeconds > 0 ? (long)(doneBytes / sw.Elapsed.TotalSeconds) : 0;
            progress?.Report(new BackupProgressInfo
            {
                Percent = (int)(doneBytes * 100 / Math.Max(1, totalBytes)),
                CurrentFile = rel,
                BytesProcessed = doneBytes,
                TotalBytes = totalBytes,
                FilesProcessed = fileIndex,
                TotalFiles = targets.Count,
                BytesPerSecond = bps
            });
            job.Progress = (int)(doneBytes * 100 / Math.Max(1, totalBytes));
            job.StatusMessage = $"正在处理：{rel}";
        }

        // 4. 打包 ZIP
        job.StatusMessage = "正在压缩归档…";
        var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var shortType = job.Type switch
        {
            BackupType.Full => "full",
            BackupType.Incremental => "incr",
            BackupType.Differential => "diff",
            _ => "sel"
        };
        var safeName = SanitizeFileName(job.Name);
        var zipName = $"{safeName}_{stamp}_{shortType}.zip";
        var zipPath = Path.Combine(job.Destination, zipName);
        manifest.ArchiveName = zipName;

        if (job.EnableCompression)
        {
            await Task.Run(() =>
            {
                var zipProgress = new Progress<long>(b =>
                {
                    var p = (int)(Math.Min(b, totalBytes) * 100 / Math.Max(1, totalBytes));
                    job.Progress = p;
                    progress?.Report(new BackupProgressInfo
                    {
                        Percent = p,
                        CurrentFile = "压缩中…",
                        BytesProcessed = b,
                        TotalBytes = totalBytes,
                        FilesProcessed = fileIndex,
                        TotalFiles = targets.Count
                    });
                });
                ArchiveHelper.CreateZip(zipPath, entriesMap, job.CompressionLevel, zipProgress, ct);
            }, ct);
        }
        else
        {
            // 不压缩：直接复制文件到临时目录再打包为存储模式 ZIP（保证单文件归档）
            await Task.Run(() => ArchiveHelper.CreateZip(zipPath, entriesMap, CompressionLevel.None, null, ct), ct);
        }

        // 5. 加密
        if (job.EnableEncryption && !string.IsNullOrEmpty(job.Password))
        {
            job.StatusMessage = "正在加密归档…";
            var encPath = zipPath + ".enc";
            await Task.Run(() => CryptoHelper.EncryptFile(zipPath, encPath, job.Password!), ct);
            File.Delete(zipPath);
            manifest.ArchiveName = Path.GetFileName(encPath);
            zipPath = encPath;
            _log.Info("归档已加密。", job.Name);
        }

        // 6. 写清单（统一命名：归档名 + .manifest.json）
        var manifestPath = Path.Combine(job.Destination, manifest.ArchiveName + ".manifest.json");
        await File.WriteAllTextAsync(manifestPath,
            JsonSerializer.Serialize(manifest, JsonOpts), ct);

        // 7. 更新任务基准记录
        job.LastAnyArchiveName = manifest.ArchiveName;
        if (job.Type == BackupType.Full) job.LastFullArchiveName = manifest.ArchiveName;
        job.LastRun = DateTime.Now;
        job.LastSizeBytes = new FileInfo(zipPath).Length;
        job.Progress = 100;
        job.Status = BackupStatus.Completed;
        job.StatusMessage = $"完成：{targets.Count} 个文件，{FormatBytes(job.LastSizeBytes)}";
        progress?.Report(new BackupProgressInfo
        {
            Percent = 100,
            CurrentFile = "完成",
            BytesProcessed = totalBytes,
            TotalBytes = totalBytes,
            FilesProcessed = targets.Count,
            TotalFiles = targets.Count
        });
        _log.Info($"备份完成：{manifest.ArchiveName}（{targets.Count} 文件）", job.Name);
        return manifest.ArchiveName;
    }

    private BackupManifest? LoadBaseManifest(BackupJob job, out string parentArchive)
    {
        parentArchive = string.Empty;
        var baseName = job.Type == BackupType.Incremental
            ? job.LastAnyArchiveName
            : job.LastFullArchiveName;
        if (string.IsNullOrEmpty(baseName)) return null;
        parentArchive = baseName;
        var manifestPath = Path.Combine(job.Destination, baseName + ".manifest.json");
        if (!File.Exists(manifestPath)) return null;
        return JsonSerializer.Deserialize<BackupManifest>(File.ReadAllText(manifestPath), JsonOpts);
    }

    private List<string> EnumerateSources(BackupJob job)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var src in job.Sources)
        {
            if (string.IsNullOrWhiteSpace(src)) continue;
            try
            {
                if (Directory.Exists(src))
                {
                    foreach (var f in Directory.EnumerateFiles(src, "*", SearchOption.AllDirectories))
                    {
                        if (seen.Add(f)) result.Add(f);
                    }
                }
                else if (File.Exists(src))
                {
                    if (seen.Add(src)) result.Add(src);
                }
            }
            catch (Exception ex)
            {
                _log.Warn($"枚举源失败：{src} - {ex.Message}", job.Name);
            }
        }
        return result;
    }

    private List<string> FilterFiles(BackupJob job, List<string> all, Dictionary<string, ManifestEntry> baseIndex)
    {
        if (job.Type == BackupType.Selective && job.SelectedFiles.Count > 0)
        {
            var selAbs = new HashSet<string>(job.SelectedFiles, StringComparer.OrdinalIgnoreCase);
            var selRel = new HashSet<string>(
                job.SelectedFiles.Select(p => p.Replace('\\', '/')), StringComparer.OrdinalIgnoreCase);
            return all.Where(a =>
                selAbs.Contains(a) ||
                selRel.Contains(MakeRelative(job, a).Replace('\\', '/'))).ToList();
        }

        if (job.Type == BackupType.Selective) return all; // 未指定选择则备份全部
        if (job.Type == BackupType.Full) return all;

        // 增量/差异：根据哈希与最后修改时间判断是否变化
        var changed = new List<string>();
        foreach (var abs in all)
        {
            var rel = MakeRelative(job, abs);
            var fi = new FileInfo(abs);
            if (!baseIndex.TryGetValue(rel, out var entry))
            {
                changed.Add(abs);
                continue;
            }
            if (fi.LastWriteTime != entry.LastWrite || fi.Length != entry.Size)
            {
                changed.Add(abs);
            }
            else if (job.VerifyAfterBackup)
            {
                var h = CryptoHelper.Sha256File(abs);
                if (!h.Equals(entry.Sha256, StringComparison.OrdinalIgnoreCase)) changed.Add(abs);
            }
        }
        return changed;
    }

    private static string MakeRelative(BackupJob job, string abs)
    {
        foreach (var src in job.Sources)
        {
            if (abs.StartsWith(src, StringComparison.OrdinalIgnoreCase))
            {
                var rel = abs.Substring(src.Length).TrimStart('\\', '/');
                return string.IsNullOrEmpty(rel) ? Path.GetFileName(abs) : rel;
            }
        }
        return Path.GetFileName(abs);
    }

    private static string SanitizeFileName(string s)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Length > 40 ? s[..40] : s;
    }

    public static string FormatBytes(long bytes)
    {
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        double size = bytes;
        int u = 0;
        while (size >= 1024 && u < units.Length - 1) { size /= 1024; u++; }
        return $"{size:0.##} {units[u]}";
    }

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };
}
