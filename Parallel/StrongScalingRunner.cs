using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace sim_monte_carlo;

public sealed class StrongScalingRunner
{
    private static readonly int[] CoreCounts = [1, 2, 4, 8];

    public string Run(int repetitions = 3, string? outputPath = null)
    {
        if (repetitions <= 0)
            throw new ArgumentOutOfRangeException(nameof(repetitions), "Repetitions must be positive.");

        var config = new SimulationConfig(
            beta: 0.3,
            gamma: 0.2,
            mu: 0.05,
            initialInfectedRatio: 0.01,
            width: 1000,
            height: 1000,
            days: 365,
            seed: 42);
        var generator = new PopulationGenerator();
        var simulator = new BlockGridSimulator();

        WarmUp(simulator, config);

        var results = new List<ScalingMeasurement>(repetitions * CoreCounts.Length);
        for (var run = 1; run <= repetitions; run++)
        {
            for (var offset = 0; offset < CoreCounts.Length; offset++)
            {
                var cores = CoreCounts[(run - 1 + offset) % CoreCounts.Length];
                Console.WriteLine($"Run {run}/{repetitions}, {cores} core(s): running 1000x1000 for 365 days...");
                var stopwatch = Stopwatch.StartNew();
                var initialGrid = generator.GenerateGrid(config);
                _ = simulator.RunWithMetrics(config, initialGrid, cores: cores);
                stopwatch.Stop();

                results.Add(new ScalingMeasurement(cores, run, stopwatch.Elapsed.TotalMilliseconds));
            }
        }

        var fullOutputPath = Path.GetFullPath(
            outputPath ?? Path.Combine("results", "strong_scaling.csv"));
        var outputDirectory = Path.GetDirectoryName(fullOutputPath);
        if (!string.IsNullOrEmpty(outputDirectory))
            Directory.CreateDirectory(outputDirectory);

        var csv = new StringBuilder()
            .AppendLine("Cores,Run,ElapsedMs,SpeedupVs1Core");
        var baselines = results.Where(result => result.Cores == 1)
            .ToDictionary(result => result.Run, result => result.ElapsedMs);
        foreach (var measurement in results.OrderBy(result => result.Run).ThenBy(result => result.Cores))
        {
            csv.Append(measurement.Cores.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(measurement.Run.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(measurement.ElapsedMs.ToString("F3", CultureInfo.InvariantCulture)).Append(',')
                .AppendLine((baselines[measurement.Run] / measurement.ElapsedMs).ToString("F4", CultureInfo.InvariantCulture));
        }

        File.WriteAllText(fullOutputPath, csv.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        Console.WriteLine($"Strong-scaling results saved to {fullOutputPath}");
        return fullOutputPath;
    }

    private static void WarmUp(BlockGridSimulator simulator, SimulationConfig config)
    {
        var warmupConfig = new SimulationConfig(
            config.Beta,
            config.Gamma,
            config.Mu,
            config.InitialInfectedRatio,
            width: 256,
            height: 256,
            days: 5,
            seed: config.Seed);
        var warmupGrid = new PopulationGenerator().GenerateGrid(warmupConfig);
        foreach (var cores in CoreCounts)
            _ = simulator.RunWithMetrics(warmupConfig, warmupGrid, cores: cores);
    }

    private sealed record ScalingMeasurement(
        int Cores,
        int Run,
        double ElapsedMs);
}
