# Simulación Monte Carlo de epidemias

Proyecto de consola en C# para simular una epidemia en una grilla 2-D. La
implementación paralela divide la grilla en bloques y conserva las mismas
transiciones deterministas que la secuencial.

## Estructura del proyecto

```text
sim-monte-carlo/
├── Sequential/                       # Implementación de referencia y métricas
│   ├── MetricsCalculator.cs
│   ├── PopulationGenerator.cs
│   ├── SequentialSimulator.cs
│   └── SimulationModels.cs
├── Parallel/                         # Grilla por bloques, reducción y runners
│   ├── AnimationSnapshotRunner.cs
│   ├── BlockGridSimulator.cs
│   ├── ParallelMetricsReducer.cs
│   └── StrongScalingRunner.cs
├── viz/                              # Scripts y entregables visuales
│   ├── create_animation.py
│   ├── plot_speedup.py
│   ├── requirements.txt
│   ├── animation_side_by_side.gif   # GIF generado
│   └── speedup.png                  # Gráfica generada
├── results/                          # Resultados y snapshots comprimidos
│   ├── strong_scaling.csv
│   └── animation_snapshots/
├── Program.cs
└── sim-monte-carlo.csproj
```

## Requisitos

- .NET SDK 10.0 para compilar y ejecutar el proyecto (`TargetFramework`:
  `net10.0`).
- Python 3.9 o posterior y `pip`, únicamente para generar la gráfica y la
  animación.
- Matplotlib y NumPy, instalados desde `viz/requirements.txt`.

Verifica el SDK con:

```powershell
dotnet --version
```

Desde la raíz del repositorio, instala las dependencias de visualización una
vez:

```powershell
python -m pip install -r viz/requirements.txt
```

Opcionalmente, crea y activa un entorno virtual antes de instalar paquetes:

```powershell
py -m venv .venv
.\.venv\Scripts\Activate.ps1
python -m pip install -r viz/requirements.txt
```

## Compilar

Desde la raíz del repositorio:

```powershell
dotnet restore
dotnet build -c Release
```

## Ejecutar simulaciones

### Caso pequeño secuencial

Ejecuta la grilla de demostración de 10×10 durante 5 días e imprime los estados
por día:

```powershell
dotnet run -c Release -- --small-case
```

### Simulación completa

Ejecuta la simulación paralela predeterminada de 1000×1000 durante 365 días,
con semilla 42, y muestra las métricas finales:

```powershell
dotnet run -c Release -- --simulate
```

Se puede limitar el paralelismo pasando el máximo de workers:

```powershell
dotnet run -c Release -- --simulate 4
```

## Strong scaling: 1, 2, 4 y 8 cores

El benchmark ejecuta la simulación completa para cada cantidad de cores, con
tres repeticiones por configuración. Cada repetición reutiliza la misma grilla
inicial y semilla; el calentamiento no se incluye en los tiempos medidos:

```powershell
dotnet run -c Release -- --strong-scaling
```

El CSV predeterminado es `results/strong_scaling.csv`, con las columnas
`Cores,Run,ElapsedMs,SpeedupVs1Core`. El speed-up de cada fila se compara con
la corrida de un core de la misma repetición. Para cambiar el número de
repeticiones o la ruta de salida:

```powershell
dotnet run -c Release -- --strong-scaling 5 results/strong_scaling.csv
```

### Gráfica de speed-up

Con las dependencias de Python instaladas y el CSV generado:

```powershell
python viz/plot_speedup.py
```

El script promedia el tiempo de cada configuración y calcula
`S_p = T_1 / T_p`. Guarda la gráfica medida y la referencia ideal en
`viz/speedup.png`.

## Animación side-by-side

Exporta snapshots comprimidos del día 0, cada 7 días y del día final para las
versiones secuencial y paralela:

```powershell
dotnet run -c Release -- --export-animation-snapshots
```

Luego renderiza la animación:

```powershell
python viz/create_animation.py
```

El resultado es `viz/animation_side_by_side.gif`. Sus paneles están titulados
«Secuencial» y «Paralelo», muestran el contador de día y una leyenda para
susceptibles, infectados, recuperados y fallecidos. Los archivos fuente
comprimidos quedan en `results/animation_snapshots/`.

El intervalo de snapshots, la carpeta de datos y el destino del GIF pueden
personalizarse:

```powershell
dotnet run -c Release -- --export-animation-snapshots 14 results/animation_snapshots
python viz/create_animation.py --snapshots-dir results/animation_snapshots --output viz/animation_side_by_side.gif
```

## Entregables

- `results/strong_scaling.csv`: tiempos de las corridas para 1, 2, 4 y 8 cores.
- `viz/speedup.png`: gráfica de speed-up promedio con referencia ideal.
- `viz/animation_side_by_side.gif`: evolución comparada de ambas versiones.
- `results/animation_snapshots/sequential.snapshots.gz` y
  `results/animation_snapshots/parallel.snapshots.gz`: snapshots compactos que
  permiten volver a renderizar la animación.

## Lista de chequeo final

- [ ] `sim-monte-carlo.csproj` apunta a `net10.0`.
- [ ] El código secuencial está organizado en `Sequential/` y el paralelo en
      `Parallel/`.
- [ ] `dotnet build -c Release` finaliza sin errores.
- [ ] `dotnet run -c Release -- --small-case` imprime el caso de demostración.
- [ ] `dotnet run -c Release -- --simulate` completa los 365 días.
- [ ] `results/strong_scaling.csv` contiene las cuatro configuraciones y las
      repeticiones esperadas.
- [ ] `viz/speedup.png` existe y muestra el speed-up y la referencia ideal.
- [ ] `viz/animation_side_by_side.gif` existe con contador de día y leyenda.
- [ ] Los dos archivos de snapshots comprimidos están en
      `results/animation_snapshots/`.
