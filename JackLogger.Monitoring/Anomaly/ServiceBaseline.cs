namespace JackLogger.Monitoring.Anomaly;

/// <summary>
/// Exponential moving average for a single metric with online variance.
/// Update formula:
///   δ      = x - mean
///   mean  += α * δ
///   var    = (1-α) * (var + α * δ²)
///
/// This is the standard EW variance estimator (Welford-style incremental).
/// α = 0.001 → half-life ≈ 693 samples × 30s ≈ 5.8 hours.
/// </summary>
public sealed class MetricBaseline
{
    private readonly double _alpha;
    private double _mean;
    private double _var;
    private int    _sampleCount;

    public MetricBaseline(double alpha) => _alpha = alpha;

    public int    SampleCount => _sampleCount;
    public double Mean        => _mean;
    public double Variance    => _var;
    public double StdDev      => Math.Sqrt(_var);

    public void Update(double value)
    {
        if (_sampleCount == 0)
        {
            _mean = value;
            _var  = 0;
        }
        else
        {
            double delta = value - _mean;
            _var  = (1.0 - _alpha) * (_var + _alpha * delta * delta);
            _mean = _mean + _alpha * delta;
        }
        _sampleCount++;
    }

    /// <summary>
    /// Z-score of <paramref name="value"/> against the current baseline.
    /// Returns 0 when variance is too small to be meaningful (avoids division by near-zero).
    /// </summary>
    public double ZScore(double value)
    {
        const double epsilon = 1e-9;
        var stdDev = StdDev;
        return stdDev < epsilon ? 0.0 : (value - _mean) / stdDev;
    }
}

/// <summary>Groups the three tracked metrics for a single service.</summary>
public sealed class ServiceBaseline
{
    public MetricBaseline ErrorRate { get; }
    public MetricBaseline WarnRate  { get; }
    public MetricBaseline Volume    { get; }

    public ServiceBaseline(double alpha)
    {
        ErrorRate = new MetricBaseline(alpha);
        WarnRate  = new MetricBaseline(alpha);
        Volume    = new MetricBaseline(alpha);
    }
}
