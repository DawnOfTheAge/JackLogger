using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;

namespace JackLogger.Views;

/// <summary>Minimal dialog that asks the user for a preset name.</summary>
public partial class SavePresetDialog : Window, INotifyPropertyChanged
{
    private string _presetName = string.Empty;

    public SavePresetDialog()
    {
        InitializeComponent();
        DataContext = this;
        Loaded += (_, _) => NameBox.Focus();
    }

    /// <summary>The name entered by the user.</summary>
    public string PresetName
    {
        get => _presetName;
        set
        {
            _presetName = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsNameValid));
        }
    }

    /// <summary>True when the entered name is non-empty.</summary>
    public bool IsNameValid => !string.IsNullOrWhiteSpace(PresetName);

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (!IsNameValid) return;
        DialogResult = true;
    }

    private void OnKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter && IsNameValid)
        {
            DialogResult = true;
            e.Handled = true;
        }
    }
}
