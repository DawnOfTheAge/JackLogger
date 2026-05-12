using System.Windows;
using JackLogger.ViewModels;

namespace JackLogger.Views;

/// <summary>Code-behind for <c>SettingsWindow.xaml</c>.</summary>
public partial class SettingsWindow : Window
{
    /// <summary>Initialises the settings window with a fresh <see cref="SettingsViewModel"/>.</summary>
    public SettingsWindow()
    {
        InitializeComponent();

        DataContext = new SettingsViewModel(
            App.SettingsService,
            App.TcpListenerService,
            App.ApplyTheme,
            App.ApplyLogToFile);
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        ((SettingsViewModel)DataContext).SaveCommand.Execute(null);
        DialogResult = true;
        Close();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
