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
else
{
    Console.WriteLine("Usage: dotnet run -- --strong-scaling [repetitions] [output-csv-path]");
}
