namespace sim_monte_carlo;

public sealed class ParallelMetricsReducer
{
    private const int DefaultBlockRows = 64;
    private const int DefaultBlockCols = 64;

    public DailyMetrics Calculate(
        SimulationConfig config,
        byte[] currentGrid,
        byte[]? previousGrid = null,
        DailyMetrics? previousMetrics = null,
        int blockRows = DefaultBlockRows,
        int blockCols = DefaultBlockCols,
        int? cores = null)
    {
        MetricCounts.Validate(config, currentGrid, previousGrid, previousMetrics);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(blockRows);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(blockCols);

        var workerCount = cores ?? Environment.ProcessorCount;
        if (workerCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(cores));

        var blocksAcross = (config.Width - 1) / blockCols + 1;
        var blocksDown = (config.Height - 1) / blockRows + 1;
        var blockCount = checked(blocksAcross * blocksDown);
        var partials = new MetricCounts[blockCount];
        var options = new ParallelOptions { MaxDegreeOfParallelism = workerCount };

        Parallel.For(0, blockCount, options, blockIndex =>
        {
            var startX = blockIndex % blocksAcross * blockCols;
            var startY = blockIndex / blocksAcross * blockRows;
            var endX = startX + Math.Min(blockCols, config.Width - startX);
            var endY = startY + Math.Min(blockRows, config.Height - startY);
            var partial = new MetricCounts();

            for (var y = startY; y < endY; y++)
            {
                for (var x = startX; x < endX; x++)
                {
                    var index = y * config.Width + x;
                    partial.Observe(config, currentGrid, previousGrid, previousMetrics, index, x, y);
                }
            }

            partials[blockIndex] = partial;
        });

        // Group adjacent partials by pairs. Each iteration writes to the
        // first slot of its own pair, and the next level waits for them all.
        for (long stride = 1; stride < blockCount; stride *= 2)
        {
            var pairs = (int)((blockCount - 1L + stride) / (2 * stride));
            Parallel.For(0, pairs, options, pair =>
            {
                var left = (int)(2 * pair * stride);
                partials[left].Add(partials[left + (int)stride]);
            });
        }

        return partials[0].Finish(config, currentGrid.Length, previousMetrics);
    }

    public IReadOnlyList<DailyMetrics> CalculateSeries(
        SimulationConfig config,
        IReadOnlyList<byte[]> dailyGrids,
        int blockRows = DefaultBlockRows,
        int blockCols = DefaultBlockCols,
        int? cores = null)
    {
        ArgumentNullException.ThrowIfNull(dailyGrids);
        if (dailyGrids.Count == 0)
            throw new ArgumentException("At least one daily grid is required.", nameof(dailyGrids));

        var metrics = new DailyMetrics[dailyGrids.Count];
        metrics[0] = Calculate(config, dailyGrids[0], blockRows: blockRows, blockCols: blockCols, cores: cores);
        for (var day = 1; day < dailyGrids.Count; day++)
            metrics[day] = Calculate(config, dailyGrids[day], dailyGrids[day - 1], metrics[day - 1], blockRows, blockCols, cores);

        return metrics;
    }

    public SimulationComparisonResult CompareSimulators(
        SimulationConfig config,
        byte[] initialGrid,
        int blockRows = DefaultBlockRows,
        int blockCols = DefaultBlockCols,
        int? cores = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(initialGrid);

        var sequential = new SequentialSimulator().RunWithMetrics(config, initialGrid);
        var parallel = new BlockGridSimulator().RunWithMetrics(
            config,
            initialGrid,
            blockRows,
            blockCols,
            cores);
        var differences = new List<string>();
        var comparedDays = Math.Min(sequential.DailyMetrics.Count, parallel.DailyMetrics.Count);

        for (var day = 0; day < comparedDays; day++)
        {
            var sequentialMetrics = sequential.DailyMetrics[day];
            var parallelMetrics = parallel.DailyMetrics[day];

            if (sequentialMetrics.SusceptibleCount != parallelMetrics.SusceptibleCount ||
                sequentialMetrics.InfectedCount != parallelMetrics.InfectedCount ||
                sequentialMetrics.RecoveredCount != parallelMetrics.RecoveredCount ||
                sequentialMetrics.DeceasedCount != parallelMetrics.DeceasedCount)
            {
                differences.Add(
                    $"Day {day}: state counts differ " +
                    $"(sequential S/I/R/D={sequentialMetrics.SusceptibleCount}/{sequentialMetrics.InfectedCount}/{sequentialMetrics.RecoveredCount}/{sequentialMetrics.DeceasedCount}; " +
                    $"parallel S/I/R/D={parallelMetrics.SusceptibleCount}/{parallelMetrics.InfectedCount}/{parallelMetrics.RecoveredCount}/{parallelMetrics.DeceasedCount}).");
            }

            if (sequentialMetrics.NewInfectionsToday != parallelMetrics.NewInfectionsToday)
            {
                differences.Add(
                    $"Day {day}: new infections differ " +
                    $"(sequential {sequentialMetrics.NewInfectionsToday}; parallel {parallelMetrics.NewInfectionsToday}).");
            }

            if (sequentialMetrics.CumulativeInfections != parallelMetrics.CumulativeInfections)
            {
                differences.Add(
                    $"Day {day}: cumulative infections differ " +
                    $"(sequential {sequentialMetrics.CumulativeInfections}; parallel {parallelMetrics.CumulativeInfections}).");
            }

            if (sequentialMetrics.DailyInfectionsPerInfectious != parallelMetrics.DailyInfectionsPerInfectious)
                differences.Add($"Day {day}: daily infections per infectious person differ.");

            if (sequentialMetrics.EstimatedR0 != parallelMetrics.EstimatedR0)
            {
                differences.Add(
                    $"Day {day}: estimated R0 differs " +
                    $"(sequential {sequentialMetrics.EstimatedR0}; parallel {parallelMetrics.EstimatedR0}).");
            }
        }

        if (sequential.DailyMetrics.Count != parallel.DailyMetrics.Count)
        {
            differences.Add(
                $"Daily metric counts differ (sequential {sequential.DailyMetrics.Count}; " +
                $"parallel {parallel.DailyMetrics.Count}).");
        }

        var finalGridDifferenceCount = 0;
        var firstFinalGridDifference = -1;
        var finalLength = Math.Min(sequential.FinalGrid.Length, parallel.FinalGrid.Length);
        for (var index = 0; index < finalLength; index++)
        {
            if (sequential.FinalGrid[index] == parallel.FinalGrid[index])
                continue;

            if (firstFinalGridDifference < 0)
                firstFinalGridDifference = index;
            finalGridDifferenceCount++;
        }

        if (sequential.FinalGrid.Length != parallel.FinalGrid.Length)
        {
            differences.Add(
                $"Final grid lengths differ (sequential {sequential.FinalGrid.Length}; " +
                $"parallel {parallel.FinalGrid.Length}).");
        }
        if (finalGridDifferenceCount > 0)
        {
            differences.Add(
                $"Final grids differ at {finalGridDifferenceCount} cells; first difference at index {firstFinalGridDifference}.");
        }

        return new SimulationComparisonResult(
            differences.Count == 0,
            differences,
            sequential.FinalGrid,
            parallel.FinalGrid,
            sequential.DailyMetrics,
            parallel.DailyMetrics);
    }

}

public sealed record SimulationComparisonResult(
    bool IsEquivalent,
    IReadOnlyList<string> Differences,
    byte[] SequentialFinalGrid,
    byte[] ParallelFinalGrid,
    IReadOnlyList<DailyMetrics> SequentialMetrics,
    IReadOnlyList<DailyMetrics> ParallelMetrics)
{
    public string Report => IsEquivalent
        ? "No differences: daily metrics and final grid match."
        : $"Found {Differences.Count} difference(s):{Environment.NewLine}- {string.Join($"{Environment.NewLine}- ", Differences)}";
}
