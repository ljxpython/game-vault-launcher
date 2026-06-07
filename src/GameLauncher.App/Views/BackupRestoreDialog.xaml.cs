using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace GameLauncher.App.Views;

public partial class BackupRestoreDialog : Window
{
    public BackupRestoreDialog(IReadOnlyList<string> backupPaths)
    {
        InitializeComponent();

        var items = backupPaths
            .Where(static path => !string.IsNullOrWhiteSpace(path))
            .Select(static path => BackupItem.Create(path))
            .Where(static item => item is not null)
            .Cast<BackupItem>()
            .ToArray();

        BackupList.ItemsSource = items;
        SummaryText.Text = items.Length == 0
            ? "备份目录里还没有可恢复的数据库备份。"
            : $"共发现 {items.Length} 个数据库备份，请选择一个恢复。";
        SelectedPathText.Text = items.FirstOrDefault()?.FullPath ?? "未选择";

        Loaded += OnLoaded;
    }

    public string? SelectedBackupPath { get; private set; }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;

        if (BackupList.Items.Count > 0)
        {
            BackupList.SelectedIndex = 0;
            BackupList.Focus();
        }
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        SelectedPathText.Text = BackupList.SelectedItem is BackupItem item
            ? item.FullPath
            : "未选择";
        ErrorText.Text = string.Empty;
    }

    private void OnOkClick(object sender, RoutedEventArgs e)
    {
        if (BackupList.SelectedItem is not BackupItem item)
        {
            ErrorText.Text = "请先选择一个备份文件。";
            return;
        }

        SelectedBackupPath = item.FullPath;
        DialogResult = true;
    }

    private sealed record BackupItem(
        string FullPath,
        string DisplayName,
        string LastWriteTimeText,
        string FileSizeText)
    {
        public static BackupItem? Create(string fullPath)
        {
            if (!File.Exists(fullPath))
            {
                return null;
            }

            var fileInfo = new FileInfo(fullPath);
            return new BackupItem(
                fullPath,
                fileInfo.Name,
                fileInfo.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                FormatFileSize(fileInfo.Length));
        }

        private static string FormatFileSize(long fileSizeBytes)
        {
            const double kilobyte = 1024d;
            const double megabyte = kilobyte * 1024d;

            if (fileSizeBytes >= megabyte)
            {
                return $"{fileSizeBytes / megabyte:F2} MB";
            }

            if (fileSizeBytes >= kilobyte)
            {
                return $"{fileSizeBytes / kilobyte:F2} KB";
            }

            return $"{fileSizeBytes} B";
        }
    }
}
