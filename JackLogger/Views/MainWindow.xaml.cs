using System.Windows;
using JackLogger.Services;
using JackLogger.ViewModels;

namespace JackLogger.Views;

/// <summary>Code-behind for <c>MainWindow.xaml</c>. Contains only view-level interactions.</summary>
public partial class MainWindow : Window
{
    private MainViewModel ViewModel => (MainViewModel)DataContext;

    /// <summary>Initialises the window and wires up view-level events.</summary>
    public MainWindow()
    {
        InitializeComponent();

        var vm = new MainViewModel(App.TcpListenerService);
        DataContext = vm;

        vm.OpenSettingsRequested += OnOpenSettingsRequested;
        vm.SavePresetRequested   += OnSavePresetRequested;
        vm.OpenRulesEditorRequested += OnOpenRulesEditorRequested;

        // Feed every received log entry into the monitoring engine
        App.TcpListenerService.EntryReceived += App.MonitoringService.FeedEntry;

        // Push fired alerts to the Alerts tab (dispatch to UI thread)
        App.MonitoringService.AlertEmitted += alert =>
            Dispatcher.InvokeAsync(() => vm.Alerts.Add(alert));

        Loaded  += OnLoaded;
        Closing += OnClosing;
    }

    // ── event handlers ────────────────────────────────────────────────────────

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        await App.TcpListenerService.StartAsync(App.Settings.ListenerPort);
    }

    private async void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        await App.TcpListenerService.StopAsync();
    }

    private void OnOpenSettingsRequested(object? sender, EventArgs e)
    {
        var settings = new SettingsWindow();
        settings.Owner = this;
        if (settings.ShowDialog() == true)
        {
            // Refresh grid row colors after potential color setting changes
            App.Settings = App.SettingsService.Load();
            LevelColorService.UpdateColors(App.Settings.LevelColors);
            ViewModel.RefreshAfterSettingsChange();
        }
    }

    private void OnSavePresetRequested(object? sender, EventArgs e)
    {
        var dialog = new SavePresetDialog { Owner = this };
        if (dialog.ShowDialog() == true)
            ViewModel.CommitSavePreset(dialog.PresetName);
    }

    private void OnOpenRulesEditorRequested(object? sender, EventArgs e)
    {
        var editor = new RulesEditorWindow { Owner = this };
        editor.ShowDialog();
    }
}