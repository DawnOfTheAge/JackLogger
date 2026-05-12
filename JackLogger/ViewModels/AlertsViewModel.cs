using System.Collections.ObjectModel;
using System.Windows.Input;
using JackLogger.Helpers;
using JackLogger.Monitoring.Models;
using WpfBrush = System.Windows.Media.Brush;
using WpfColor = System.Windows.Media.Color;
using WpfSolidBrush = System.Windows.Media.SolidColorBrush;

namespace JackLogger.ViewModels;

/// <summary>View-model for the Alerts tab. Receives <see cref="AlertRecord"/> from the
/// monitoring engine (dispatched to the UI thread by the caller) and exposes them
/// as a newest-first observable list.</summary>
public sealed class AlertsViewModel : ObservableObject
{
    private int _unreadCount;

    public ObservableCollection<AlertRowViewModel> Alerts { get; } = new();

    /// <summary>Number of alerts added since the tab was last cleared.</summary>
    public int UnreadCount
    {
        get => _unreadCount;
        private set => SetProperty(ref _unreadCount, value);
    }

    public ICommand ClearAlertsCommand { get; }

    public AlertsViewModel()
    {
        ClearAlertsCommand = new RelayCommand(() =>
        {
            Alerts.Clear();
            UnreadCount = 0;
        });
    }

    /// <summary>Must be called on the UI thread.</summary>
    public void Add(AlertRecord record)
    {
        Alerts.Insert(0, new AlertRowViewModel(record));
        UnreadCount++;
    }
}

/// <summary>Wraps a single <see cref="AlertRecord"/> for display in the Alerts DataGrid.</summary>
public sealed class AlertRowViewModel
{
    public AlertRowViewModel(AlertRecord record)
    {
        AlertType   = record.AlertType == Monitoring.Models.AlertType.Rule ? "RULE" : "ANOMALY";
        TypeColor   = record.AlertType == Monitoring.Models.AlertType.Rule
                        ? new WpfSolidBrush(WpfColor.FromRgb(0x4A, 0x90, 0xD9))
                        : new WpfSolidBrush(WpfColor.FromRgb(0xAB, 0x47, 0xBC));
        Severity    = record.Severity.ToUpperInvariant();
        SeverityColor = record.Severity.ToLowerInvariant() switch
        {
            "critical" => new WpfSolidBrush(WpfColor.FromRgb(0xE5, 0x39, 0x35)),
            "high"     => new WpfSolidBrush(WpfColor.FromRgb(0xF4, 0x51, 0x1E)),
            "warning"  => new WpfSolidBrush(WpfColor.FromRgb(0xFB, 0xC0, 0x2D)),
            _          => new WpfSolidBrush(WpfColor.FromRgb(0x43, 0xA0, 0x47)),
        };
        Service     = record.Service;
        TriggeredAt = record.TriggeredAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
        Description = record.Description;
        Detail      = record.AlertType == Monitoring.Models.AlertType.Rule
                        ? $"Rule: {record.RuleName}"
                        : $"Metric: {record.MetricName}  z={record.ZScore:F2}σ  " +
                          $"current={record.CurrentValue:G4}  expected={record.ExpectedValue:G4}";
    }

    public string AlertType    { get; }
    public WpfBrush  TypeColor    { get; }
    public string Severity     { get; }
    public WpfBrush  SeverityColor { get; }
    public string Service      { get; }
    public string TriggeredAt  { get; }
    public string Description  { get; }
    /// <summary>Rule name or anomaly metric detail shown in the expanded tooltip.</summary>
    public string Detail       { get; }
}
