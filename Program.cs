using System.Globalization;
using sim_monte_carlo;

if (args.Length > 0 &&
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
        "  dotnet run -- --strong-scaling [repetitions] [output-csv-path]" + Environment.NewLine +
        "  dotnet run -- --export-animation-snapshots [snapshot-interval-days] [output-directory]");
}
