# 02 · Erosión hidráulica

Escena `ER_Erosion` · código en `Project/Assets/02_Erosion`. Usa el ruido de la demo 01 para el terreno.

## La gota (Beyer, 2015)

Cada gota nace en un punto al azar con velocidad 1 y agua 1, y avanza un paso de una celda cada vez:

1. **Dirección**: mezcla la dirección anterior (inercia) con la bajada del gradiente bilineal, y normaliza.
2. **Desnivel** `Δh` entre la posición nueva y la vieja.
3. **Capacidad** = `max(−Δh, pendiente mínima) · velocidad · agua · C`.
4. **Si sube** (`Δh > 0`): rellena el hoyo que deja atrás, como mucho `Δh`.
   **Si lleva de más**: suelta una fracción del exceso.
   **Si no**: erosiona una fracción de lo que le cabe, como mucho `−Δh`.
5. `v² ← v² − Δh · g`; el agua se evapora un poco.

Depositar es bilineal, en las 4 esquinas de la celda. Erosionar se reparte en un **disco** de radio 3 con
pesos decrecientes: si se cava una sola celda salen pozos de un píxel, y el test mide que sin disco el corte más
hondo es 1,9 veces mayor.

## Contabilidad

Cada unidad de material se cuenta:

    terreno perdido = sedimento que sale por el borde = erosionado − depositado

El test lo comprueba con error relativo < 1e-5; en la demo el panel lo muestra como "Unaccounted" (≈ 1e-7).

## Lo que encontré al medir

- **El borde es un desagüe.** Las gotas que salen se llevan su sedimento y nada rellena las celdas de al lado:
  tras 300.000 gotas en 256² llegaban a −300 (el terreno empieza en [0, 1]).
- Probé a **limitar la velocidad**: no lo arreglaba.
- Probé a **renormalizar el disco recortado** en el borde: peor, porque concentra toda la erosión en las pocas
  celdas que quedan dentro y rompe el límite "nunca más hondo que el desnivel".
- **Solución: nivel de base** (el mar). Ninguna celda baja de él. Es lo que pasa en la realidad: un río no
  cava por debajo de su desembocadura.

## Render

- *Terrain*: color por altura y hillshade, teñido de arena donde se depositó y de roca oscura donde se cortó.
- *Change*: rojo erosionado, azul depositado.
- Gráfica de erosionado y depositado acumulados.

## Medidas

- 2.000 gotas por frame en 256²: ~44 ms en el player (Mono, un hilo; ~11 ms en .NET 9); 150.000 gotas: ~10.000 unidades movidas.

## Pendiente

- Versión GPU (una gota por hilo, con atómicos o aceptando carreras como hace Lague).
- Erosión térmica (derrumbe por ángulo de reposo) para las laderas.
