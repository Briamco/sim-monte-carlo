using System.IO.Compression;

namespace sim_monte_carlo;

public sealed class AnimationSnapshotRunner
{
    private const int DefaultSnapshotIntervalDays = 7;

    public string Export(
        int snapshotEveryDays = DefaultSnapshotIntervalDays,
        string? outputDirectory = null,
        int? cores = null)
    {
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
        return Export(config, initialGrid, outputDirectory, snapshotEveryDays, cores);
    }

    public string Export(
        SimulationConfig config,
        byte[] initialGrid,
        string? outputDirectory,
        int snapshotEveryDays = DefaultSnapshotIntervalDays,
        int? cores = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(initialGrid);
        if (snapshotEveryDays <= 0)
            throw new ArgumentOutOfRangeException(nameof(snapshotEveryDays), "Snapshot interval must be positive.");

        var fullOutputDirectory = Path.GetFullPath(
            outputDirectory ?? Path.Combine("results", "animation_snapshots"));
        Directory.CreateDirectory(fullOutputDirectory);

        var sequentialPath = Path.Combine(fullOutputDirectory, "sequential.snapshots.gz");
        var parallelPath = Path.Combine(fullOutputDirectory, "parallel.snapshots.gz");
        var frameCount = 1 + config.Days / snapshotEveryDays +
            (config.Days % snapshotEveryDays == 0 ? 0 : 1);

        Console.WriteLine($"Exporting sequential snapshots every {snapshotEveryDays} day(s)...");
        using (var writer = CreateWriter(sequentialPath, config, snapshotEveryDays, frameCount))
        {
            _ = new SequentialSimulator().RunWithSnapshots(
                config,
                initialGrid,
                snapshotEveryDays,
                (day, grid) => WriteFrame(writer, day, grid));
        }

        Console.WriteLine($"Exporting parallel snapshots using {cores ?? Environment.ProcessorCount} worker(s)...");
        using (var writer = CreateWriter(parallelPath, config, snapshotEveryDays, frameCount))
        {
            _ = new BlockGridSimulator().RunWithSnapshots(
                config,
                initialGrid,
                snapshotEveryDays,
                (day, grid) => WriteFrame(writer, day, grid),
                cores: cores);
        }

        Console.WriteLine($"Compressed snapshots saved to {fullOutputDirectory}");
        return fullOutputDirectory;
    }

    private static BinaryWriter CreateWriter(
        string path,
        SimulationConfig config,
        int snapshotEveryDays,
        int frameCount)
    {
        var stream = new GZipStream(File.Create(path), CompressionLevel.Optimal);
        var writer = new BinaryWriter(stream);
        writer.Write("SMC2"u8);
        writer.Write(config.Width);
        writer.Write(config.Height);
        writer.Write(config.Days);
        writer.Write(snapshotEveryDays);
        writer.Write(frameCount);
        return writer;
    }

    private static void WriteFrame(BinaryWriter writer, int day, byte[] grid)
    {
        writer.Write(day);
        writer.Write(grid);
    }
}
