using System.Windows;
using GameLauncher.Core.Services;

namespace GameLauncher.App.Views;

public partial class SetRestrictedPasswordDialog : Window
{
    public SetRestrictedPasswordDialog()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    public string Password { get; private set; } = string.Empty;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        PasswordInput.Focus();
    }

    private void OnOkClick(object sender, RoutedEventArgs e)
    {
        var password = PasswordInput.Password.Trim();
        var confirmPassword = ConfirmPasswordInput.Password.Trim();

        if (password.Length < PasswordHashService.MinimumPasswordLength)
        {
            ErrorText.Text = $"密码至少需要 {PasswordHashService.MinimumPasswordLength} 位。";
            PasswordInput.Focus();
            return;
        }

        if (!string.Equals(password, confirmPassword, StringComparison.Ordinal))
        {
            ErrorText.Text = "两次输入的密码不一致。";
            ConfirmPasswordInput.Focus();
            return;
        }

        Password = password;
        DialogResult = true;
    }
}
