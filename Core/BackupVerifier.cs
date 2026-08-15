using System.IO;
using System.Text.Json;
using BackupTool.Models;

namespace BackupTool.Core;

/// <summary>备份验证：根据清单校验归档完整性与数据完整性。</summary>
public sealed class BackupVerifier
{
    private readonly Logger _log = Logger.Instance;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    /// <summary>验证归档：清单存在、归档可读、（可选）文件哈希匹配。</summary>
    public async Task<VerifyResult> VerifyAsync(string archivePath, string? password,
        bool deepVerify, IProgress<int>? progress = null, CancellationToken ct = default)
    {
        var result = new VerifyResult();
        var dir = Path.GetDirectoryName(archivePath)!;
        var archiveName = Path.GetFileName(archivePath);
        var manifestPath = Path.Combine(dir, archiveName + ".manifest.json");

        if (!File.Exists(manifestPath))
        {
            result.Success = false;
            result.Message = "未找到清单文件，无法验证。";
            return result;
        }
        if (!File.Exists(archivePath))
        {
            result.Success = false;
            result.Message = "归档文件不存在。";
            return result;
        }

        BackupManifest manifest;
        try
        {
            manifest = JsonSerializer.Deserialize<BackupManifest>(
                await File.ReadAllTextAsync(manifestPath, ct), JsonOpts)!;
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.Message = $"清单读取失败：{ex.Message}";
            return result;
        }

        result.ArchiveName = archiveName;
        result.JobName = manifest.JobName;
        result.Type = manifest.Type;
        result.CreatedAt = manifest.CreatedAt;
        result.TotalFiles = manifest.Entries.Count;
        _log.Info($"开始验证归档 {archiveName}（深度={deepVerify}）", "Verify");

        // 解密到临时 zip
        string workZip = archivePath;
        bool tempCreated = false;
        if (manifest.Encrypted)
        {
            if (string.IsNullOrEmpty(password))
            {
                result.Success = false;
                result.Message = "归档已加密但未提供口令。";
                return result;
            }
            try
            {
                workZip = Path.Combine(Path.GetTempPath(), $"wbs_verify_{Guid.NewGuid():N}.zip");
                await Task.Run(() => CryptoHelper.DecryptFile(archivePath, workZip, password!), ct);
                tempCreated = true;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Message = $"解密失败（口令错误或文件损坏）：{ex.Message}";
                return result;
            }
        }

        try
        {
            // 读取 zip 内条目
            using var fs = new FileStream(workZip, FileMode.Open, FileAccess.Read);
            using var zip = new System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Read, false, System.Text.Encoding.UTF8);
            var zipEntries = zip.Entries.ToDictionary(e => e.FullName.Replace('/', '\\'), e => e);
            int ok = 0, bad = 0;
            int idx = 0;
            foreach (var me in manifest.Entries)
            {
                ct.ThrowIfCancellationRequested();
                idx++;
                if (!zipEntries.TryGetValue(me.RelativePath.Replace('/', '\\'), out var ze))
                {
                    bad++;
                    result.MissingFiles.Add(me.RelativePath);
                    continue;
                }
                if (deepVerify && !string.IsNullOrEmpty(me.Sha256))
                {
                    using var es = ze.Open();
                    using var ms = new MemoryStream();
                    es.CopyTo(ms);
                    var h = System.Security.Cryptography.SHA256.HashData(ms.ToArray());
                    var hex = Convert.ToHexString(h).ToLowerInvariant();
                    if (!hex.Equals(me.Sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        bad++;
                        result.CorruptFiles.Add(me.RelativePath);
                    }
                    else ok++;
                }
                else
                {
                    if (ze.Length == me.Size) ok++; else { bad++; result.CorruptFiles.Add(me.RelativePath); }
                }
                progress?.Report(idx * 100 / Math.Max(1, manifest.Entries.Count));
            }
            result.VerifiedFiles = ok;
            result.FailedFiles = bad;
            result.Success = bad == 0;
            result.Message = result.Success
                ? $"验证通过：{ok} 个文件完整。"
                : $"验证失败：{ok} 通过，{bad} 异常（缺失 {result.MissingFiles.Count}，损坏 {result.CorruptFiles.Count}）。";
            _log.Info($"验证完成：{result.Message}", "Verify");
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.Message = $"验证过程出错：{ex.Message}";
            _log.Error("验证异常", "Verify", ex);
        }
        finally
        {
            if (tempCreated) try { File.Delete(workZip); } catch { }
        }
        return result;
    }
}

public sealed class VerifyResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string ArchiveName { get; set; } = string.Empty;
    public string JobName { get; set; } = string.Empty;
    public BackupType Type { get; set; }
    public DateTime CreatedAt { get; set; }
    public int TotalFiles { get; set; }
    public int VerifiedFiles { get; set; }
    public int FailedFiles { get; set; }
    public List<string> MissingFiles { get; set; } = new();
    public List<string> CorruptFiles { get; set; } = new();
}
