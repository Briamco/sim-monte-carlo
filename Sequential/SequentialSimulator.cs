namespace sim_monte_carlo;

public sealed class SequentialSimulator
{
    private const ulong MixIncrement = 0x9E3779B97F4A7C15UL;

    public byte[] Run(SimulationConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return Run(config, new PopulationGenerator().GenerateGrid(config));
    }

    public byte[] Run(SimulationConfig config, byte[] initialGrid)
    {
        ValidateInput(config, initialGrid);
        return RunCore(config, initialGrid, null);
    }

    public (byte[] FinalGrid, IReadOnlyList<DailyMetrics> DailyMetrics) RunWithMetrics(
        SimulationConfig config,
        byte[] initialGrid)
    {
        ValidateInput(config, initialGrid);

        var calculator = new MetricsCalculator();
        var dailyMetrics = new List<DailyMetrics>
        {
            calculator.Calculate(initialGrid, day: 0)
        };
        var finalGrid = RunCore(config, initialGrid, (day, currentGrid, previousGrid) =>
        {
            dailyMetrics.Add(calculator.Calculate(currentGrid, previousGrid, day));
        });

        return (finalGrid, dailyMetrics);
    }

    public byte[] RunWithSnapshots(
        SimulationConfig config,
        byte[] initialGrid,
        int snapshotEveryDays,
        Action<int, byte[]> onSnapshot)
    {
        ValidateInput(config, initialGrid);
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

    public void RunSmallCase()
    {
        var config = new SimulationConfig(
            beta: 0.3,
            gamma: 0.2,
            mu: 0.05,
            initialInfectedRatio: 0,
            width: 10,
            height: 10,
            days: 5,
            seed: 42);
        var initialGrid = new byte[config.Width * config.Height];
        initialGrid[4 * config.Width + 4] = (byte)CellState.Infectado;

        Console.WriteLine("Dia 0");
        PrintStateCounts(initialGrid);
        PrintGrid(initialGrid, config.Width, config.Height);

        RunCore(config, initialGrid, (day, grid, _) =>
        {
            Console.WriteLine($"Dia {day}");
            PrintStateCounts(grid);
            PrintGrid(grid, config.Width, config.Height);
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
                        nextGrid[index] = NextUnit(config.Seed, day, x, y, 0) < infectionProbability
                            ? (byte)CellState.Infectado
                            : (byte)CellState.Susceptible;
                        break;

                    case CellState.Infectado:
                        if (NextUnit(config.Seed, day, x, y, 1) < config.Mu)
                            nextGrid[index] = (byte)CellState.Fallecido;
                        else if (NextUnit(config.Seed, day, x, y, 2) < config.Gamma)
                            nextGrid[index] = (byte)CellState.Recuperado;
                        else
                            nextGrid[index] = (byte)CellState.Infectado;
                        break;

                    case CellState.Recuperado:
                    case CellState.Fallecido:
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

    private static void ValidateInput(SimulationConfig config, byte[] initialGrid)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(initialGrid);

        var cellCount = checked(config.Width * config.Height);
        if (initialGrid.Length != cellCount)
        {
            throw new ArgumentException(
                $"Grid length must be {cellCount} for the configured dimensions.",
                nameof(initialGrid));
        }

        for (var i = 0; i < initialGrid.Length; i++)
        {
            if (initialGrid[i] > (byte)CellState.Fallecido)
                throw new ArgumentException($"Grid contains an invalid cell state at index {i}.", nameof(initialGrid));
        }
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

    private static double NextUnit(int seed, int day, int x, int y, ulong stream)
    {
        var value = Mix64(unchecked((ulong)(long)seed));
        value = Mix64(value ^ (uint)day);
        value = Mix64(value ^ (uint)x);
        value = Mix64(value ^ (uint)y);
        value = Mix64(value ^ stream);
        return (Mix64(value) >> 11) * (1.0 / 9007199254740992.0);
    }

    private static ulong Mix64(ulong value)
    {
        unchecked
        {
            value += MixIncrement;
            value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
            value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
            return value ^ (value >> 31);
        }
    }

    private static void PrintStateCounts(byte[] grid)
    {
        var susceptible = 0;
        var infected = 0;
        var recovered = 0;
        var deceased = 0;

        foreach (var state in grid)
        {
            switch ((CellState)state)
            {
                case CellState.Susceptible:
                    susceptible++;
                    break;
                case CellState.Infectado:
                    infected++;
                    break;
                case CellState.Recuperado:
                    recovered++;
                    break;
                case CellState.Fallecido:
                    deceased++;
                    break;
            }
        }

        Console.WriteLine(
            $"Susceptibles: {susceptible}, Infectados: {infected}, Recuperados: {recovered}, Fallecidos: {deceased}");
    }

    private static void PrintGrid(byte[] grid, int width, int height)
    {
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (x > 0)
                    Console.Write(' ');
                Console.Write(grid[y * width + x]);
            }

            Console.WriteLine();
        }
    }
}
