using System.IO;
using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using BackupTool.Core;
using BackupTool.Models;
using Microsoft.Win32;

namespace BackupTool.Views;

public partial class RestoreView : UserControl
{
    private readonly MainWindow _window;
    private CancellationTokenSource? _cts;
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public RestoreView(MainWindow window)
    {
        InitializeComponent();
        _window = window;
    }

    private void BtnBrowseArchive_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "选择备份归档文件",
            Filter = "备份归档 (*.zip;*.enc)|*.zip;*.enc|所有文件 (*.*)|*.*"
        };
        if (dlg.ShowDialog() != true) return;
        TxtArchive.Text = dlg.FileName;
        LoadManifestInfo(dlg.FileName);
    }

    private void LoadManifestInfo(string archivePath)
    {
        var dir = Path.GetDirectoryName(archivePath)!;
        var name = Path.GetFileName(archivePath);
        var manifestPath = Path.Combine(dir, name + ".manifest.json");
        CardPassword.Visibility = Visibility.Collapsed;
        TxtManifestInfo.Visibility = Visibility.Collapsed;
        if (!File.Exists(manifestPath))
        {
            TxtManifestInfo.Text = "未找到清单文件，将按普通 ZIP 解压（无法进行链式恢复）。";
            TxtManifestInfo.Visibility = Visibility.Visible;
            return;
        }
        try
        {
            var m = JsonSerializer.Deserialize<BackupManifest>(File.ReadAllText(manifestPath), JsonOpts)!;
            TxtManifestInfo.Text = $"任务：{m.JobName}    类型：{TypeText(m.Type)}    创建：{m.CreatedAt:yyyy-MM-dd HH:mm}\n" +
                                   $"文件数：{m.Entries.Count}    加密：{(m.Encrypted ? "是" : "否")}    压缩：{(m.Compressed ? "是" : "否")}" +
                                   (string.IsNullOrEmpty(m.ParentArchive) ? "" : $"\n基准归档：{m.ParentArchive}");
            TxtManifestInfo.Visibility = Visibility.Visible;
            if (m.Encrypted) CardPassword.Visibility = Visibility.Visible;
        }
        catch (Exception ex)
        {
            TxtManifestInfo.Text = "读取清单失败：" + ex.Message;
            TxtManifestInfo.Visibility = Visibility.Visible;
        }
    }

    private static string TypeText(BackupType t) => t switch
    {
        BackupType.Full => "完整备份",
        BackupType.Incremental => "增量备份",
        BackupType.Differential => "差异备份",
        BackupType.Selective => "选择性备份",
        _ => t.ToString()
    };

    private void BtnBrowseRestore_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog { Title = "选择恢复目标文件夹" };
        if (dlg.ShowDialog() == true) TxtRestoreDest.Text = dlg.FolderName;
    }

    private async void BtnVerify_Click(object sender, RoutedEventArgs e)
    {
        if (!ValidateArchiveSelected()) return;
        ShowProgress("正在验证…");
        var verifier = new BackupVerifier();
        var pwd = CardPassword.Visibility == Visibility.Visible ? TxtPwd.Password : null;
        _cts = new CancellationTokenSource();
        try
        {
            var progress = new Progress<int>(p => Dispatcher.Invoke(() =>
            {
                OpProgress.Value = p;
                TxtOpPercent.Text = p + "%";
            }));
            var res = await verifier.VerifyAsync(TxtArchive.Text, pwd, deepVerify: true, progress, _cts.Token);
            OpProgress.Value = 100;
            TxtOpPercent.Text = "100%";
            ShowResult(res.Success, res.Message, res.MissingFiles.Concat(res.CorruptFiles).Take(50).ToList());
        }
        catch (Exception ex)
        {
            ShowResult(false, "验证出错：" + ex.Message, new());
        }
        finally { CardProgress.Visibility = Visibility.Collapsed; _cts?.Dispose(); _cts = null; }
    }

    private async void BtnRestore_Click(object sender, RoutedEventArgs e)
    {
        if (!ValidateArchiveSelected()) return;
        if (string.IsNullOrWhiteSpace(TxtRestoreDest.Text))
        { MessageBox.Show("请选择恢复目标文件夹。", "提示"); return; }
        var pwd = CardPassword.Visibility == Visibility.Visible ? TxtPwd.Password : null;
        if (CardPassword.Visibility == Visibility.Visible && string.IsNullOrEmpty(pwd))
        { MessageBox.Show("请输入加密口令。", "提示"); return; }

        ShowProgress("正在恢复…");
        var engine = new RestoreEngine();
        _cts = new CancellationTokenSource();
        try
        {
            var progress = new Progress<(int percent, string file)>(v => Dispatcher.Invoke(() =>
            {
                OpProgress.Value = v.percent;
                TxtOpPercent.Text = v.percent + "%";
                TxtOpDetail.Text = v.file;
            }));
            await engine.RestoreAsync(TxtArchive.Text, TxtRestoreDest.Text, pwd, progress, _cts.Token);
            OpProgress.Value = 100;
            TxtOpPercent.Text = "100%";
            ShowResult(true, $"恢复完成，文件已还原到：{TxtRestoreDest.Text}", new());
        }
        catch (Exception ex)
        {
            ShowResult(false, "恢复失败：" + ex.Message, new());
        }
        finally { CardProgress.Visibility = Visibility.Collapsed; _cts?.Dispose(); _cts = null; }
    }

    private bool ValidateArchiveSelected()
    {
        if (string.IsNullOrWhiteSpace(TxtArchive.Text) || !File.Exists(TxtArchive.Text))
        { MessageBox.Show("请选择有效的备份归档文件。", "提示"); return false; }
        return true;
    }

    private void ShowProgress(string title)
    {
        CardResult.Visibility = Visibility.Collapsed;
        CardProgress.Visibility = Visibility.Visible;
        TxtOpTitle.Text = title;
        OpProgress.Value = 0;
        TxtOpPercent.Text = "0%";
        TxtOpDetail.Text = "";
    }

    private void ShowResult(bool success, string message, List<string> detailLines)
    {
        CardProgress.Visibility = Visibility.Collapsed;
        CardResult.Visibility = Visibility.Visible;
        TxtResultTitle.Text = success ? "✓ 操作成功" : "✗ 操作失败";
        TxtResultTitle.Foreground = success ? FindResource("SuccessBrush") as System.Windows.Media.Brush
                                            : FindResource("ErrorBrush") as System.Windows.Media.Brush;
        TxtResultDetail.Text = message;
        ResultList.ItemsSource = detailLines;
    }
}
