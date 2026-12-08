using System.Runtime.CompilerServices;

namespace sim_monte_carlo;

internal static class SimulationHelpers
{
    internal const ulong MixIncrement = 0x9E3779B97F4A7C15UL;

    internal static void ValidateInput(
        SimulationConfig config,
        byte[] grid,
        bool validateStates = true,
        [CallerArgumentExpression(nameof(grid))] string? gridParamName = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(grid, gridParamName);

        var cellCount = checked(config.Width * config.Height);
        if (grid.Length != cellCount)
        {
            throw new ArgumentException(
                $"Grid length must be {cellCount} for the configured dimensions.",
                gridParamName);
        }

        if (!validateStates)
            return;

        for (var i = 0; i < grid.Length; i++)
        {
            if (grid[i] > (byte)CellState.Removido)
                throw new ArgumentException($"Grid contains an invalid cell state at index {i}.", gridParamName);
        }
    }

    internal static bool Dies(SimulationConfig config, int day, int x, int y) =>
        NextUnit(config.Seed, day, x, y, 1) < config.Mu;

    internal static byte UpdateInfected(SimulationConfig config, int day, int x, int y) =>
        Dies(config, day, x, y) || NextUnit(config.Seed, day, x, y, 2) < config.Gamma
            ? (byte)CellState.Removido
            : (byte)CellState.Infectado;

    internal static double NextUnit(int seed, int day, int x, int y, ulong stream)
    {
        var value = Mix64(unchecked((ulong)(long)seed));
        value = Mix64(value ^ (uint)day);
        value = Mix64(value ^ (uint)x);
        value = Mix64(value ^ (uint)y);
        value = Mix64(value ^ stream);
        return (Mix64(value) >> 11) * (1.0 / 9007199254740992.0);
    }

    internal static ulong Mix64(ulong value)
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
