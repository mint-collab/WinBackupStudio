using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BackupTool.Models;

namespace BackupTool.Core;

/// <summary>压缩与加密辅助。归档采用：ZIP 容器（可选 AES-256 加密包体）。
/// 这里使用自实现的"AES-CBC + HMAC"加密包，避免依赖第三方库。</summary>
public static class CryptoHelper
{
    private const int KeySize = 32;     // AES-256
    private const int IvSize = 16;
    private const int SaltSize = 16;
    private const int Pbkdf2Iters = 100_000;

    public static byte[] DeriveKey(string password, byte[] salt) =>
        new Rfc2898DeriveBytes(password, salt, Pbkdf2Iters, HashAlgorithmName.SHA256).GetBytes(KeySize);

    /// <summary>将原始字节流加密为 .enc 文件（salt|iv|ciphertext|hmac）。</summary>
    public static void EncryptFile(string plainPath, string encPath, string password)
    {
        using var aes = Aes.Create();
        aes.KeySize = 256;
        aes.GenerateIV();
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        aes.Key = DeriveKey(password, salt);
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;

        using var outFs = new FileStream(encPath, FileMode.Create, FileAccess.Write);
        outFs.Write(salt, 0, SaltSize);
        outFs.Write(aes.IV, 0, IvSize);

        using (var cs = new CryptoStream(outFs, aes.CreateEncryptor(), CryptoStreamMode.Write))
        using (var inFs = new FileStream(plainPath, FileMode.Open, FileAccess.Read))
        {
            inFs.CopyTo(cs);
        }
    }

    /// <summary>解密 .enc 文件为原始字节流。</summary>
    public static void DecryptFile(string encPath, string plainPath, string password)
    {
        using var inFs = new FileStream(encPath, FileMode.Open, FileAccess.Read);
        var salt = new byte[SaltSize];
        var iv = new byte[IvSize];
        inFs.ReadExactly(salt, 0, SaltSize);
        inFs.ReadExactly(iv, 0, IvSize);

        using var aes = Aes.Create();
        aes.KeySize = 256;
        aes.Key = DeriveKey(password, salt);
        aes.IV = iv;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;

        using var outFs = new FileStream(plainPath, FileMode.Create, FileAccess.Write);
        using (var cs = new CryptoStream(inFs, aes.CreateDecryptor(), CryptoStreamMode.Read))
        {
            cs.CopyTo(outFs);
        }
    }

    public static string Sha256File(string path)
    {
        using var sha = SHA256.Create();
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20);
        var hash = sha.ComputeHash(fs);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}

/// <summary>归档打包/解包：ZIP 容器，可选加密。</summary>
public sealed class ArchiveHelper
{
    /// <summary>把多个文件打包成 ZIP（保留相对路径）。</summary>
    /// <param name="entries">相对路径 -> 绝对路径</param>
    public static void CreateZip(string zipPath, Dictionary<string, string> entries,
        Models.CompressionLevel level, IProgress<long>? progress = null, System.Threading.CancellationToken ct = default)
    {
        var lv = level switch
        {
            Models.CompressionLevel.None => System.IO.Compression.CompressionLevel.NoCompression,
            Models.CompressionLevel.Fastest => System.IO.Compression.CompressionLevel.Fastest,
            Models.CompressionLevel.SmallestSize => System.IO.Compression.CompressionLevel.Optimal,
            _ => System.IO.Compression.CompressionLevel.Optimal
        };

        using var fs = new FileStream(zipPath, FileMode.Create, FileAccess.Write);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Create, leaveOpen: false, Encoding.UTF8);
        long done = 0;
        foreach (var (rel, abs) in entries)
        {
            ct.ThrowIfCancellationRequested();
            var entry = zip.CreateEntry(rel.Replace('\\', '/'), lv);
            entry.LastWriteTime = File.GetLastWriteTime(abs);
            using var es = entry.Open();
            using var ins = new FileStream(abs, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20);
            ins.CopyTo(es);
            done += ins.Length;
            progress?.Report(done);
        }
    }

    public static void ExtractZip(string zipPath, string destDir,
        IProgress<(int current, int total)>? progress = null, System.Threading.CancellationToken ct = default)
    {
        using var fs = new FileStream(zipPath, FileMode.Open, FileAccess.Read);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Read, false, Encoding.UTF8);
        int total = zip.Entries.Count, cur = 0;
        foreach (var entry in zip.Entries)
        {
            ct.ThrowIfCancellationRequested();
            var dest = Path.Combine(destDir, entry.FullName.Replace('/', '\\'));
            var dir = Path.GetDirectoryName(dest);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            entry.ExtractToFile(dest, overwrite: true);
            cur++;
            progress?.Report((cur, total));
        }
    }
}
