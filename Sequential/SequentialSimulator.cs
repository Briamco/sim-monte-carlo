namespace sim_monte_carlo;

public sealed class SequentialSimulator
{
    public byte[] Run(SimulationConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return Run(config, new PopulationGenerator().GenerateGrid(config));
    }

    public byte[] Run(SimulationConfig config, byte[] initialGrid)
    {
        SimulationHelpers.ValidateInput(config, initialGrid);
        return RunCore(config, initialGrid, null);
    }

    public (byte[] FinalGrid, IReadOnlyList<DailyMetrics> DailyMetrics) RunWithMetrics(
        SimulationConfig config,
        byte[] initialGrid)
    {
        SimulationHelpers.ValidateInput(config, initialGrid);

        var calculator = new MetricsCalculator();
        var dailyMetrics = new List<DailyMetrics>
        {
            calculator.Calculate(config, initialGrid)
        };
        var finalGrid = RunCore(config, initialGrid, (_, currentGrid, previousGrid) =>
        {
            dailyMetrics.Add(calculator.Calculate(config, currentGrid, previousGrid, dailyMetrics[^1]));
        });

        return (finalGrid, dailyMetrics);
    }

    public byte[] RunWithSnapshots(
        SimulationConfig config,
        byte[] initialGrid,
        int snapshotEveryDays,
        Action<int, byte[]> onSnapshot)
    {
        SimulationHelpers.ValidateInput(config, initialGrid);
        ArgumentNullException.ThrowIfNull(onSnapshot);
        if (snapshotEveryDays <= 0)
            throw new ArgumentOutOfRangeException(nameof(snapshotEveryDays), "Snapshot interval must be positive.");

        onSnapshot(0, (byte[])initialGrid.Clone());
        return RunCore(config, initialGrid, (day, currentGrid, _) =>
        {
            if (day % snapshotEveryDays == 0 || day == config.Days)
                onSnapshot(day, (byte[])currentGrid.Clone());
        });
    }

    private static byte[] RunCore(
        SimulationConfig config,
        byte[] initialGrid,
        Action<int, byte[], byte[]>? onDayCompleted)
    {
        var width = config.Width;
        var height = config.Height;
        var currentGrid = (byte[])initialGrid.Clone();
        var nextGrid = new byte[currentGrid.Length];

        for (var day = 0; day < config.Days; day++)
        {
            for (var index = 0; index < currentGrid.Length; index++)
            {
                var state = (CellState)currentGrid[index];
                var x = index % width;
                var y = index / width;

                switch (state)
                {
                    case CellState.Susceptible:
                        var infectedNeighbors = CountInfectedNeighbors(currentGrid, index, x, y, width, height);
                        var infectionProbability = 1 - Math.Pow(1 - config.Beta, infectedNeighbors);
                        nextGrid[index] = SimulationHelpers.NextUnit(config.Seed, day, x, y, 0) < infectionProbability
                            ? (byte)CellState.Infectado
                            : (byte)CellState.Susceptible;
                        break;

                    case CellState.Infectado:
                        nextGrid[index] = SimulationHelpers.UpdateInfected(config, day, x, y);
                        break;

                    case CellState.Removido:
                        nextGrid[index] = currentGrid[index];
                        break;

                    default:
                        throw new InvalidOperationException($"Invalid cell state at index {index}.");
                }
            }

            var previousGrid = currentGrid;
            currentGrid = nextGrid;
            nextGrid = previousGrid;
            onDayCompleted?.Invoke(day + 1, currentGrid, nextGrid);
        }

        return currentGrid;
    }

    private static int CountInfectedNeighbors(
        byte[] grid,
        int index,
        int x,
        int y,
        int width,
        int height)
    {
        var infectedNeighbors = 0;
        var infected = (byte)CellState.Infectado;

        if (x > 0 && grid[index - 1] == infected)
            infectedNeighbors++;
        if (x + 1 < width && grid[index + 1] == infected)
            infectedNeighbors++;
        if (y > 0 && grid[index - width] == infected)
            infectedNeighbors++;
        if (y + 1 < height && grid[index + width] == infected)
            infectedNeighbors++;

        return infectedNeighbors;
    }
}
