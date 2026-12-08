"""Plot strong-scaling speed-up with error bars from strong_scaling.csv."""

import argparse
import csv
from collections import defaultdict
from dataclasses import dataclass
from pathlib import Path
from statistics import mean

import matplotlib.pyplot as plt


ROOT = Path(__file__).resolve().parents[1]
DEFAULT_CSV_PATH = ROOT / "results" / "strong_scaling.csv"
DEFAULT_OUTPUT_PATH = ROOT / "viz" / "speedup.png"
REQUIRED_COLUMNS = {"Cores", "Run", "ElapsedMs", "SpeedupVs1Core"}


@dataclass(frozen=True)
class SpeedupSummary:
    cores: int
    mean_speedup: float
    min_speedup: float
    max_speedup: float
    mean_elapsed_ms: float


def load_speedup_summaries(csv_path: Path) -> list[SpeedupSummary]:
    elapsed_by_core: dict[int, list[float]] = defaultdict(list)
    speedups_by_core: dict[int, list[float]] = defaultdict(list)

    with csv_path.open(newline="", encoding="utf-8-sig") as csv_file:
        reader = csv.DictReader(csv_file)
        if reader.fieldnames is None or not REQUIRED_COLUMNS.issubset(reader.fieldnames):
            raise ValueError(
                f"{csv_path} must contain columns: {', '.join(sorted(REQUIRED_COLUMNS))}"
            )

        for row in reader:
            cores = int(row["Cores"])
            run = int(row["Run"])
            elapsed_ms = float(row["ElapsedMs"])
            speedup = float(row["SpeedupVs1Core"])
            if cores <= 0 or run <= 0 or elapsed_ms <= 0 or speedup <= 0:
                raise ValueError(
                    "Cores, Run, ElapsedMs, and SpeedupVs1Core values must be positive."
                )
            elapsed_by_core[cores].append(elapsed_ms)
            speedups_by_core[cores].append(speedup)

    if 1 not in speedups_by_core:
        raise ValueError(f"{csv_path} must include measurements for 1 core.")

    baseline_ms = mean(elapsed_by_core[1])
    summaries: list[SpeedupSummary] = []
    for cores in sorted(speedups_by_core):
        core_speedups = speedups_by_core[cores]
        mean_elapsed_ms = mean(elapsed_by_core[cores])
        mean_speedup = baseline_ms / mean_elapsed_ms
        summaries.append(
            SpeedupSummary(
                cores=cores,
                mean_speedup=mean_speedup,
                min_speedup=min(min(core_speedups), mean_speedup),
                max_speedup=max(max(core_speedups), mean_speedup),
                mean_elapsed_ms=mean_elapsed_ms,
            )
        )

    return summaries


def plot_speedup(csv_path: Path, output_path: Path) -> None:
    summaries = load_speedup_summaries(csv_path)
    core_counts = [summary.cores for summary in summaries]
    mean_speedups = [summary.mean_speedup for summary in summaries]
    lower_errors = [summary.mean_speedup - summary.min_speedup for summary in summaries]
    upper_errors = [summary.max_speedup - summary.mean_speedup for summary in summaries]

    figure, axis = plt.subplots(figsize=(8, 5))
    axis.errorbar(
        core_counts,
        mean_speedups,
        yerr=[lower_errors, upper_errors],
        fmt="o-",
        linewidth=2,
        capsize=5,
        label="Aceleración (rango por repetición)",
    )
    axis.plot(core_counts, core_counts, linestyle="--", color="gray", label="Aceleración ideal")
    axis.set(
        title="Escalado fuerte (1000 × 1000, 365 días)",
        xlabel="Máximo de trabajadores",
        ylabel="Aceleración (T₁ / Tₚ)",
        xticks=core_counts,
    )
    axis.grid(True, linestyle=":", alpha=0.6)
    axis.legend()
    figure.tight_layout()
    output_path.parent.mkdir(parents=True, exist_ok=True)
    figure.savefig(output_path, dpi=200)
    plt.close(figure)
    print(f"Speed-up plot saved to {output_path}")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--csv", type=Path, default=DEFAULT_CSV_PATH)
    parser.add_argument("--output", type=Path, default=DEFAULT_OUTPUT_PATH)
    arguments = parser.parse_args()
    plot_speedup(arguments.csv, arguments.output)


if __name__ == "__main__":
    main()
