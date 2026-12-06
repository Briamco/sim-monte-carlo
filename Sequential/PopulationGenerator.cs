namespace sim_monte_carlo;

public sealed class PopulationGenerator
{
    public byte[] GenerateGrid(SimulationConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        var cellCount = checked(config.Width * config.Height);
        var grid = new byte[cellCount];
        var random = new Random(config.Seed);

        for (var i = 0; i < grid.Length; i++)
        {
            if (random.NextDouble() < config.InitialInfectedRatio)
                grid[i] = (byte)CellState.Infectado;
        }

        return grid;
    }
}
