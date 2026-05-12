using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using WpfBrush     = System.Windows.Media.Brush;
using WpfSolidBrush = System.Windows.Media.SolidColorBrush;
using WpfBrushes   = System.Windows.Media.Brushes;
using WpfColor     = System.Windows.Media.Color;
using WpfColors    = System.Windows.Media.Colors;
using WpfFontFamily = System.Windows.Media.FontFamily;
using WpfRect      = System.Windows.Shapes.Rectangle;
using WpfLine      = System.Windows.Shapes.Line;
using WpfMouseEventArgs = System.Windows.Input.MouseEventArgs;
using WpfUserControl   = System.Windows.Controls.UserControl;
using WpfPanel        = System.Windows.Controls.Panel;
using WpfSize         = System.Windows.Size;
using JackLogger.Models;
using JackLogger.Services;
using JackLogger.ViewModels;
using JackLoggerClient;

namespace JackLogger.Views;

public partial class HistogramControl : WpfUserControl
{
    // ── Layout constants ──────────────────────────────────────────────────────
    private const double PadLeft   = 44;
    private const double PadRight  = 8;
    private const double PadTop    = 8;
    private const double PadBottom = 24;

    // ── Render state (written in Redraw, read by mouse handlers) ─────────────
    private IReadOnlyList<HistogramBucket> _renderedBuckets = Array.Empty<HistogramBucket>();
    private double _plotLeft, _plotTop, _plotWidth, _plotHeight;

    // ── Mouse state ───────────────────────────────────────────────────────────
    private double    _dragStartX;
    private bool      _isDragging;

    // ── Persistent overlay elements (recreated in Redraw) ────────────────────
    private WpfRect? _hoverOverlay;
    private WpfRect? _selectionOverlay;

    // ── Level draw order: Trace at bottom, Critical at top ───────────────────
    private static readonly LogLevel[] LevelOrder =
        Enum.GetValues<LogLevel>().OrderBy(l => (int)l).ToArray();

    // ── DependencyProperty: ViewModel ─────────────────────────────────────────
    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel), typeof(HistogramViewModel), typeof(HistogramControl),
            new PropertyMetadata(null, OnViewModelChanged));

    public HistogramViewModel? ViewModel
    {
        get => (HistogramViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    private static void OnViewModelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var ctrl = (HistogramControl)d;
        if (e.OldValue is HistogramViewModel oldVm)
            oldVm.PropertyChanged -= ctrl.OnViewModelPropertyChanged;
        if (e.NewValue is HistogramViewModel newVm)
            newVm.PropertyChanged += ctrl.OnViewModelPropertyChanged;
        ctrl.Redraw();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(HistogramViewModel.Buckets)
                           or nameof(HistogramViewModel.MaxTotal))
            Redraw();
    }

    // ── Constructor ───────────────────────────────────────────────────────────
    public HistogramControl()
    {
        InitializeComponent();

        // Auto-update background when theme swaps
        ChartCanvas.SetResourceReference(Canvas.BackgroundProperty, "SecondaryBackgroundBrush");

        SizeChanged += (_, _) => Redraw();

        Loaded += (_, _) =>
        {
            LevelColorService.AppearanceChanged += OnAppearanceChanged;
            Redraw();
        };
        Unloaded += (_, _) => LevelColorService.AppearanceChanged -= OnAppearanceChanged;
    }

    private void OnAppearanceChanged() => Dispatcher.InvokeAsync(Redraw);

    // ── Public API ────────────────────────────────────────────────────────────
    public void Redraw()
    {
        if (!IsLoaded) return;
        if (ChartCanvas.ActualWidth < 1 || ChartCanvas.ActualHeight < 1) return;

        _hoverOverlay     = null;
        _selectionOverlay = null;
        ChartCanvas.Children.Clear();

        // Theme brushes (re-read on every redraw so they track the live theme)
        var fgBrush     = (TryFindResource("AppForegroundBrush") as WpfBrush)      ?? WpfBrushes.White;
        var borderBrush = (TryFindResource("BorderBrush")        as WpfBrush)      ?? WpfBrushes.DimGray;
        var accentBrush = (TryFindResource("AccentBrush")        as WpfSolidBrush) ?? new WpfSolidBrush(WpfColors.CornflowerBlue);

        double cw = ChartCanvas.ActualWidth;
        double ch = ChartCanvas.ActualHeight;

        _plotLeft   = PadLeft;
        _plotTop    = PadTop;
        _plotWidth  = cw - PadLeft - PadRight;
        _plotHeight = ch - PadTop - PadBottom;

        if (_plotWidth < 1 || _plotHeight < 1) return;

        var buckets  = ViewModel?.Buckets  ?? Array.Empty<HistogramBucket>();
        var maxTotal = ViewModel?.MaxTotal ?? 0;
        _renderedBuckets = buckets;

        double plotBottom = _plotTop + _plotHeight;
        double plotRight  = _plotLeft + _plotWidth;

        // ── Empty state ───────────────────────────────────────────────────────
        if (buckets.Count == 0 || maxTotal == 0)
        {
            PutLabel("No log data", cw / 2, ch / 2, borderBrush, 11, TextAlignment.Center, centerVertical: true);
            AddOverlays(accentBrush);
            return;
        }

        // ── Grid lines ────────────────────────────────────────────────────────
        PutLine(_plotLeft, plotBottom,          plotRight, plotBottom,                        borderBrush, 1.0);
        PutLine(_plotLeft, _plotTop + _plotHeight * 0.5, plotRight, _plotTop + _plotHeight * 0.5, borderBrush, 0.25);
        PutLine(_plotLeft, _plotTop,            plotRight, _plotTop,                          borderBrush, 0.12);
        PutLine(_plotLeft, _plotTop,            _plotLeft, plotBottom,                        borderBrush, 0.5);

        // ── Y-axis labels ─────────────────────────────────────────────────────
        PutLabel(maxTotal.ToString(), _plotLeft - 2, _plotTop - 1,       fgBrush, 9, TextAlignment.Right);
        PutLabel("0",                 _plotLeft - 2, plotBottom - 10,     fgBrush, 9, TextAlignment.Right);

        // ── Bars ──────────────────────────────────────────────────────────────
        int    n        = buckets.Count;
        double barAreaW = _plotWidth / n;
        double gap      = Math.Max(1.0, barAreaW * 0.12);
        double barW     = Math.Max(1.0, barAreaW - gap);

        for (int i = 0; i < n; i++)
        {
            var    bucket = buckets[i];
            double barX   = _plotLeft + i * barAreaW + gap / 2;
            double cumH   = 0;

            foreach (var level in LevelOrder)
            {
                int cnt = bucket.GetCount(level);
                if (cnt == 0) continue;

                double segH = (double)cnt / maxTotal * _plotHeight;
                if (segH < 0.5) continue;

                var brush = LevelColorService.GetBrush(level);
                brush.Freeze();

                var rect = new WpfRect
                {
                    Width               = barW,
                    Height              = segH,
                    Fill                = brush,
                    SnapsToDevicePixels = true
                };
                Canvas.SetLeft(rect, barX);
                Canvas.SetTop(rect,  plotBottom - cumH - segH);
                ChartCanvas.Children.Add(rect);
                cumH += segH;
            }
        }

        // ── X-axis labels ─────────────────────────────────────────────────────
        string fmt  = ChooseLabelFormat(buckets);
        int    step = Math.Max(1, n / 5);
        var    labeled = new HashSet<int>();

        for (int i = 0; i < n; i += step)
        {
            labeled.Add(i);
            double cx = _plotLeft + i * barAreaW + barAreaW / 2;
            PutLabel(buckets[i].Start.ToString(fmt), cx, plotBottom + 3, fgBrush, 9, TextAlignment.Center);
        }

        // Always label the last bucket if not already labeled
        if (n > 1 && !labeled.Contains(n - 1))
        {
            double cx = _plotLeft + (n - 1) * barAreaW + barAreaW / 2;
            PutLabel(buckets[n - 1].Start.ToString(fmt), cx, plotBottom + 3, fgBrush, 9, TextAlignment.Center);
        }

        AddOverlays(accentBrush);
    }

    // ── Drawing helpers ───────────────────────────────────────────────────────
    private void PutLine(double x1, double y1, double x2, double y2, WpfBrush stroke, double opacity)
    {
        var l = new WpfLine
        {
            X1 = x1, Y1 = y1, X2 = x2, Y2 = y2,
            Stroke              = stroke,
            StrokeThickness     = 1,
            Opacity             = opacity,
            SnapsToDevicePixels = true
        };
        ChartCanvas.Children.Add(l);
    }

    private void PutLabel(string text, double centerX, double topY, WpfBrush fg,
                          double fontSize, TextAlignment align, bool centerVertical = false)
    {
        const double labelW = 66;
        var tb = new TextBlock
        {
            Text          = text,
            Foreground    = fg,
            FontSize      = fontSize,
            FontFamily    = new WpfFontFamily("Consolas, Courier New"),
            TextAlignment = align,
            Width         = labelW
        };
        double leftX = align == TextAlignment.Center ? centerX - labelW / 2
                     : align == TextAlignment.Right  ? centerX - labelW
                     : centerX;
        Canvas.SetLeft(tb, leftX);
        if (centerVertical)
        {
            tb.Measure(new WpfSize(labelW, double.PositiveInfinity));
            Canvas.SetTop(tb, topY - tb.DesiredSize.Height / 2);
        }
        else
        {
            Canvas.SetTop(tb, topY);
        }
        ChartCanvas.Children.Add(tb);
    }

    private void AddOverlays(WpfSolidBrush accentBrush)
    {
        _hoverOverlay = new WpfRect
        {
            Fill             = new WpfSolidBrush(WpfColor.FromArgb(35, 128, 128, 128)),
            Visibility       = Visibility.Collapsed,
            IsHitTestVisible = false
        };
        WpfPanel.SetZIndex(_hoverOverlay, 10);
        ChartCanvas.Children.Add(_hoverOverlay);

        _selectionOverlay = new WpfRect
        {
            Fill = new WpfSolidBrush(WpfColor.FromArgb(
                       50, accentBrush.Color.R, accentBrush.Color.G, accentBrush.Color.B)),
            Stroke          = accentBrush,
            StrokeThickness = 1,
            Visibility      = Visibility.Collapsed,
            IsHitTestVisible = false
        };
        WpfPanel.SetZIndex(_selectionOverlay, 11);
        ChartCanvas.Children.Add(_selectionOverlay);
    }

    private static string ChooseLabelFormat(IReadOnlyList<HistogramBucket> buckets)
    {
        if (buckets.Count == 0) return "HH:mm";
        var span = buckets[^1].End - buckets[0].Start;
        if (span.TotalDays    >= 2) return "MM/dd";
        if (span.TotalDays    >= 1) return "MM/dd HH:mm";
        if (span.TotalHours   >= 1) return "HH:mm";
        return "HH:mm:ss";
    }

    // ── Mouse events ──────────────────────────────────────────────────────────
    private void Canvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragStartX = e.GetPosition(ChartCanvas).X;
        _isDragging = true;
        ChartCanvas.CaptureMouse();

        if (_selectionOverlay is not null)
        {
            Canvas.SetLeft(_selectionOverlay, _dragStartX);
            Canvas.SetTop(_selectionOverlay, _plotTop);
            _selectionOverlay.Height    = _plotHeight;
            _selectionOverlay.Width     = 0;
            _selectionOverlay.Visibility = Visibility.Visible;
        }
    }

    private void Canvas_MouseMove(object sender, WpfMouseEventArgs e)
    {
        var x = e.GetPosition(ChartCanvas).X;

        if (_isDragging && _selectionOverlay is not null)
        {
            Canvas.SetLeft(_selectionOverlay, Math.Min(x, _dragStartX));
            _selectionOverlay.Width = Math.Abs(x - _dragStartX);
        }
        else
        {
            UpdateHoverOverlay(x);
        }
    }

    private void Canvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragging) return;
        _isDragging = false;
        ChartCanvas.ReleaseMouseCapture();

        if (_selectionOverlay is not null)
            _selectionOverlay.Visibility = Visibility.Collapsed;

        if (ViewModel is null || _renderedBuckets.Count == 0) return;

        var x    = e.GetPosition(ChartCanvas).X;
        var drag = Math.Abs(x - _dragStartX);

        if (drag < 5)
        {
            // Single-bucket click
            int idx = XToBucketIndex(x);
            if (idx >= 0)
            {
                var b = _renderedBuckets[idx];
                ViewModel.NotifyRangeSelected(b.Start, b.End.AddTicks(-1));
            }
        }
        else
        {
            // Brush — snap to bucket boundaries
            int fromIdx = XToBucketIndex(Math.Min(_dragStartX, x));
            int toIdx   = XToBucketIndex(Math.Max(_dragStartX, x));
            if (fromIdx >= 0 && toIdx >= 0)
                ViewModel.NotifyRangeSelected(
                    _renderedBuckets[fromIdx].Start,
                    _renderedBuckets[toIdx].End.AddTicks(-1));
        }
    }

    private void Canvas_MouseLeave(object sender, WpfMouseEventArgs e)
    {
        if (_isDragging)
        {
            _isDragging = false;
            ChartCanvas.ReleaseMouseCapture();
            if (_selectionOverlay is not null)
                _selectionOverlay.Visibility = Visibility.Collapsed;
        }
        if (_hoverOverlay is not null)
            _hoverOverlay.Visibility = Visibility.Collapsed;
    }

    // ── Coordinate helpers ────────────────────────────────────────────────────
    private void UpdateHoverOverlay(double x)
    {
        if (_hoverOverlay is null || _renderedBuckets.Count == 0) return;
        int idx = XToBucketIndex(x);
        if (idx >= 0)
        {
            double barAreaW = _plotWidth / _renderedBuckets.Count;
            Canvas.SetLeft(_hoverOverlay, _plotLeft + idx * barAreaW);
            Canvas.SetTop(_hoverOverlay, _plotTop);
            _hoverOverlay.Width      = barAreaW;
            _hoverOverlay.Height     = _plotHeight;
            _hoverOverlay.Visibility = Visibility.Visible;
        }
        else
        {
            _hoverOverlay.Visibility = Visibility.Collapsed;
        }
    }

    private int XToBucketIndex(double x)
    {
        if (_renderedBuckets.Count == 0 || _plotWidth <= 0) return -1;
        double rel = x - _plotLeft;
        if (rel < 0 || rel > _plotWidth) return -1;
        int idx = (int)(rel / (_plotWidth / _renderedBuckets.Count));
        return Math.Max(0, Math.Min(idx, _renderedBuckets.Count - 1));
    }
}
