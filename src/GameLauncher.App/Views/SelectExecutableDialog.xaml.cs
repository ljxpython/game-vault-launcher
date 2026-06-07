using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using GameLauncher.Core.Models;

namespace GameLauncher.App.Views;

public partial class SelectExecutableDialog : Window, INotifyPropertyChanged
{
    private ExeCandidate? _selectedCandidate;

    public SelectExecutableDialog(string gameName, IReadOnlyList<ExeCandidate> candidates)
    {
        InitializeComponent();
        GameName = gameName;
        Candidates = new ObservableCollection<ExeCandidate>(candidates);
        SelectedCandidate = Candidates.FirstOrDefault();
        DataContext = this;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string GameName { get; }

    public ObservableCollection<ExeCandidate> Candidates { get; }

    public ExeCandidate? SelectedCandidate
    {
        get => _selectedCandidate;
        set
        {
            if (EqualityComparer<ExeCandidate?>.Default.Equals(_selectedCandidate, value))
            {
                return;
            }

            _selectedCandidate = value;
            OnPropertyChanged();
        }
    }

    private void OnOkClick(object sender, RoutedEventArgs e)
    {
        if (SelectedCandidate is null)
        {
            return;
        }

        DialogResult = true;
    }

    private void OnCandidateDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (SelectedCandidate is null)
        {
            return;
        }

        DialogResult = true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
