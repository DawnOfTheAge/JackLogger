using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Threading;
using JackLogger.Helpers;
using JackLogger.Models;
using JackLoggerClient;

namespace JackLogger.ViewModels;

/// <summary>Computes time-bucketed log entry counts for the histogram view.</summary>
public sealed class HistogramViewModel : ObservableObject
{
    private readonly ObservableCollection<LogEntryViewModel> _source;
    private IReadOnlyList<HistogramBucket> _buckets = Array.Empty<HistogramBucket>();
    private int  _maxTotal;
    private bool _recomputePending;

    public HistogramViewModel(ObservableCollection<LogEntryViewModel> source)
    {
        _source = source;
        _source.CollectionChanged += OnSourceChanged;
    }

    // ── properties ────────────────────────────────────────────────────────────

    /// <summary>Time-bucketed bar data; one element per bucket.</summary>
    public IReadOnlyList<HistogramBucket> Buckets
    {
        get => _buckets;
        private set { _buckets = value; OnPropertyChanged(); }
    }

    /// <summary>Maximum total count across all buckets; used to scale bar heights.</summary>
    public int MaxTotal
    {
        get => _maxTotal;
        private set => SetProperty(ref _maxTotal, value);
    }

    // ── events ────────────────────────────────────────────────────────────────

    /// <summary>Raised (on the UI thread) when the user selects a time range.</summary>
    public event Action<DateTime, DateTime>? RangeSelected;

    /// <summary>Called by <see cref="Views.HistogramControl"/> when the user clicks or drags.</summary>
    public void NotifyRangeSelected(DateTime from, DateTime to) =>
        RangeSelected?.Invoke(from, to);

    // ── private ───────────────────────────────────────────────────────────────

    private void OnSourceChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => ScheduleRecompute();

    private void ScheduleRecompute()
    {
        if (_recomputePending) return;
        _recomputePending = true;
        Application.Current?.Dispatcher.InvokeAsync(
            () => { _recomputePending = false; DoRecompute(); },
            DispatcherPriority.Background);
    }

    private void DoRecompute()
    {
        if (_source.Count == 0)
        {
            Buckets  = Array.Empty<HistogramBucket>();
            MaxTotal = 0;
            return;
        }

        var points = new List<(DateTime ts, LogLevel level)>(_source.Count);
        foreach (var vm in _source)
        {
            if (vm.LocalTimestamp != DateTime.MinValue)
                points.Add((vm.LocalTimestamp, vm.Severity));
        }

        if (points.Count == 0)
        {
            Buckets  = Array.Empty<HistogramBucket>();
            MaxTotal = 0;
            return;
        }

        var minTs    = points.Min(x => x.ts);
        var maxTs    = points.Max(x => x.ts);
        var interval = ChooseInterval(maxTs - minTs);
        var origin   = FloorToInterval(minTs, interval);
        var count    = (int)Math.Ceiling((maxTs - origin).TotalSeconds / interval.TotalSeconds);
        count = Math.Max(1, Math.Min(count, 300));

        var buckets = new HistogramBucket[count];
        for (var i = 0; i < count; i++)
            buckets[i] = new HistogramBucket(origin + interval * i, origin + interval * (i + 1));

        foreach (var (ts, level) in points)
        {
            var idx = (int)((ts - origin).TotalSeconds / interval.TotalSeconds);
            if ((uint)idx < (uint)count)
            {
                var b = buckets[idx];
                b.Counts.TryGetValue(level, out var c);
                b.Counts[level] = c + 1;
            }
        }

        Buckets  = buckets;
        MaxTotal = buckets.Length > 0 ? buckets.Max(b => b.Total) : 0;
    }

    private static TimeSpan ChooseInterval(TimeSpan span)
    {
        const int target = 60;
        var s = span.TotalSeconds / target;
        if (s <= 1)      return TimeSpan.FromSeconds(1);
        if (s <= 5)      return TimeSpan.FromSeconds(5);
        if (s <= 15)     return TimeSpan.FromSeconds(15);
        if (s <= 30)     return TimeSpan.FromSeconds(30);
        if (s <= 60)     return TimeSpan.FromMinutes(1);
        if (s <= 300)    return TimeSpan.FromMinutes(5);
        if (s <= 600)    return TimeSpan.FromMinutes(10);
        if (s <= 1800)   return TimeSpan.FromMinutes(30);
        if (s <= 3600)   return TimeSpan.FromHours(1);
        if (s <= 21600)  return TimeSpan.FromHours(6);
        if (s <= 43200)  return TimeSpan.FromHours(12);
        return TimeSpan.FromDays(1);
    }

    private static DateTime FloorToInterval(DateTime dt, TimeSpan interval) =>
        interval.Ticks == 0
            ? dt
            : new DateTime(dt.Ticks / interval.Ticks * interval.Ticks, dt.Kind);
}
