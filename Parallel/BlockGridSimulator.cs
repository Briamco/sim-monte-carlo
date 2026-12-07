namespace sim_monte_carlo;

public sealed class BlockGridSimulator
{
    private const ulong MixIncrement = 0x9E3779B97F4A7C15UL;
    private const int DefaultBlockRows = 64;
    private const int DefaultBlockCols = 64;

    public byte[] Run(
        SimulationConfig config,
        int blockRows = DefaultBlockRows,
        int blockCols = DefaultBlockCols,
        int? cores = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        return Run(
            config,
            new PopulationGenerator().GenerateGrid(config),
            blockRows,
            blockCols,
            cores);
    }

    public byte[] Run(
        SimulationConfig config,
        byte[] initialGrid,
        int blockRows = DefaultBlockRows,
        int blockCols = DefaultBlockCols,
        int? cores = null)
    {
        return RunCore(config, initialGrid, blockRows, blockCols, cores, null);
    }

    public (byte[] FinalGrid, IReadOnlyList<DailyMetrics> DailyMetrics) RunWithMetrics(
        SimulationConfig config,
        byte[] initialGrid,
        int blockRows = DefaultBlockRows,
        int blockCols = DefaultBlockCols,
        int? cores = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(initialGrid);

        var reducer = new ParallelMetricsReducer();
        var dailyMetrics = new List<DailyMetrics>
        {
            reducer.Calculate(
                config,
                initialGrid,
                day: 0,
                blockRows: blockRows,
                blockCols: blockCols,
                cores: cores)
        };
        var finalGrid = RunCore(
            config,
            initialGrid,
            blockRows,
            blockCols,
            cores,
            (day, currentGrid, previousGrid) =>
            {
                dailyMetrics.Add(reducer.Calculate(
                    config,
                    currentGrid,
                    previousGrid,
                    day,
                    blockRows,
                    blockCols,
                    cores));
            });

        return (finalGrid, dailyMetrics);
    }

    public byte[] RunWithSnapshots(
        SimulationConfig config,
        byte[] initialGrid,
        int snapshotEveryDays,
        Action<int, byte[]> onSnapshot,
        int blockRows = DefaultBlockRows,
        int blockCols = DefaultBlockCols,
        int? cores = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(initialGrid);
        ArgumentNullException.ThrowIfNull(onSnapshot);
        if (snapshotEveryDays <= 0)
            throw new ArgumentOutOfRangeException(nameof(snapshotEveryDays), "Snapshot interval must be positive.");
        ValidateInput(config, initialGrid);
        ValidateBlockOptions(blockRows, blockCols, cores);

        onSnapshot(0, (byte[])initialGrid.Clone());
        return RunCore(
            config,
            initialGrid,
            blockRows,
            blockCols,
            cores,
            (day, currentGrid, _) =>
            {
                if (day % snapshotEveryDays == 0 || day == config.Days)
                    onSnapshot(day, (byte[])currentGrid.Clone());
            });
    }

    private static byte[] RunCore(
        SimulationConfig config,
        byte[] initialGrid,
        int blockRows,
        int blockCols,
        int? cores,
        Action<int, byte[], byte[]>? onDayCompleted)
    {
        ValidateInput(config, initialGrid);
        var workerCount = ValidateBlockOptions(blockRows, blockCols, cores);

        var width = config.Width;
        var height = config.Height;
        var cellCount = checked(width * height);
        var blocksAcross = (width - 1) / blockCols + 1;
        var blocksDown = (height - 1) / blockRows + 1;
        var blockCount = checked(blocksAcross * blocksDown);
        var currentGrid = (byte[])initialGrid.Clone();
        var nextGrid = new byte[cellCount];
        var blockGrids = new byte[blockCount][];
        for (var blockIndex = 0; blockIndex < blockCount; blockIndex++)
        {
            var blockX = blockIndex % blocksAcross;
            var blockY = blockIndex / blocksAcross;
            var tileWidth = Math.Min(blockCols, width - blockX * blockCols);
            var tileHeight = Math.Min(blockRows, height - blockY * blockRows);
            blockGrids[blockIndex] = new byte[checked((tileWidth + 2) * (tileHeight + 2))];
        }

        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = workerCount
        };

        for (var day = 0; day < config.Days; day++)
        {
            Parallel.For(0, blockCount, parallelOptions, blockIndex =>
            {
                var blockX = blockIndex % blocksAcross;
                var blockY = blockIndex / blocksAcross;
                var startX = blockX * blockCols;
                var startY = blockY * blockRows;
                var tileWidth = Math.Min(blockCols, width - startX);
                var tileHeight = Math.Min(blockRows, height - startY);
                var localWidth = tileWidth + 2;
                var localGrid = blockGrids[blockIndex];

                for (var localY = -1; localY <= tileHeight; localY++)
                {
                    var globalY = startY + localY;
                    if ((uint)globalY >= (uint)height)
                        continue;

                    for (var localX = -1; localX <= tileWidth; localX++)
                    {
                        var globalX = startX + localX;
                        if ((uint)globalX < (uint)width)
                        {
                            localGrid[(localY + 1) * localWidth + localX + 1] =
                                currentGrid[globalY * width + globalX];
                        }
                    }
                }

                for (var localY = 0; localY < tileHeight; localY++)
                {
                    var y = startY + localY;
                    for (var localX = 0; localX < tileWidth; localX++)
                    {
                        var x = startX + localX;
                        var localIndex = (localY + 1) * localWidth + localX + 1;
                        var globalIndex = y * width + x;
                        var state = (CellState)localGrid[localIndex];

                        switch (state)
                        {
                            case CellState.Susceptible:
                                var infectedNeighbors = CountInfectedNeighbors(
                                    localGrid,
                                    localIndex,
                                    x,
                                    y,
                                    width,
                                    height,
                                    localWidth);
                                var infectionProbability = 1 - Math.Pow(1 - config.Beta, infectedNeighbors);
                                nextGrid[globalIndex] = NextUnit(config.Seed, day, x, y, 0) < infectionProbability
                                    ? (byte)CellState.Infectado
                                    : (byte)CellState.Susceptible;
                                break;

                            case CellState.Infectado:
                                if (NextUnit(config.Seed, day, x, y, 1) < config.Mu)
                                    nextGrid[globalIndex] = (byte)CellState.Fallecido;
                                else if (NextUnit(config.Seed, day, x, y, 2) < config.Gamma)
                                    nextGrid[globalIndex] = (byte)CellState.Recuperado;
                                else
                                    nextGrid[globalIndex] = (byte)CellState.Infectado;
                                break;

                            case CellState.Recuperado:
                            case CellState.Fallecido:
                                nextGrid[globalIndex] = localGrid[localIndex];
                                break;

                            default:
                                throw new InvalidOperationException($"Invalid cell state at index {globalIndex}.");
                        }
                    }
                }
            });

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

        for (var index = 0; index < initialGrid.Length; index++)
        {
            if (initialGrid[index] > (byte)CellState.Fallecido)
                throw new ArgumentException($"Grid contains an invalid cell state at index {index}.", nameof(initialGrid));
        }
    }

    private static int ValidateBlockOptions(int blockRows, int blockCols, int? cores)
    {
        if (blockRows <= 0)
            throw new ArgumentOutOfRangeException(nameof(blockRows), "Block rows must be positive.");
        if (blockCols <= 0)
            throw new ArgumentOutOfRangeException(nameof(blockCols), "Block columns must be positive.");

        var workerCount = cores ?? Environment.ProcessorCount;
        if (workerCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(cores), "Cores must be positive.");

        return workerCount;
    }

    private static int CountInfectedNeighbors(
        byte[] localGrid,
        int localIndex,
        int x,
        int y,
        int width,
        int height,
        int localWidth)
    {
        var infectedNeighbors = 0;
        var infected = (byte)CellState.Infectado;

        if (x > 0 && localGrid[localIndex - 1] == infected)
            infectedNeighbors++;
        if (x + 1 < width && localGrid[localIndex + 1] == infected)
            infectedNeighbors++;
        if (y > 0 && localGrid[localIndex - localWidth] == infected)
            infectedNeighbors++;
        if (y + 1 < height && localGrid[localIndex + localWidth] == infected)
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
}
