namespace sim_monte_carlo;

public sealed class ParallelMetricsReducer
{
    private const int DefaultBlockRows = 64;
    private const int DefaultBlockCols = 64;

    public DailyMetrics Calculate(
        SimulationConfig config,
        byte[] currentGrid,
        byte[]? previousGrid = null,
        int day = 0,
        int blockRows = DefaultBlockRows,
        int blockCols = DefaultBlockCols,
        int? cores = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(currentGrid);

        if (day < 0)
            throw new ArgumentOutOfRangeException(nameof(day), "Day cannot be negative.");
        if (blockRows <= 0)
            throw new ArgumentOutOfRangeException(nameof(blockRows), "Block rows must be positive.");
        if (blockCols <= 0)
            throw new ArgumentOutOfRangeException(nameof(blockCols), "Block columns must be positive.");

        var workerCount = cores ?? Environment.ProcessorCount;
        if (workerCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(cores), "Cores must be positive.");

        var cellCount = checked(config.Width * config.Height);
        if (currentGrid.Length != cellCount)
            throw new ArgumentException($"Grid length must be {cellCount} for the configured dimensions.", nameof(currentGrid));
        if (currentGrid.Length == 0)
            throw new ArgumentException("Grid must contain at least one cell.", nameof(currentGrid));
        if (previousGrid is not null && previousGrid.Length != currentGrid.Length)
            throw new ArgumentException("Current and previous grids must have the same length.", nameof(previousGrid));

        var blocksAcross = (config.Width - 1) / blockCols + 1;
        var blocksDown = (config.Height - 1) / blockRows + 1;
        var blockCount = checked(blocksAcross * blocksDown);
        var partials = new BlockCounts[blockCount];
        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = workerCount
        };

        Parallel.For(0, blockCount, parallelOptions, blockIndex =>
        {
            var blockX = blockIndex % blocksAcross;
            var blockY = blockIndex / blocksAcross;
            var startX = blockX * blockCols;
            var startY = blockY * blockRows;
            var endX = startX + Math.Min(blockCols, config.Width - startX);
            var endY = startY + Math.Min(blockRows, config.Height - startY);
            var partial = new BlockCounts();

            for (var y = startY; y < endY; y++)
            {
                var rowStart = y * config.Width;
                for (var x = startX; x < endX; x++)
                {
                    var index = rowStart + x;
                    var currentState = currentGrid[index];
                    if (currentState > (byte)CellState.Fallecido)
                    {
                        partial.FirstInvalidCurrentIndex = Math.Min(partial.FirstInvalidCurrentIndex, index);
                        continue;
                    }

                    switch ((CellState)currentState)
                    {
                        case CellState.Susceptible:
                            partial.SusceptibleCount++;
                            break;
                        case CellState.Infectado:
                            partial.InfectedCount++;
                            break;
                        case CellState.Recuperado:
                            partial.RecoveredCount++;
                            break;
                        case CellState.Fallecido:
                            partial.DeceasedCount++;
                            break;
                    }

                    if (previousGrid is null)
                        continue;

                    var previousState = previousGrid[index];
                    if (previousState > (byte)CellState.Fallecido)
                    {
                        partial.FirstInvalidPreviousIndex = Math.Min(partial.FirstInvalidPreviousIndex, index);
                        continue;
                    }

                    if (previousState == (byte)CellState.Infectado)
                        partial.PreviousInfectedCount++;
                    if (previousState == (byte)CellState.Susceptible &&
                        currentState == (byte)CellState.Infectado)
                    {
                        partial.NewInfectionsToday++;
                    }
                }
            }

            partials[blockIndex] = partial;
        });

        var firstInvalidCurrentIndex = int.MaxValue;
        var firstInvalidPreviousIndex = int.MaxValue;
        var susceptibleCount = 0;
        var infectedCount = 0;
        var recoveredCount = 0;
        var deceasedCount = 0;
        var newInfectionsToday = 0;
        var previousInfectedCount = 0;

        foreach (var partial in partials)
        {
            firstInvalidCurrentIndex = Math.Min(firstInvalidCurrentIndex, partial.FirstInvalidCurrentIndex);
            firstInvalidPreviousIndex = Math.Min(firstInvalidPreviousIndex, partial.FirstInvalidPreviousIndex);
            susceptibleCount += partial.SusceptibleCount;
            infectedCount += partial.InfectedCount;
            recoveredCount += partial.RecoveredCount;
            deceasedCount += partial.DeceasedCount;
            newInfectionsToday += partial.NewInfectionsToday;
            previousInfectedCount += partial.PreviousInfectedCount;
        }

        if (firstInvalidCurrentIndex != int.MaxValue &&
            firstInvalidCurrentIndex <= firstInvalidPreviousIndex)
        {
            throw new ArgumentException(
                $"Grid contains an invalid cell state at index {firstInvalidCurrentIndex}.",
                nameof(currentGrid));
        }
        if (firstInvalidPreviousIndex != int.MaxValue)
        {
            throw new ArgumentException(
                $"Grid contains an invalid cell state at index {firstInvalidPreviousIndex}.",
                nameof(previousGrid));
        }

        var estimatedR0 = previousInfectedCount == 0
            ? 0
            : (double)newInfectionsToday / previousInfectedCount;

        return new DailyMetrics(
            day,
            susceptibleCount,
            infectedCount,
            recoveredCount,
            deceasedCount,
            newInfectionsToday,
            infectedCount + recoveredCount + deceasedCount,
            estimatedR0);
    }

    public IReadOnlyList<DailyMetrics> CalculateSeries(
        SimulationConfig config,
        IReadOnlyList<byte[]> dailyGrids,
        int blockRows = DefaultBlockRows,
        int blockCols = DefaultBlockCols,
        int? cores = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(dailyGrids);
        if (dailyGrids.Count == 0)
            throw new ArgumentException("At least one daily grid is required.", nameof(dailyGrids));

        var metrics = new DailyMetrics[dailyGrids.Count];
        for (var day = 0; day < dailyGrids.Count; day++)
        {
            metrics[day] = Calculate(
                config,
                dailyGrids[day],
                day == 0 ? null : dailyGrids[day - 1],
                day,
                blockRows,
                blockCols,
                cores);
        }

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

    private struct BlockCounts
    {
        public BlockCounts()
        {
            FirstInvalidCurrentIndex = int.MaxValue;
            FirstInvalidPreviousIndex = int.MaxValue;
        }

        public int SusceptibleCount;
        public int InfectedCount;
        public int RecoveredCount;
        public int DeceasedCount;
        public int NewInfectionsToday;
        public int PreviousInfectedCount;
        public int FirstInvalidCurrentIndex = int.MaxValue;
        public int FirstInvalidPreviousIndex = int.MaxValue;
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
