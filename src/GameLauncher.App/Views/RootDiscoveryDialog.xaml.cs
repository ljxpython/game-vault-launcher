using System.Windows;
using System.Windows.Controls;
using GameLauncher.App.Services;
using GameLauncher.Core.Models;

namespace GameLauncher.App.Views;

public partial class RootDiscoveryDialog : Window
{
    private readonly RootItem[] _items;

    public RootDiscoveryDialog(
        IReadOnlyList<DiscoveryRootSummary> summaries,
        IReadOnlyList<string> categories)
    {
        InitializeComponent();

        _items = summaries
            .Select(static summary => new RootItem(summary))
            .ToArray();

        RootList.ItemsSource = _items;
        CategoryInput.ItemsSource = categories
            .Where(static category => !string.IsNullOrWhiteSpace(category))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(static category => category, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        CategoryInput.Text = categories.FirstOrDefault(static category => !string.IsNullOrWhiteSpace(category))
            ?? "待整理";

        Loaded += OnLoaded;
    }

    public RootDiscoveryDialogResult? Result { get; private set; }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;

        if (RootList.Items.Count > 0)
        {
            RootList.SelectedIndex = 0;
            RootList.Focus();
        }
        else
        {
            UpdateSelection(null);
        }
    }

    private void OnRootSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateSelection(RootList.SelectedItem as RootItem);
    }

    private void OnOkClick(object sender, RoutedEventArgs e)
    {
        if (RootList.SelectedItem is not RootItem item)
        {
            ErrorText.Text = "请先选择一个扫描根目录。";
            return;
        }

        if (!item.Exists)
        {
            ErrorText.Text = "当前根目录不存在，不能执行自动发现。";
            return;
        }

        if (item.NewFolderCount == 0)
        {
            ErrorText.Text = "当前根目录没有新的游戏目录可导入。";
            return;
        }

        var category = CategoryInput.Text.Trim();
        if (string.IsNullOrWhiteSpace(category))
        {
            ErrorText.Text = "请填写导入分类。";
            CategoryInput.Focus();
            return;
        }

        Result = new RootDiscoveryDialogResult(item.RootPath, category);
        DialogResult = true;
    }

    private void UpdateSelection(RootItem? item)
    {
        ErrorText.Text = string.Empty;

        if (item is null)
        {
            SelectedRootPathText.Text = "未选择扫描根目录";
            TotalCountText.Text = "直接子目录 0";
            NewCountText.Text = "新发现 0";
            ExistingCountText.Text = "已在库中 0";
            SampleList.ItemsSource = Array.Empty<string>();
            SampleHintText.Text = "没有可展示的样例。";
            ConfirmButton.IsEnabled = false;
            return;
        }

        SelectedRootPathText.Text = item.RootPath;
        TotalCountText.Text = $"直接子目录 {item.TotalFolderCount}";
        NewCountText.Text = $"新发现 {item.NewFolderCount}";
        ExistingCountText.Text = $"已在库中 {item.ExistingFolderCount}";
        SampleList.ItemsSource = item.SampleNewFolders;

        SampleHintText.Text = !item.Exists
            ? "该根目录当前不存在。"
            : item.NewFolderCount == 0
                ? "该根目录没有新的游戏目录可导入。"
                : item.SampleNewFolders.Count < item.NewFolderCount
                    ? $"当前仅展示前 {item.SampleNewFolders.Count} 个样例。"
                    : "当前展示全部待导入样例。";

        ConfirmButton.IsEnabled = item.Exists && item.NewFolderCount > 0;
    }

    private sealed record RootItem(
        string RootPath,
        bool Exists,
        int TotalFolderCount,
        int NewFolderCount,
        int ExistingFolderCount,
        IReadOnlyList<string> SampleNewFolders)
    {
        public RootItem(DiscoveryRootSummary summary)
            : this(
                summary.RootPath,
                summary.Exists,
                summary.TotalFolderCount,
                summary.NewFolderCount,
                summary.ExistingFolderCount,
                summary.SampleNewFolders)
        {
        }

        public string StatusText =>
            !Exists
                ? "目录不可用"
                : $"共 {TotalFolderCount} 个目录，新发现 {NewFolderCount} 个，已在库中 {ExistingFolderCount} 个";
    }
}
