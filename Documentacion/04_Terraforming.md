# 04 · Terraforming

Escena `TF_Terraforming` · código en `Project/Assets/04_Terraforming`. Usa la tabla y el `ScalarField3` de la
demo 03.

## Idea

Un planeta es un volumen de densidad de 128³ celdas, sólido donde es positivo:

    densidad = radio − |p| + fuerza · fbm3D(p · frecuencia)

recortada a ±0,2. Lejos de la superficie el valor no importa, y sin límite, después de cavar mucho en un sitio
haría falta mucho más pincel para rellenarlo. La capa exterior del volumen se fija a −0,2: la superficie siempre
queda cerrada, aunque se cave contra la pared.

## Todo en la GPU

1. **Pincel** (kernel `Edit`): solo se lanza sobre la caja de muestras que toca el pincel.
   `densidad += cantidad · (1 − smoothstep(d / r))`.
2. **Marching cubes** (kernel `March`): un hilo por celda. La tabla es la que genera la demo 03 al arrancar,
   subida como buffer de 256 × 16 enteros. Los triángulos van a un *append buffer*.
3. **Dibujo indirecto**: `CopyCount` copia el número de triángulos a los argumentos de dibujo. Se dibujan
   3 vértices por instancia y una instancia por triángulo, y el vertex shader lee el triángulo de su instancia.
   **La CPU nunca ve la malla.**

Por qué instancias: si se añadieran vértices sueltos, el orden de los *append* entre hilos no está garantizado y
los tríos se mezclarían. Con un triángulo por elemento y una instancia por triángulo no hace falta ni un kernel
que multiplique el contador por 3.

## La copia en CPU

El ratón necesita la superficie para saber dónde pintar, y leer el volumen de la GPU cada frame sería lento. Así
que cada trazo se aplica **dos veces**: con el kernel y con `TerrainVolume.Brush`, la misma fórmula en C#. El rayo
avanza medio paso de celda con muestreo trilineal hasta que la densidad es positiva y luego bisecciona.

Un test lee el volumen de la GPU y lo compara con la copia: diferencia máxima < 1e-5.

## Medidas (GTX 1660 Ti)

| | Tiempo de un remallado completo | Triángulos |
|---|---|---|
| GPU (incluye esperar la lectura) | 1,9 ms | 60.276 |
| CPU, código de la demo 03 | 130 ms | 60.276 |

El mismo número de triángulos en las dos: otro test lo comprueba.

## Detalles

- Una ternaria sobre structs (`v = id == 0 ? tri.a : tri.b`) no compila en HLSL. El editor no se quejó en los
  tests; solo el build. Ahora uso `if`.
- La capacidad del buffer es de 0,25 triángulos por celda (524.288). Un planeta normal usa ~60.000.

## Pendiente

- Remallar solo los chunks tocados (ahora se remalla todo, pero con 1,9 ms no hace falta).
- Agua y atmósfera, como en el original.
- Colisiones: requerirían leer la malla, al menos cerca del jugador.
