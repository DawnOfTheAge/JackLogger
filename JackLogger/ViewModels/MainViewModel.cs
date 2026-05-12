using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using JackLogger.Helpers;
using JackLogger.Models;
using JackLogger.Services;
using JackLoggerClient;

namespace JackLogger.ViewModels;

/// <summary>Primary view-model for <c>MainWindow</c>.</summary>
public sealed class MainViewModel : ObservableObject
{
    // ── backing collections ───────────────────────────────────────────────────
    private readonly ObservableCollection<LogEntryViewModel> _allEntries = new();
    private readonly ListCollectionView _filteredView;

    // ── filter state ──────────────────────────────────────────────────────────
    private DateTime? _filterFrom;
    private DateTime? _filterTo;
    private string _filterSource = string.Empty;
    private string _filterMethod = string.Empty;
    private string _filterSearch = string.Empty;
    private string _filterTags   = string.Empty;
    private bool   _isSeverityDropdownOpen;
    private bool   _suppressRefresh;

    // ── misc state ────────────────────────────────────────────────────────────
    private LogEntryViewModel? _selectedEntry;
    private bool _isListening;
    private string _listenerStatusText = "Stopped";
    private int _totalCount;
    private int _filteredCount;

    // ── services ──────────────────────────────────────────────────────────────
    private readonly TcpListenerService _tcpService;

    // ── events ────────────────────────────────────────────────────────────────
    /// <summary>Raised when the Settings window should be opened.</summary>
    public event EventHandler? OpenSettingsRequested;

    /// <summary>Raised when the Save Preset dialog should be shown.</summary>
    public event EventHandler? SavePresetRequested;

    /// <summary>Raised when the Rules editor window should be opened.</summary>
    public event EventHandler? OpenRulesEditorRequested;

    // ── constructor ───────────────────────────────────────────────────────────
    /// <summary>Initialises the view-model, wires up the filter, and subscribes to TCP events.</summary>
    public MainViewModel(TcpListenerService tcpService)
    {
        _tcpService = tcpService;

        // Build severity filter items
        SeverityFilters = new ObservableCollection<SeverityFilterItem>(
            Enum.GetValues<LogLevel>().Select(l => new SeverityFilterItem(l)));

        foreach (var item in SeverityFilters)
            item.PropertyChanged += (_, _) => RefreshFilter();

        // Build live-filtering collection view — newest entries first
        _filteredView = new ListCollectionView(_allEntries)
        {
            Filter = FilterEntry
        };
        _filteredView.SortDescriptions.Add(
            new SortDescription(nameof(LogEntryViewModel.Timestamp), ListSortDirection.Descending));

        // Track count changes
        _allEntries.CollectionChanged  += OnAllEntriesChanged;
        ((System.Collections.Specialized.INotifyCollectionChanged)_filteredView).CollectionChanged
            += OnFilteredViewChanged;

        // TCP events
        _tcpService.EntryReceived        += OnEntryReceived;
        _tcpService.ListeningStateChanged += OnListeningStateChanged;

        // Commands
        ClearLogCommand       = new RelayCommand(ExecuteClearLog);
        OpenSettingsCommand   = new RelayCommand(() => OpenSettingsRequested?.Invoke(this, EventArgs.Empty));
        ClearFiltersCommand   = new RelayCommand(ExecuteClearFilters);
        ToggleListenerCommand = new RelayCommand(ExecuteToggleListener);
        SavePresetCommand     = new RelayCommand(() => SavePresetRequested?.Invoke(this, EventArgs.Empty));
        LoadPresetCommand     = new RelayCommand(obj => { if (obj is FilterPreset p) ApplyPreset(p); });
        DeletePresetCommand   = new RelayCommand(obj => { if (obj is FilterPreset p) ExecuteDeletePreset(p); });
        EditRulesCommand      = new RelayCommand(() => OpenRulesEditorRequested?.Invoke(this, EventArgs.Empty));

        // Load persisted presets
        FilterPresets = new ObservableCollection<FilterPreset>(App.PresetService.Load());

        // Histogram
        Histogram = new HistogramViewModel(_allEntries);
        Histogram.RangeSelected += (from, to) =>
        {
            _suppressRefresh = true;
            try
            {
                FilterFrom = from;
                FilterTo   = to;
            }
            finally
            {
                _suppressRefresh = false;
                RefreshFilter();
            }
        };
    }

    // ── public collections ────────────────────────────────────────────────────

    /// <summary>The severity filter items shown in the dropdown.</summary>
    public ObservableCollection<SeverityFilterItem> SeverityFilters { get; }

    /// <summary>The filtered view of log entries, bound to the DataGrid.</summary>
    public ICollectionView FilteredEntries => _filteredView;

    /// <summary>Saved filter presets.</summary>
    public ObservableCollection<FilterPreset> FilterPresets { get; private set; } = null!;

    /// <summary>Time-bucketed entry counts for the histogram panel.</summary>
    public HistogramViewModel Histogram { get; private set; } = null!;

    /// <summary>Live alert stream shown in the Alerts tab.</summary>
    public AlertsViewModel Alerts { get; } = new();

    // ── filter properties ─────────────────────────────────────────────────────

    /// <summary>Lower bound timestamp filter.</summary>
    public DateTime? FilterFrom
    {
        get => _filterFrom;
        set { if (SetProperty(ref _filterFrom, value)) RefreshFilter(); }
    }

    /// <summary>Upper bound timestamp filter.</summary>
    public DateTime? FilterTo
    {
        get => _filterTo;
        set { if (SetProperty(ref _filterTo, value)) RefreshFilter(); }
    }

    /// <summary>Substring filter on the Source field (case-insensitive).</summary>
    public string FilterSource
    {
        get => _filterSource;
        set { if (SetProperty(ref _filterSource, value)) RefreshFilter(); }
    }

    /// <summary>Substring filter on the Method field (case-insensitive).</summary>
    public string FilterMethod
    {
        get => _filterMethod;
        set { if (SetProperty(ref _filterMethod, value)) RefreshFilter(); }
    }

    /// <summary>Substring search in the Message field (case-insensitive).</summary>
    public string FilterSearch
    {
        get => _filterSearch;
        set { if (SetProperty(ref _filterSearch, value)) RefreshFilter(); }
    }

    /// <summary>Comma-separated tags; an entry must contain ALL listed tags to pass.</summary>
    public string FilterTags
    {
        get => _filterTags;
        set { if (SetProperty(ref _filterTags, value)) RefreshFilter(); }
    }

    /// <summary>Controls the severity filter popup visibility.</summary>
    public bool IsSeverityDropdownOpen
    {
        get => _isSeverityDropdownOpen;
        set => SetProperty(ref _isSeverityDropdownOpen, value);
    }

    /// <summary>Summary text shown on the severity filter toggle button.</summary>
    public string SeverityFilterSummary
    {
        get
        {
            var checked_ = SeverityFilters.Where(f => f.IsChecked).ToArray();
            if (checked_.Length == SeverityFilters.Count) return "All Levels ▾";
            if (checked_.Length == 0)                     return "None ▾";
            return string.Join(", ", checked_.Select(f => f.Name.Substring(0, 1))) + " ▾";
        }
    }

    // ── misc properties ───────────────────────────────────────────────────────

    /// <summary>Currently selected entry; drives the detail panel.</summary>
    public LogEntryViewModel? SelectedEntry
    {
        get => _selectedEntry;
        set => SetProperty(ref _selectedEntry, value);
    }

    /// <summary>Whether the TCP listener is currently active.</summary>
    public bool IsListening
    {
        get => _isListening;
        private set => SetProperty(ref _isListening, value);
    }

    /// <summary>Text shown next to the listener status indicator.</summary>
    public string ListenerStatusText
    {
        get => _listenerStatusText;
        private set => SetProperty(ref _listenerStatusText, value);
    }

    /// <summary>Total number of received entries (unfiltered).</summary>
    public int TotalCount
    {
        get => _totalCount;
        private set => SetProperty(ref _totalCount, value);
    }

    /// <summary>Number of entries currently passing the active filters.</summary>
    public int FilteredCount
    {
        get => _filteredCount;
        private set => SetProperty(ref _filteredCount, value);
    }

    // ── commands ──────────────────────────────────────────────────────────────

    /// <summary>Clears the in-memory log after user confirmation.</summary>
    public RelayCommand ClearLogCommand { get; }

    /// <summary>Opens the Settings window.</summary>
    public RelayCommand OpenSettingsCommand { get; }

    /// <summary>Resets all filter controls to their defaults.</summary>
    public RelayCommand ClearFiltersCommand { get; }

    /// <summary>Starts or stops the TCP listener.</summary>
    public RelayCommand ToggleListenerCommand { get; }

    /// <summary>Raises <see cref="SavePresetRequested"/> so the view can show a name dialog.</summary>
    public RelayCommand SavePresetCommand { get; }

    /// <summary>Applies a <see cref="FilterPreset"/> passed as the command parameter.</summary>
    public RelayCommand LoadPresetCommand { get; }

    /// <summary>Removes a <see cref="FilterPreset"/> passed as the command parameter.</summary>
    public RelayCommand DeletePresetCommand { get; }

    /// <summary>Opens rules.yaml in the default system text editor.</summary>
    public RelayCommand EditRulesCommand { get; }

    // ── public methods ────────────────────────────────────────────────────────

    /// <summary>
    /// Called by the view after settings change to refresh row colors and re-filter.
    /// </summary>
    public void RefreshAfterSettingsChange()
    {
        _filteredView.Refresh();
        // Force row background re-evaluation by re-binding (handled via DataTrigger refresh)
    }

    // ── private helpers ───────────────────────────────────────────────────────

    private void OnEntryReceived(LogEntry entry)
    {
        App.FileLoggerService.WriteEntry(entry);

        Application.Current.Dispatcher.InvokeAsync(() =>
        {
            var vm = new LogEntryViewModel(entry);
            _allEntries.Add(vm);
        });
    }

    private void OnListeningStateChanged(bool listening)
    {
        Application.Current.Dispatcher.InvokeAsync(() =>
        {
            IsListening = listening;
            ListenerStatusText = listening
                ? $"Listening on port {_tcpService.Port}"
                : "Stopped";
        });
    }

    private void OnAllEntriesChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => TotalCount = _allEntries.Count;

    private void OnFilteredViewChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => FilteredCount = _filteredView.Count;

    private void RefreshFilter()
    {
        if (_suppressRefresh) return;
        _filteredView.Refresh();
        OnPropertyChanged(nameof(SeverityFilterSummary));
        FilteredCount = _filteredView.Count;
    }

    private bool FilterEntry(object obj)
    {
        if (obj is not LogEntryViewModel vm) return false;

        // ── severity ─────────────────────────────────────────────────────────
        var severityItem = SeverityFilters.FirstOrDefault(f => f.Level == vm.Severity);
        if (severityItem is null || !severityItem.IsChecked) return false;

        // ── from / to timestamp (use typed LocalTimestamp; entries with invalid
        //    timestamps are treated as having no timestamp and always pass) ────
        if (vm.LocalTimestamp != DateTime.MinValue)
        {
            if (FilterFrom.HasValue && vm.LocalTimestamp < FilterFrom.Value) return false;
            if (FilterTo.HasValue   && vm.LocalTimestamp > FilterTo.Value)   return false;
        }

        // ── source ───────────────────────────────────────────────────────────
        if (!string.IsNullOrWhiteSpace(FilterSource) &&
            !vm.Source.Contains(FilterSource, StringComparison.OrdinalIgnoreCase))
            return false;

        // ── method ───────────────────────────────────────────────────────────
        if (!string.IsNullOrWhiteSpace(FilterMethod) &&
            !vm.Method.Contains(FilterMethod, StringComparison.OrdinalIgnoreCase))
            return false;

        // ── message search ───────────────────────────────────────────────────
        if (!string.IsNullOrWhiteSpace(FilterSearch) &&
            !vm.Message.Contains(FilterSearch, StringComparison.OrdinalIgnoreCase))
            return false;

        // ── tags (entry must contain ALL specified tags) ──────────────────────
        if (!string.IsNullOrWhiteSpace(FilterTags))
        {
            var required = FilterTags
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(t => t.Length > 0)
                .ToArray();
            if (required.Length > 0)
            {
                var entryTags = vm.Entry.Tags;
                if (!required.All(r => entryTags.Any(t =>
                        t.Equals(r, StringComparison.OrdinalIgnoreCase))))
                    return false;
            }
        }

        return true;
    }

    private void ExecuteClearLog()
    {
        var result = MessageBox.Show(
            "Clear all log entries?", "Confirm Clear",
            MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (result == MessageBoxResult.Yes)
        {
            _allEntries.Clear();
            LogEntryViewModel.ResetId();
            SelectedEntry = null;
        }
    }

    /// <summary>
    /// Called by the view after the user confirms a preset name.
    /// Creates a snapshot of the current filter state and persists it.
    /// </summary>
    public void CommitSavePreset(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return;

        var existing = FilterPresets.FirstOrDefault(p =>
            p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        if (existing is not null)
        {
            var answer = MessageBox.Show(
                $"A preset named \"{existing.Name}\" already exists. Overwrite it?",
                "Confirm Overwrite", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;
            FilterPresets.Remove(existing);
        }

        var preset = new FilterPreset
        {
            Name              = name.Trim(),
            FilterFrom        = FilterFrom,
            FilterTo          = FilterTo,
            FilterSource      = FilterSource,
            FilterMethod      = FilterMethod,
            FilterSearch      = FilterSearch,
            FilterTags        = FilterTags,
            EnabledSeverities = SeverityFilters
                .Where(f => f.IsChecked)
                .Select(f => f.Level.ToString())
                .ToList()
        };

        FilterPresets.Add(preset);
        App.PresetService.Save(FilterPresets);
    }

    private void ApplyPreset(FilterPreset preset)
    {
        _suppressRefresh = true;
        try
        {
            FilterFrom   = preset.FilterFrom;
            FilterTo     = preset.FilterTo;
            FilterSource = preset.FilterSource;
            FilterMethod = preset.FilterMethod;
            FilterSearch = preset.FilterSearch;
            FilterTags   = preset.FilterTags;

            foreach (var item in SeverityFilters)
                item.IsChecked = preset.EnabledSeverities
                    .Contains(item.Level.ToString(), StringComparer.OrdinalIgnoreCase);
        }
        finally
        {
            _suppressRefresh = false;
            RefreshFilter();
        }
    }

    private void ExecuteDeletePreset(FilterPreset preset)
    {
        FilterPresets.Remove(preset);
        App.PresetService.Save(FilterPresets);
    }

    private void ExecuteClearFilters()
    {
        FilterFrom   = null;
        FilterTo     = null;
        FilterSource = string.Empty;
        FilterMethod = string.Empty;
        FilterSearch = string.Empty;
        FilterTags   = string.Empty;
        foreach (var item in SeverityFilters)
            item.IsChecked = true;
    }

    private async void ExecuteToggleListener()
    {
        if (_tcpService.IsListening)
            await _tcpService.StopAsync();
        else
            await _tcpService.StartAsync();
    }
}
