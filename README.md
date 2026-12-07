# Simulación Monte-Carlo de epidemias paralela

## Strong scaling

Run three full 1000x1000, 365-day simulations for each worker count (1, 2, 4, and 8):

```powershell
dotnet run -c Release -- --strong-scaling
```

An optional repetition count and CSV output path can be supplied:

```powershell
dotnet run -c Release -- --strong-scaling 5 results/strong_scaling.csv
```

The runner uses the same initial grid and seed for each measurement and writes
`Cores,Run,ElapsedMs,SpeedupVs1Core` to `results/strong_scaling.csv`. Speed-up
in the CSV is paired by run number with that run's one-core measurement.

Install the plotting dependency and generate the mean speed-up plot with its
ideal reference line:

```powershell
python -m pip install -r viz/requirements.txt
python viz/plot_speedup.py
```

The plot script reads the CSV, computes each core count's mean elapsed time and
`S_p = T_1 / T_p`, and saves `viz/speedup.png`.
