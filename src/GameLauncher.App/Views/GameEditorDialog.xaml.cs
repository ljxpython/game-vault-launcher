using System.IO;
using System.Windows;
using Microsoft.Win32;
using GameLauncher.Core.Importing;
using GameLauncher.Core.Models;

namespace GameLauncher.App.Views;

public partial class GameEditorDialog : Window
{
    private static readonly LaunchTypeOption[] LaunchTypeOptions =
    [
        new(LaunchTypes.Unknown, "自动识别"),
        new(LaunchTypes.Steam, "Steam"),
        new(LaunchTypes.Exe, "本地 exe"),
        new(LaunchTypes.Folder, "打开目录")
    ];

    public GameEditorDialog(
        string title,
        IReadOnlyList<string> categories,
        GameEditorInput? initialValue)
    {
        InitializeComponent();

        Title = title;
        DialogTitleText.Text = title;

        CategoryInput.ItemsSource = categories
            .Where(static item => !string.IsNullOrWhiteSpace(item))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(static item => item, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        LaunchTypeInput.ItemsSource = LaunchTypeOptions;
        LaunchTypeInput.SelectedValue = LaunchTypes.Unknown;
        UpdateLaunchEditorState();

        if (initialValue is null)
        {
            Loaded += OnLoaded;
            return;
        }

        DisplayNameInput.Text = initialValue.DisplayName;
        CategoryInput.Text = initialValue.Category;
        FullPathInput.Text = initialValue.FullPath;
        LaunchTypeInput.SelectedValue = string.IsNullOrWhiteSpace(initialValue.LaunchType)
            ? LaunchTypes.Unknown
            : initialValue.LaunchType;
        SteamAppIdInput.Text = initialValue.SteamAppId ?? string.Empty;
        ExePathInput.Text = initialValue.ExePath ?? string.Empty;
        WorkingDirectoryInput.Text = initialValue.WorkingDirectory ?? string.Empty;
        LaunchArgumentsInput.Text = initialValue.LaunchArguments ?? string.Empty;
        FavoriteInput.IsChecked = initialValue.IsFavorite;
        RestrictedInput.IsChecked = initialValue.IsRestricted;
        TagsInput.Text = initialValue.CustomTags ?? string.Empty;
        NotesInput.Text = initialValue.Notes ?? string.Empty;
        UpdateLaunchEditorState();

        Loaded += OnLoaded;
    }

    public GameEditorInput? Result { get; private set; }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        DisplayNameInput.Focus();
    }

    private void OnLaunchTypeSelectionChanged(object sender, RoutedEventArgs e)
    {
        UpdateLaunchEditorState();
    }

    private void OnBrowseFullPathClick(object sender, RoutedEventArgs e)
    {
        var selectedPath = BrowseFolder("选择游戏目录", ResolveInitialFolder(FullPathInput.Text));
        if (string.IsNullOrWhiteSpace(selectedPath))
        {
            return;
        }

        FullPathInput.Text = selectedPath;
        if (string.IsNullOrWhiteSpace(WorkingDirectoryInput.Text))
        {
            WorkingDirectoryInput.Text = selectedPath;
        }
    }

    private void OnBrowseExePathClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择本地 exe",
            Filter = "可执行文件 (*.exe)|*.exe|所有文件 (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        var initialDirectory = ResolveInitialFolder(ExePathInput.Text, FullPathInput.Text, WorkingDirectoryInput.Text);
        if (!string.IsNullOrWhiteSpace(initialDirectory))
        {
            dialog.InitialDirectory = initialDirectory;
        }

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        ExePathInput.Text = dialog.FileName;
        WorkingDirectoryInput.Text = Path.GetDirectoryName(dialog.FileName) ?? WorkingDirectoryInput.Text;

        if (string.IsNullOrWhiteSpace(FullPathInput.Text))
        {
            FullPathInput.Text = Path.GetDirectoryName(dialog.FileName) ?? string.Empty;
        }

        if (!string.Equals(LaunchTypeInput.SelectedValue as string, LaunchTypes.Exe, StringComparison.OrdinalIgnoreCase))
        {
            LaunchTypeInput.SelectedValue = LaunchTypes.Exe;
        }
    }

    private void OnUseGameDirectoryClick(object sender, RoutedEventArgs e)
    {
        var fullPath = FullPathInput.Text.Trim();
        if (string.IsNullOrWhiteSpace(fullPath))
        {
            ErrorText.Text = "请先填写或选择游戏目录。";
            FullPathInput.Focus();
            return;
        }

        WorkingDirectoryInput.Text = fullPath;
        ErrorText.Text = string.Empty;
    }

    private void OnBrowseWorkingDirectoryClick(object sender, RoutedEventArgs e)
    {
        var selectedPath = BrowseFolder(
            "选择工作目录",
            ResolveInitialFolder(WorkingDirectoryInput.Text, FullPathInput.Text));
        if (string.IsNullOrWhiteSpace(selectedPath))
        {
            return;
        }

        WorkingDirectoryInput.Text = selectedPath;
    }

    private void OnOkClick(object sender, RoutedEventArgs e)
    {
        var displayName = DisplayNameInput.Text.Trim();
        var category = CategoryInput.Text.Trim();
        var fullPath = FullPathInput.Text.Trim();

        if (string.IsNullOrWhiteSpace(displayName))
        {
            ErrorText.Text = "游戏名称不能为空。";
            DisplayNameInput.Focus();
            return;
        }

        if (string.IsNullOrWhiteSpace(category))
        {
            ErrorText.Text = "分类不能为空。";
            CategoryInput.Focus();
            return;
        }

        if (string.IsNullOrWhiteSpace(fullPath))
        {
            ErrorText.Text = "游戏目录不能为空。";
            FullPathInput.Focus();
            return;
        }

        Result = new GameEditorInput
        {
            DisplayName = displayName,
            Category = category,
            FullPath = fullPath,
            LaunchType = LaunchTypeInput.SelectedValue as string ?? LaunchTypes.Unknown,
            SteamAppId = NullIfWhiteSpace(SteamAppIdInput.Text),
            ExePath = NullIfWhiteSpace(ExePathInput.Text),
            WorkingDirectory = NullIfWhiteSpace(WorkingDirectoryInput.Text),
            LaunchArguments = NullIfWhiteSpace(LaunchArgumentsInput.Text),
            IsFavorite = FavoriteInput.IsChecked == true,
            IsRestricted = RestrictedInput.IsChecked == true,
            CustomTags = NullIfWhiteSpace(TagsInput.Text),
            Notes = NullIfWhiteSpace(NotesInput.Text)
        };

        DialogResult = true;
    }

    private void UpdateLaunchEditorState()
    {
        var launchType = LaunchTypeInput.SelectedValue as string ?? LaunchTypes.Unknown;
        var isSteam = string.Equals(launchType, LaunchTypes.Steam, StringComparison.OrdinalIgnoreCase);
        var isExe = string.Equals(launchType, LaunchTypes.Exe, StringComparison.OrdinalIgnoreCase);
        var isFolder = string.Equals(launchType, LaunchTypes.Folder, StringComparison.OrdinalIgnoreCase);

        SteamAppIdInput.IsEnabled = isSteam || !isExe && !isFolder;
        ExePathInput.IsEnabled = isExe || !isSteam && !isFolder;
        WorkingDirectoryInput.IsEnabled = isExe || !isSteam && !isFolder;

        LaunchHintText.Text = launchType switch
        {
            LaunchTypes.Steam => "Steam 模式只需要 AppId；exe 和工作目录不会参与保存。",
            LaunchTypes.Exe => "本地 exe 模式会优先使用所选程序，并自动把工作目录指向 exe 所在目录。",
            LaunchTypes.Folder => "目录模式只保留打开目录能力，不记录 Steam AppId 和 exe 路径。",
            _ => "自动识别会优先匹配 Steam，再尝试扫描目录里的 exe 候选。"
        };
    }

    private string? BrowseFolder(string description, string? initialPath)
    {
        var dialog = new OpenFileDialog
        {
            Title = description,
            CheckFileExists = false,
            CheckPathExists = true,
            ValidateNames = false,
            FileName = "选择此文件夹"
        };

        if (!string.IsNullOrWhiteSpace(initialPath) && Directory.Exists(initialPath))
        {
            dialog.InitialDirectory = initialPath;
        }

        if (dialog.ShowDialog(this) != true)
        {
            return null;
        }

        if (Directory.Exists(dialog.FileName))
        {
            return dialog.FileName;
        }

        var selectedDirectory = Path.GetDirectoryName(dialog.FileName);
        return string.IsNullOrWhiteSpace(selectedDirectory) ? null : selectedDirectory;
    }

    private static string? ResolveInitialFolder(params string?[] candidates)
    {
        foreach (var candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                continue;
            }

            var trimmed = candidate.Trim();

            if (File.Exists(trimmed))
            {
                return Path.GetDirectoryName(trimmed);
            }

            if (Directory.Exists(trimmed))
            {
                return trimmed;
            }
        }

        return null;
    }

    private static string? NullIfWhiteSpace(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private sealed record LaunchTypeOption(string Value, string Label);
}
