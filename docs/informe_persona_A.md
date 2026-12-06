# Informe de simulación Monte Carlo — Persona A

**Borrador para completar.** Los valores entre corchetes son resultados pendientes de medición. Mantener el informe final en un máximo de cuatro páginas.

## 1. Modelo matemático

Se modela una población sobre una grilla bidimensional de \(1000 \times 1000\), equivalente a \(N=1\,000\,000\) celdas. Cada celda representa una persona y tiene uno de cuatro estados:

| Símbolo | Estado | Código |
|---|---|---:|
| \(S\) | Susceptible | 0 |
| \(I\) | Infectado | 1 |
| \(R\) | Recuperado | 2 |
| \(F\) | Fallecido | 3 |

Cada persona susceptible interactúa con sus vecinos ortogonales (arriba, abajo, izquierda y derecha); los vecinos fuera de los bordes no existen. Si \(n_I\) de sus vecinos están infectados, la probabilidad diaria de contagio es

\[
P(S\rightarrow I)=1-(1-\beta)^{n_I},
\]

equivalente a una exposición independiente con probabilidad \(\beta\) por vecino infectado. Sin vecinos infectados, la probabilidad es cero.

Para una persona infectada, primero se evalúa la muerte con probabilidad \(\mu\). Si sobrevive, se evalúa la recuperación con probabilidad \(\gamma\). Por tanto:

\[
P(I\rightarrow F)=\mu,\qquad
P(I\rightarrow R)=(1-\mu)\gamma,\qquad
P(I\rightarrow I)=(1-\mu)(1-\gamma).
\]

Los estados \(R\) y \(F\) son terminales en este modelo. Los parámetros \(\beta,\gamma,\mu\) y la proporción inicial infectada están en \([0,1]\). La población inicial asigna \(I\) según `InitialInfectedRatio`; el resto comienza en \(S\).

En cada día, los conteos de \(S,I,R,F\) suman un millón. Se define el total de infectados acumulados como

\[
C_t=I_t+R_t+F_t,
\]

que incluye a los infectados iniciales y cuenta a quienes siguen infectados, se recuperaron o fallecieron.

La estimación empírica diaria reportada como \(R_0\) usa

\[
\widehat{R}_0(t)=
\begin{cases}
\dfrac{\text{infecciones nuevas en }t}{I_{t-1}},& I_{t-1}>0,\\[4pt]
0,& I_{t-1}=0.
\end{cases}
\]

Es una razón diaria de incidencia a infectados al inicio del día (proxy observacional); no ajusta por el intervalo generacional ni debe interpretarse como una estimación epidemiológica independiente de los supuestos del modelo.

## 2. Algoritmo secuencial y reproducibilidad

La implementación secuencial representa la grilla como un arreglo plano de bytes; la celda \((x,y)\) está en el índice \(y\cdot\text{Width}+x\). Para cada día recorre todas las celdas, cuenta los vecinos infectados dentro de los límites y calcula el estado siguiente. Usa doble búfer (`currentGrid` y `nextGrid`): todas las transiciones leen el estado del día anterior y escriben en el siguiente; al terminar, intercambia los arreglos. Así, el orden del recorrido no altera las transiciones del día.

La semilla `Seed` inicializa la generación de la población. Para las transiciones, el valor pseudoaleatorio se deriva de la semilla, el día, las coordenadas \((x,y)\) y el tipo de transición. Por ello, repetir la misma configuración y grilla inicial produce los mismos estados y métricas; las decisiones por celda no dependen del orden de ejecución, lo que facilita comparar una implementación paralela.

La configuración predeterminada contempla 365 días. Las métricas se pueden calcular sobre snapshots diarios; el snapshot inicial es día 0 y el último, tras 365 pasos, es día 365. Se recomienda registrar la versión del runtime, la semilla y los parámetros junto con cualquier resultado publicado.

## 3. Rendimiento: *strong scaling*

Mantener el problema fijo (grilla de \(1000\times1000\), mismos parámetros, semilla y número de días) y medir el tiempo de ejecución con 1, 2, 4 y 8 cores. Completar los tiempos con la misma metodología y hardware; aún no se han medido resultados.

| Cores \(p\) | Tiempo \(T_p\) (s) | *Speed-up* \(S_p=T_1/T_p\) | Eficiencia \(E_p=S_p/p\) |
|---:|---:|---:|---:|
| 1 | [pendiente] | 1.00 | 1.00 |
| 2 | [pendiente] | [pendiente] | [pendiente] |
| 4 | [pendiente] | [pendiente] | [pendiente] |
| 8 | [pendiente] | [pendiente] | [pendiente] |

**Método y análisis.** Hardware: [procesador / memoria]. Runtime y configuración de compilación: [pendiente]. Repeticiones y criterio de tiempo reportado: [pendiente]. Analizar la tendencia del *speed-up*, la eficiencia y las desviaciones de la escalabilidad ideal; explicar posibles costos de sincronización, memoria y acceso a la grilla con evidencia de las mediciones.

## 4. Resultados del brote

**Parámetros del escenario:** \(\beta=[\,]\), \(\gamma=[\,]\), \(\mu=[\,]\), proporción inicial \(=[\,]\), semilla \(=[\,]\). **Resultados pendientes de ejecutar y completar.**

| Indicador | Resultado |
|---|---:|
| Día del máximo de infectados activos | [pendiente] |
| Máximo de infectados activos | [pendiente] |
| Infectados acumulados al día 365 (\(C_{365}\)) | [pendiente] |
| Recuperados al día 365 | [pendiente] |
| Fallecidos al día 365 | [pendiente] |
| \(\widehat{R}_0\) diario | [pegar tabla o resumen] |

**Análisis.** [Describir la evolución diaria de susceptibles, infectados activos, recuperados y fallecidos; indicar el pico y el total acumulado. Relacionar los resultados con \(\beta,\gamma,\mu\), la semilla y las limitaciones de la grilla y de la estimación empírica de \(R_0\). No inferir causalidad ni generalizar a una población real sin validación.]
