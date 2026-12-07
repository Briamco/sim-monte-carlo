"""Plot mean strong-scaling speed-up from results/strong_scaling.csv."""

import csv
from collections import defaultdict
from pathlib import Path
from statistics import mean

import matplotlib.pyplot as plt


ROOT = Path(__file__).resolve().parents[1]
CSV_PATH = ROOT / "results" / "strong_scaling.csv"
OUTPUT_PATH = ROOT / "viz" / "speedup.png"
REQUIRED_COLUMNS = {"Cores", "Run", "ElapsedMs", "SpeedupVs1Core"}


def load_mean_elapsed_times(csv_path: Path) -> dict[int, float]:
    elapsed_by_core: dict[int, list[float]] = defaultdict(list)

    with csv_path.open(newline="", encoding="utf-8-sig") as csv_file:
        reader = csv.DictReader(csv_file)
        if reader.fieldnames is None or not REQUIRED_COLUMNS.issubset(reader.fieldnames):
            raise ValueError(
                f"{csv_path} must contain columns: {', '.join(sorted(REQUIRED_COLUMNS))}"
            )

        for row in reader:
            cores = int(row["Cores"])
            elapsed_ms = float(row["ElapsedMs"])
            if cores <= 0 or elapsed_ms <= 0:
                raise ValueError("Cores and ElapsedMs values must be positive.")
            elapsed_by_core[cores].append(elapsed_ms)

    if 1 not in elapsed_by_core:
        raise ValueError(f"{csv_path} must include measurements for 1 core.")

    return {
        cores: mean(elapsed_times)
        for cores, elapsed_times in elapsed_by_core.items()
    }


def main() -> None:
    mean_elapsed = load_mean_elapsed_times(CSV_PATH)
    baseline_ms = mean_elapsed[1]
    core_counts = sorted(mean_elapsed)
    speedups = [baseline_ms / mean_elapsed[cores] for cores in core_counts]

    figure, axis = plt.subplots(figsize=(8, 5))
    axis.plot(core_counts, speedups, marker="o", linewidth=2, label="Measured mean speed-up")
    axis.plot(core_counts, core_counts, linestyle="--", color="gray", label="Ideal speed-up")
    axis.set(
        title="Strong scaling (1000x1000 grid, 365 days)",
        xlabel="Cores",
        ylabel="Speed-up (T1 / Tp)",
        xticks=core_counts,
    )
    axis.grid(True, linestyle=":", alpha=0.6)
    axis.legend()
    figure.tight_layout()
    OUTPUT_PATH.parent.mkdir(parents=True, exist_ok=True)
    figure.savefig(OUTPUT_PATH, dpi=200)
    plt.close(figure)
    print(f"Speed-up plot saved to {OUTPUT_PATH}")


if __name__ == "__main__":
    main()
