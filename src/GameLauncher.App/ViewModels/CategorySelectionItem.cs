namespace GameLauncher.App.ViewModels;

public sealed record CategorySelectionItem(
    string DisplayName,
    string? CategoryName,
    int Count,
    bool IsAll = false);

