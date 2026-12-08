# Simulación Monte Carlo de epidemias

Simulación SIR en C# de **1.000.000 de personas en una grilla de 1.000 × 1.000 durante 365 días**. Cada celda tiene un estado susceptible (S), infectado (I) o removido (R). Las recuperaciones y los fallecimientos llevan a R y se contabilizan como desenlaces distintos. El escenario predeterminado usa semilla 42, infección inicial de 1 %, β = 0,30, γ = 0,20 y μ = 0,05.

## Ejecutar y verificar

Se requiere el SDK de .NET 10. Los comandos se ejecutan desde la raíz y son iguales en Linux, macOS y Windows.

```bash
dotnet build -c Release
dotnet run -c Release -- --small-case
dotnet run -c Release -- --simulate 8
dotnet run -c Release -- --verify-parity 8
```

- `--small-case` contrasta las grillas y métricas de ambas versiones con resultados esperados. Comprueba contagio ortogonal y entre bloques, actualización síncrona, recuperación, muerte, un caso sin vecinos y el cálculo de R₀. Un fallo termina con un código distinto de cero.
- `--simulate [cores]` ejecuta los 365 días y muestra los totales. `cores` limita los trabajadores simultáneos.
- `--verify-parity [cores]` compara las métricas del día 0 al 365 y cada celda de la grilla final. Una diferencia termina con un código distinto de cero.

## Modelo y paralelización

La probabilidad de contagio con `k` vecinos ortogonales infectados es `1 − (1 − β)^k`. En cada paso diario, un infectado fallece con probabilidad `μ` o se recupera con probabilidad `(1 − μ)γ`. R es absorbente. La población se conserva y los contagios acumulados se obtienen con `N − S`, incluidos los infectados iniciales.

Ambas versiones leen el estado del día anterior y escriben en un segundo búfer. La paralela divide la grilla en bloques de hasta 64 × 64, con un halo de una celda para leer los vecinos de otros bloques. Cada bloque escribe en su región y los búferes se intercambian cuando todos terminan. Las métricas se cuentan por bloque y se suman en un árbol de reducción paralelo.

El R₀ del modelo es el promedio de contagios directos de un caso índice situado al azar en una grilla susceptible. Con `q = μ + (1 − μ)γ`, la probabilidad de transmitir a un vecino antes de salir de I es `β / [β + (1 − β)q]`. Se multiplica por el grado medio de la grilla, obtenido en la reducción del día 0. Cuando β es cero, R₀ es cero. La razón diaria de nuevos contagios por infectado al inicio del día se registra por separado. El informe de entrega desarrolla el modelo y analiza el brote.

## Escalado fuerte

```bash
dotnet run -c Release -- --strong-scaling 5
```

La prueba mantiene fijos el tamaño, la semilla y los 365 días para 1, 2, 4 y 8 trabajadores máximos. Con cada límite se hace un calentamiento y se rota el orden entre repeticiones. Se mide la inicialización de la población, la actualización y toda la reducción diaria. El CSV registra los tiempos y la aceleración respecto de la corrida de un trabajador de la misma repetición. La gráfica usa el cociente entre los tiempos medios `T(1)/T(p)` y muestra el rango de las aceleraciones por repetición.

- [Mediciones CSV](results/strong_scaling.csv)
- [Gráfica de aceleración](viz/speedup.png)

## Animación comparativa

El [GIF de la entrega](results/animation_side_by_side.gif) muestra las grillas secuencial y paralela lado a lado, con los estados S, I y R y el contador de días. Se muestrea cada siete días y se incluye el día 365.

Para regenerar la gráfica y el GIF se requiere Python 3.9 o posterior. En Windows puedes usar `python` donde se indica `python3`.

```bash
python3 -m pip install -r viz/requirements.txt
python3 viz/plot_speedup.py
dotnet run -c Release -- --export-animation-snapshots
python3 viz/create_animation.py
```

Los snapshots comprimidos se escriben en `results/animation_snapshots/`. El intervalo y el directorio se pueden cambiar con `--export-animation-snapshots [intervalo] [directorio]`. El script del GIF acepta `--snapshots-dir` y `--output`.
