# 01 · Heightmaps con ruido

Escena `HM_Heightmaps` · código en `Project/Assets/01_Heightmaps`.

## Los tres ruidos

Todos usan la misma tabla de permutación barajada con la semilla (Fisher-Yates) y se escalan a [−1, 1].

| Ruido | En los puntos de la red | Entre ellos | Medido (400.000 puntos) |
|-------|-------------------------|-------------|-------------------------|
| Value | un valor aleatorio | se mezclan con el fade quíntico | desviación 0,45 |
| Perlin | un gradiente aleatorio; el ruido vale **0** | producto escalar gradiente · desplazamiento, mezclado | desviación 0,30 |
| Simplex | gradientes en una red triangular | cada esquina aporta `(0,5 − r²)⁴ (g · d)` | desviación 0,54 |

- **Fade quíntico** `6t⁵ − 15t⁴ + 10t³`: primera y segunda derivada nulas en 0 y 1, así no hay pliegues en
  los bordes de celda (el `3t² − 2t³` original sí deja la segunda derivada discontinua).
- **Perlin**: con gradientes unitarios el máximo teórico es √2/2, así que se multiplica por √2.
- **Simplex**: se *sesga* el plano para que los triángulos sean cuadrados, se busca la celda, se des-sesga y se
  decide qué triángulo es comparando x₀ con y₀. Solo hay 3 esquinas en lugar de 4. Medí el máximo de la suma
  (±0,0101) y lo escalé a ±1 con 99 (Gustavson usa 70 porque sus gradientes miden √2). Su red es más fina, así
  que lo muestreo a mitad de frecuencia para compararlo con los otros dos.

## fBm

    h = Σ ruido(p · lacunaridad^o) · persistencia^o  /  Σ persistencia^o

Dividir entre la suma de amplitudes mantiene el resultado en [−1, 1] con cualquier número de octavas (test).
Cada octava se desplaza un poco para que las redes no coincidan en el origen.

- **Ridged**: `1 − 2|n|` convierte los ceros del ruido en crestas: cordilleras.
- **Domain warping** (Quilez): `h(p + w · (fbm(p + a), fbm(p + b)))`. El mapa se dobla como un fluido.
- **Isla**: `(h + 1)(1 − falloff) − 1`, con un falloff suave según la distancia al borde más cercano.

## Render

Una textura de 256² (`TextureQuad`): color por altura respecto al nivel del mar y **hillshade**. La normal
sale de las diferencias centrales de la propia altura, con un factor de relieve, y se ilumina desde el
noroeste. El panel muestra:

- el perfil de altura de la fila central (la línea blanca del mapa);
- el histograma de alturas. En la vista *Compare* aparecen los tres ruidos y sus tres histogramas.

## Medidas

- 256² con 6 octavas: ~40 ms en el player (Mono) con `Parallel.For` por filas.
- Detalle (cambio en un paso corto / cambio en uno largo): 0,023 con 1 octava → 0,039 con 6 (test).

## Pendiente

- Vista 3D de la malla.
- Ruido en GPU para regenerar en tiempo real.
- Erosión: es la demo 02.
