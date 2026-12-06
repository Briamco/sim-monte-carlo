namespace sim_monte_carlo;

public sealed record DailyMetrics(
    int Day,
    int SusceptibleCount,
    int InfectedCount,
    int RecoveredCount,
    int DeceasedCount,
    int NewInfectionsToday,
    int CumulativeInfections,
    double EstimatedR0);

public sealed class MetricsCalculator
{
    public DailyMetrics Calculate(byte[] currentGrid, byte[]? previousGrid = null, int day = 0)
    {
        ArgumentNullException.ThrowIfNull(currentGrid);
        if (day < 0)
            throw new ArgumentOutOfRangeException(nameof(day), "Day cannot be negative.");
        if (currentGrid.Length == 0)
            throw new ArgumentException("Grid must contain at least one cell.", nameof(currentGrid));
        if (previousGrid is not null && previousGrid.Length != currentGrid.Length)
            throw new ArgumentException("Current and previous grids must have the same length.", nameof(previousGrid));

        var susceptibleCount = 0;
        var infectedCount = 0;
        var recoveredCount = 0;
        var deceasedCount = 0;
        var newInfectionsToday = 0;
        var previousInfectedCount = 0;

        for (var index = 0; index < currentGrid.Length; index++)
        {
            var currentState = currentGrid[index];
            if (currentState > (byte)CellState.Fallecido)
                throw new ArgumentException($"Grid contains an invalid cell state at index {index}.", nameof(currentGrid));

            switch ((CellState)currentState)
            {
                case CellState.Susceptible:
                    susceptibleCount++;
                    break;
                case CellState.Infectado:
                    infectedCount++;
                    break;
                case CellState.Recuperado:
                    recoveredCount++;
                    break;
                case CellState.Fallecido:
                    deceasedCount++;
                    break;
            }

            if (previousGrid is null)
                continue;

            var previousState = previousGrid[index];
            if (previousState > (byte)CellState.Fallecido)
                throw new ArgumentException($"Grid contains an invalid cell state at index {index}.", nameof(previousGrid));

            if (previousState == (byte)CellState.Infectado)
                previousInfectedCount++;
            if (previousState == (byte)CellState.Susceptible && currentState == (byte)CellState.Infectado)
                newInfectionsToday++;
        }

        // Daily empirical R0 proxy = new infections today / infected people at the start of the day.
        // It is zero when there were no infectious people to use as a denominator.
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

    public IReadOnlyList<DailyMetrics> CalculateSeries(IReadOnlyList<byte[]> dailyGrids)
    {
        ArgumentNullException.ThrowIfNull(dailyGrids);
        if (dailyGrids.Count == 0)
            throw new ArgumentException("At least one daily grid is required.", nameof(dailyGrids));

        var metrics = new DailyMetrics[dailyGrids.Count];
        for (var day = 0; day < dailyGrids.Count; day++)
        {
            metrics[day] = Calculate(
                dailyGrids[day],
                day == 0 ? null : dailyGrids[day - 1],
                day);
        }

        return metrics;
    }
}
