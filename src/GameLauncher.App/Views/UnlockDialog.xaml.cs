using System.Windows;

namespace GameLauncher.App.Views;

public partial class UnlockDialog : Window
{
    public UnlockDialog()
        : this(
            "解锁受限内容",
            "输入访问密码后，本次会话可以查看和启动受限分类中的游戏。",
            "解锁")
    {
    }

    public UnlockDialog(string title, string description, string okButtonText)
    {
        InitializeComponent();
        Title = title;
        TitleText.Text = title;
        DescriptionText.Text = description;
        OkButton.Content = okButtonText;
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
        if (string.IsNullOrWhiteSpace(password))
        {
            ErrorText.Text = "请输入访问密码。";
            PasswordInput.Focus();
            return;
        }

        Password = password;
        DialogResult = true;
    }
}
