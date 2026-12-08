namespace sim_monte_carlo;

public sealed record DailyMetrics(
    int Day,
    int SusceptibleCount,
    int InfectedCount,
    int RecoveredCount,
    int DeceasedCount,
    int NewInfectionsToday,
    int CumulativeInfections,
    double EstimatedR0,
    double DailyInfectionsPerInfectious)
{
    public int RemovedCount => RecoveredCount + DeceasedCount;
}

public sealed class MetricsCalculator
{
    public DailyMetrics Calculate(
        SimulationConfig config,
        byte[] currentGrid,
        byte[]? previousGrid = null,
        DailyMetrics? previousMetrics = null)
    {
        MetricCounts.Validate(config, currentGrid, previousGrid, previousMetrics);
        var counts = new MetricCounts();

        for (var y = 0; y < config.Height; y++)
        {
            for (var x = 0; x < config.Width; x++)
            {
                var index = y * config.Width + x;
                counts.Observe(config, currentGrid, previousGrid, previousMetrics, index, x, y);
            }
        }

        return counts.Finish(config, currentGrid.Length, previousMetrics);
    }
}
