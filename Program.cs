using System.Globalization;
using sim_monte_carlo;

if (args.Length > 0 &&
    string.Equals(args[0], "--small-case", StringComparison.OrdinalIgnoreCase))
{
    if (args.Length > 1)
        throw new ArgumentException("Usage: --small-case");

    new SequentialSimulator().RunSmallCase();
}
else if (args.Length > 0 &&
    string.Equals(args[0], "--simulate", StringComparison.OrdinalIgnoreCase))
{
    if (args.Length > 2)
        throw new ArgumentException("Usage: --simulate [cores]");

    int? cores = null;
    if (args.Length == 2)
    {
        if (!int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out var parsedCores) ||
            parsedCores <= 0)
        {
            throw new ArgumentException("Cores must be a positive integer.", nameof(args));
        }

        cores = parsedCores;
    }

    var config = new SimulationConfig(
        beta: 0.3,
        gamma: 0.2,
        mu: 0.05,
        initialInfectedRatio: 0.01,
        width: 1000,
        height: 1000,
        days: 365,
        seed: 42);
    var initialGrid = new PopulationGenerator().GenerateGrid(config);
    var result = new BlockGridSimulator().RunWithMetrics(config, initialGrid, cores: cores);
    var finalMetrics = result.DailyMetrics[^1];

    Console.WriteLine(
        $"Completed day {finalMetrics.Day}: " +
        $"susceptible={finalMetrics.SusceptibleCount}, " +
        $"infected={finalMetrics.InfectedCount}, " +
        $"recovered={finalMetrics.RecoveredCount}, " +
        $"deceased={finalMetrics.DeceasedCount}, " +
        $"cumulative infections={finalMetrics.CumulativeInfections}, " +
        $"estimated R0={finalMetrics.EstimatedR0:F4}.");
}
else if (args.Length > 0 &&
    string.Equals(args[0], "--strong-scaling", StringComparison.OrdinalIgnoreCase))
{
    if (args.Length > 3)
        throw new ArgumentException("Usage: --strong-scaling [repetitions] [output-csv-path]");

    var repetitions = 3;
    if (args.Length > 1 &&
        !int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out repetitions))
    {
        throw new ArgumentException("Repetitions must be a positive integer.", nameof(args));
    }

    var outputPath = args.Length > 2 ? args[2] : null;
    new StrongScalingRunner().Run(repetitions, outputPath);
}
else if (args.Length > 0 &&
    string.Equals(args[0], "--export-animation-snapshots", StringComparison.OrdinalIgnoreCase))
{
    if (args.Length > 3)
        throw new ArgumentException("Usage: --export-animation-snapshots [snapshot-interval-days] [output-directory]");

    var snapshotEveryDays = 7;
    if (args.Length > 1 &&
        !int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out snapshotEveryDays))
    {
        throw new ArgumentException("Snapshot interval must be a positive integer.", nameof(args));
    }

    var outputDirectory = args.Length > 2 ? args[2] : null;
    new AnimationSnapshotRunner().Export(snapshotEveryDays, outputDirectory);
}
else
{
    Console.WriteLine(
        "Usage:" + Environment.NewLine +
        "  dotnet run -- --small-case" + Environment.NewLine +
        "  dotnet run -- --simulate [cores]" + Environment.NewLine +
        "  dotnet run -- --strong-scaling [repetitions] [output-csv-path]" + Environment.NewLine +
        "  dotnet run -- --export-animation-snapshots [snapshot-interval-days] [output-directory]");
}
