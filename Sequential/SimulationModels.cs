namespace sim_monte_carlo;

public enum CellState : byte
{
    Susceptible = 0,
    Infectado = 1,
    Recuperado = 2,
    Fallecido = 3
}

public sealed class SimulationConfig
{
    public int Width { get; }
    public int Height { get; }
    public int Days { get; }
    public int Seed { get; }
    public double Beta { get; }
    public double Gamma { get; }
    public double Mu { get; }
    public double InitialInfectedRatio { get; }

    public SimulationConfig(
        double beta,
        double gamma,
        double mu,
        double initialInfectedRatio,
        int width = 1000,
        int height = 1000,
        int days = 365,
        int seed = 42)
    {
        if (width <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Width must be positive.");
        if (height <= 0)
            throw new ArgumentOutOfRangeException(nameof(height), "Height must be positive.");
        if (days <= 0)
            throw new ArgumentOutOfRangeException(nameof(days), "Days must be positive.");

        ValidateProbability(beta, nameof(beta));
        ValidateProbability(gamma, nameof(gamma));
        ValidateProbability(mu, nameof(mu));
        ValidateProbability(initialInfectedRatio, nameof(initialInfectedRatio));

        Width = width;
        Height = height;
        Days = days;
        Seed = seed;
        Beta = beta;
        Gamma = gamma;
        Mu = mu;
        InitialInfectedRatio = initialInfectedRatio;
    }

    private static void ValidateProbability(double value, string parameterName)
    {
        if (!double.IsFinite(value) || value < 0 || value > 1)
            throw new ArgumentOutOfRangeException(parameterName, "Value must be finite and between 0 and 1.");
    }
}
