namespace sim_monte_carlo;

internal struct MetricCounts
{
    private int susceptible;
    private int infected;
    private int newInfections;
    private int newDeaths;
    private long susceptibleNeighborPositions;

    internal static void Validate(
        SimulationConfig config, byte[] currentGrid, byte[]? previousGrid, DailyMetrics? previousMetrics)
    {
        SimulationHelpers.ValidateInput(config, currentGrid, validateStates: false);
        if ((previousGrid is null) != (previousMetrics is null))
            throw new ArgumentException("Previous grid and metrics must be supplied together.");
        if (previousGrid is not null)
            SimulationHelpers.ValidateInput(config, previousGrid, validateStates: false);
    }

    internal void Observe(
        SimulationConfig config,
        byte[] currentGrid,
        byte[]? previousGrid,
        DailyMetrics? previousMetrics,
        int index,
        int x,
        int y)
    {
        var state = (CellState)currentGrid[index];
        switch (state)
        {
            case CellState.Susceptible:
                susceptible++;
                break;
            case CellState.Infectado:
                infected++;
                break;
            case CellState.Removido:
                break;
            default:
                throw new ArgumentException($"Invalid cell state at index {index}.", nameof(currentGrid));
        }

        if (previousGrid is null)
        {
            susceptibleNeighborPositions +=
                (x > 0 ? 1 : 0) + (x + 1 < config.Width ? 1 : 0) +
                (y > 0 ? 1 : 0) + (y + 1 < config.Height ? 1 : 0);
            return;
        }

        var previousState = (CellState)previousGrid[index];
        if (previousState > CellState.Removido)
            throw new ArgumentException($"Invalid cell state at index {index}.", nameof(previousGrid));

        if (previousState == CellState.Susceptible && state == CellState.Infectado)
            newInfections++;
        // Replay the death draw only for newly removed cells. The grid stores S, I and R.
        if (previousState == CellState.Infectado && state == CellState.Removido &&
            SimulationHelpers.Dies(config, previousMetrics!.Day, x, y))
            newDeaths++;
    }

    internal void Add(MetricCounts other)
    {
        susceptible += other.susceptible;
        infected += other.infected;
        newInfections += other.newInfections;
        newDeaths += other.newDeaths;
        susceptibleNeighborPositions += other.susceptibleNeighborPositions;
    }

    internal DailyMetrics Finish(SimulationConfig config, int population, DailyMetrics? previousMetrics)
    {
        var removed = population - susceptible - infected;
        var deaths = (previousMetrics?.DeceasedCount ?? 0) + newDeaths;
        var previousInfected = previousMetrics?.InfectedCount ?? 0;

        return new DailyMetrics(
            (previousMetrics?.Day ?? -1) + 1,
            susceptible,
            infected,
            removed - deaths,
            deaths,
            newInfections,
            population - susceptible,
            previousMetrics?.EstimatedR0 ?? CalculateR0(config, population),
            previousInfected == 0 ? 0 : (double)newInfections / previousInfected);
    }

    private readonly double CalculateR0(SimulationConfig config, int population)
    {
        if (config.Beta == 0)
            return 0;

        // A neighbor remains exposed on the next day only if transmission failed
        // and the index case stayed infectious. Count direct infections only.
        var exitProbability = config.Mu + (1 - config.Mu) * config.Gamma;
        var transmissionBeforeExit = config.Beta / (config.Beta + (1 - config.Beta) * exitProbability);
        return (double)susceptibleNeighborPositions / population * transmissionBeforeExit;
    }
}
