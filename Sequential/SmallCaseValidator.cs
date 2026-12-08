namespace sim_monte_carlo;

internal static class SmallCaseValidator
{
    internal static void Run()
    {
        Verify("Contagio ortogonal, bordes y actualización síncrona", 3, 2, 1, 0, 0,
            [0, 1, 0, 0, 0, 0], [[1, 1, 1, 0, 1, 0], [1, 1, 1, 1, 1, 1]],
            newInfections: [3, 2], recovered: 0, deceased: 0, expectedR0: 14.0 / 6);
        Verify("Recuperación sin contagio y estado removido absorbente", 3, 1, 0, 1, 0,
            [0, 1, 0], [[0, 2, 0], [0, 2, 0]], [0, 0], 1, 0, 0);
        Verify("Fallecimiento previo a la recuperación", 3, 1, 0, 1, 1,
            [0, 1, 0], [[0, 2, 0], [0, 2, 0]], [0, 0], 0, 1, 0);
        Verify("Grilla sin vecinos infectados", 1, 1, 1, 1, 1,
            [0], [[0]], [0], 0, 0, 0);
        Verify("R0 incluye la exposición durante todo el período infeccioso", 2, 1, 0.5, 0.5, 0,
            [0, 0], [[0, 0]], [0], 0, 0, 2.0 / 3);
    }

    private static void Verify(
        string name, int width, int height, double beta, double gamma, double mu,
        byte[] initialGrid, byte[][] expected, int[] newInfections, int recovered, int deceased, double expectedR0)
    {
        var config = new SimulationConfig(beta, gamma, mu, 0, width, height, expected.Length, seed: 42);

        void CheckGrid(int day, byte[] grid)
        {
            var expectedGrid = day == 0 ? initialGrid : expected[day - 1];
            Require(grid.SequenceEqual(expectedGrid), name, $"grilla del día {day}");
        }

        new SequentialSimulator().RunWithSnapshots(config, initialGrid, 1, CheckGrid);
        new BlockGridSimulator().RunWithSnapshots(config, initialGrid, 1, CheckGrid,
            blockRows: 1, blockCols: 2, cores: 4);
        var comparison = new ParallelMetricsReducer().CompareSimulators(config, initialGrid,
            blockRows: 1, blockCols: 2, cores: 4);
        Require(comparison.IsEquivalent, name, comparison.Report);

        var metrics = comparison.SequentialMetrics;
        for (var day = 0; day < metrics.Count; day++)
        {
            var daily = metrics[day];
            var expectedGrid = day == 0 ? initialGrid : expected[day - 1];
            var susceptible = expectedGrid.Count(state => state == (byte)CellState.Susceptible);
            Require(daily.SusceptibleCount == susceptible &&
                    daily.InfectedCount == expectedGrid.Count(state => state == (byte)CellState.Infectado) &&
                    daily.RemovedCount == expectedGrid.Count(state => state == (byte)CellState.Removido) &&
                    daily.CumulativeInfections == initialGrid.Length - susceptible &&
                    daily.NewInfectionsToday == (day == 0 ? 0 : newInfections[day - 1]) &&
                    Math.Abs(daily.EstimatedR0 - expectedR0) < 1e-12,
                name, $"métricas del día {day}");
        }

        Require(metrics[^1].RecoveredCount == recovered && metrics[^1].DeceasedCount == deceased,
            name, "desenlaces acumulados");
        Console.WriteLine($"OK  {name}");
    }

    private static void Require(bool condition, string test, string detail)
    {
        if (!condition)
            throw new InvalidOperationException($"{test}: {detail}");
    }
}
