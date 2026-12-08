"""Render compressed C# snapshots as a side-by-side epidemic GIF."""

import argparse
import gzip
import struct
from pathlib import Path

import matplotlib.pyplot as plt
import numpy as np
from matplotlib.animation import FuncAnimation, PillowWriter
from matplotlib.colors import BoundaryNorm, ListedColormap
from matplotlib.patches import Patch


ROOT = Path(__file__).resolve().parents[1]
DEFAULT_SNAPSHOT_DIR = ROOT / "results" / "animation_snapshots"
DEFAULT_OUTPUT_PATH = ROOT / "results" / "animation_side_by_side.gif"
MAGIC = b"SMC2"
LEGACY_MAGIC = b"SMCA"
HEADER_FORMAT = "<iiiii"
STATE_COUNT = 3
STATE_COLORS = ["#e9ecef", "#e63946", "#2a9d8f"]
STATE_LABELS = ["Susceptibles", "Infectados", "Removidos"]


def read_exact(stream: gzip.GzipFile, length: int, path: Path) -> bytes:
    data = stream.read(length)
    if len(data) != length:
        raise ValueError(f"Truncated snapshot data in {path}.")
    return data


def load_snapshots(
    path: Path,
) -> tuple[tuple[int, int, int, int, int], list[int], list[np.ndarray]]:
    with gzip.open(path, "rb") as stream:
        magic = read_exact(stream, len(MAGIC), path)
        if magic not in (MAGIC, LEGACY_MAGIC):
            raise ValueError(f"Unrecognized snapshot file: {path}")

        width, height, total_days, interval, frame_count = struct.unpack(
            HEADER_FORMAT, read_exact(stream, struct.calcsize(HEADER_FORMAT), path)
        )
        if width <= 0 or height <= 0 or total_days <= 0 or interval <= 0 or frame_count <= 0:
            raise ValueError(f"Invalid snapshot metadata in {path}.")

        days: list[int] = []
        grids: list[np.ndarray] = []
        cell_count = width * height
        for _ in range(frame_count):
            day = struct.unpack("<i", read_exact(stream, 4, path))[0]
            grid_bytes = read_exact(stream, cell_count, path)
            grid = np.frombuffer(grid_bytes, dtype=np.uint8).reshape((height, width))
            state_count = STATE_COUNT + (magic == LEGACY_MAGIC)
            if day < 0 or day > total_days or np.any(grid >= state_count):
                raise ValueError(f"Invalid frame data for day {day} in {path}.")
            days.append(day)
            grids.append(np.minimum(grid, STATE_COUNT - 1) if magic == LEGACY_MAGIC else grid)

        if stream.read(1):
            raise ValueError(f"Unexpected trailing data in {path}.")

    return (width, height, total_days, interval, frame_count), days, grids


def create_animation(snapshot_directory: Path, output_path: Path, fps: int) -> None:
    sequential_path = snapshot_directory / "sequential.snapshots.gz"
    parallel_path = snapshot_directory / "parallel.snapshots.gz"
    sequential_header, sequential_days, sequential_grids = load_snapshots(sequential_path)
    parallel_header, parallel_days, parallel_grids = load_snapshots(parallel_path)

    if sequential_header != parallel_header or sequential_days != parallel_days:
        raise ValueError("Sequential and parallel snapshots have different metadata or frame days.")

    width, height, total_days, _, _ = sequential_header
    color_map = ListedColormap(STATE_COLORS)
    color_norm = BoundaryNorm(np.arange(-0.5, STATE_COUNT + 0.5), color_map.N)
    figure, (sequential_axis, parallel_axis) = plt.subplots(1, 2, figsize=(12, 6))
    sequential_axis.set_title("Secuencial")
    parallel_axis.set_title("Paralelo")
    for axis in (sequential_axis, parallel_axis):
        axis.set_xticks([])
        axis.set_yticks([])
        axis.set_aspect("equal")

    sequential_image = sequential_axis.imshow(
        sequential_grids[0],
        cmap=color_map,
        norm=color_norm,
        interpolation="nearest",
    )
    parallel_image = parallel_axis.imshow(
        parallel_grids[0],
        cmap=color_map,
        norm=color_norm,
        interpolation="nearest",
    )
    day_label = figure.suptitle(f"Día {sequential_days[0]} / {total_days}", fontsize=14)
    legend_handles = [
        Patch(facecolor=color, edgecolor="#555555", label=label)
        for color, label in zip(STATE_COLORS, STATE_LABELS)
    ]
    figure.legend(
        handles=legend_handles,
        loc="lower center",
        ncol=STATE_COUNT,
        bbox_to_anchor=(0.5, 0.04),
    )
    figure.tight_layout(rect=(0, 0.12, 1, 0.94))

    def update(frame_index: int) -> tuple:
        sequential_image.set_data(sequential_grids[frame_index])
        parallel_image.set_data(parallel_grids[frame_index])
        day_label.set_text(f"Día {sequential_days[frame_index]} / {total_days}")
        return sequential_image, parallel_image, day_label

    movie = FuncAnimation(
        figure,
        update,
        frames=len(sequential_days),
        interval=1000 // fps,
        blit=False,
        cache_frame_data=False,
    )
    output_path.parent.mkdir(parents=True, exist_ok=True)
    movie.save(output_path, writer=PillowWriter(fps=fps))
    plt.close(figure)
    print(
        f"Saved {len(sequential_days)} side-by-side frames "
        f"({width}x{height} per panel) to {output_path}"
    )


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--snapshots-dir", type=Path, default=DEFAULT_SNAPSHOT_DIR)
    parser.add_argument("--output", type=Path, default=DEFAULT_OUTPUT_PATH)
    parser.add_argument("--fps", type=int, default=5)
    arguments = parser.parse_args()
    if arguments.fps <= 0:
        parser.error("--fps must be positive.")
    create_animation(arguments.snapshots_dir, arguments.output, arguments.fps)


if __name__ == "__main__":
    main()
