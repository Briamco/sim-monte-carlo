using System.Globalization;
using sim_monte_carlo;

if (args.Length > 0 &&
    string.Equals(args[0], "--small-case", StringComparison.OrdinalIgnoreCase))
{
    if (args.Length > 1)
        throw new ArgumentException("Usage: --small-case");

    SmallCaseValidator.Run();
}
else if (args.Length > 0 &&
    string.Equals(args[0], "--simulate", StringComparison.OrdinalIgnoreCase))
{
    if (args.Length > 2)
        throw new ArgumentException("Usage: --simulate [cores]");

    int? cores = args.Length == 2 ? ParsePositiveInt(args[1], "Cores", nameof(args)) : null;

    var config = CreateDefaultConfig();
    var initialGrid = new PopulationGenerator().GenerateGrid(config);
    var result = new BlockGridSimulator().RunWithMetrics(config, initialGrid, cores: cores);
    var finalMetrics = result.DailyMetrics[^1];

    Console.WriteLine(
        $"Completed day {finalMetrics.Day}: " +
        $"susceptible={finalMetrics.SusceptibleCount}, " +
        $"infected={finalMetrics.InfectedCount}, " +
        $"removed={finalMetrics.RemovedCount}, " +
        $"recovered={finalMetrics.RecoveredCount}, " +
        $"deceased={finalMetrics.DeceasedCount}, " +
        $"cumulative infections={finalMetrics.CumulativeInfections}, " +
        $"estimated R0={finalMetrics.EstimatedR0:F4}.");
}
else if (args.Length > 0 &&
    string.Equals(args[0], "--verify-parity", StringComparison.OrdinalIgnoreCase))
{
    if (args.Length > 2)
        throw new ArgumentException("Usage: --verify-parity [cores]");

    int? cores = args.Length == 2 ? ParsePositiveInt(args[1], "Cores", nameof(args)) : null;

    var config = CreateDefaultConfig();
    var initialGrid = new PopulationGenerator().GenerateGrid(config);
    var comparison = new ParallelMetricsReducer().CompareSimulators(config, initialGrid, cores: cores);

    Console.WriteLine(comparison.Report);
    if (!comparison.IsEquivalent)
        Environment.ExitCode = 1;
}
else if (args.Length > 0 &&
    string.Equals(args[0], "--strong-scaling", StringComparison.OrdinalIgnoreCase))
{
    if (args.Length > 3)
        throw new ArgumentException("Usage: --strong-scaling [repetitions] [output-csv-path]");

    var repetitions = args.Length > 1
        ? ParsePositiveInt(args[1], "Repetitions", nameof(args))
        : 3;

    var outputPath = args.Length > 2 ? args[2] : null;
    new StrongScalingRunner().Run(repetitions, outputPath);
}
else if (args.Length > 0 &&
    string.Equals(args[0], "--export-animation-snapshots", StringComparison.OrdinalIgnoreCase))
{
    if (args.Length > 3)
        throw new ArgumentException("Usage: --export-animation-snapshots [snapshot-interval-days] [output-directory]");

    var snapshotEveryDays = args.Length > 1
        ? ParsePositiveInt(args[1], "Snapshot interval", nameof(args))
        : 7;

    var outputDirectory = args.Length > 2 ? args[2] : null;
    new AnimationSnapshotRunner().Export(snapshotEveryDays, outputDirectory);
}
else
{
    Console.WriteLine(
        "Usage (recommended: -c Release):" + Environment.NewLine +
        "  dotnet run -c Release -- --small-case" + Environment.NewLine +
        "  dotnet run -c Release -- --simulate [cores]" + Environment.NewLine +
        "  dotnet run -c Release -- --verify-parity [cores]" + Environment.NewLine +
        "  dotnet run -c Release -- --strong-scaling [repetitions] [output-csv-path]" + Environment.NewLine +
        "  dotnet run -c Release -- --export-animation-snapshots [snapshot-interval-days] [output-directory]");
}

static SimulationConfig CreateDefaultConfig() =>
    new(
        beta: 0.3,
        gamma: 0.2,
        mu: 0.05,
        initialInfectedRatio: 0.01,
        width: 1000,
        height: 1000,
        days: 365,
        seed: 42);

static int ParsePositiveInt(string value, string label, string parameterName)
{
    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) ||
        parsed <= 0)
    {
        throw new ArgumentException($"{label} must be a positive integer.", parameterName);
    }

    return parsed;
}
