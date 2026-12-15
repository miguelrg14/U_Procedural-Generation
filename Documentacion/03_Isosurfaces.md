# 03 · Isosuperficies

Escena `IS_Isosurfaces` · código en `Project/Assets/03_Isosurfaces`. Tab cambia entre 2D y 3D.

## Marching squares

Cada celda se recorre en sentido antihorario. Donde el recorrido **sale** de la región interior empieza un
segmento; donde **vuelve a entrar**, acaba. Así cada segmento deja el interior a su izquierda, y como las celdas
vecinas comparten los cruces, los segmentos encadenan en bucles cerrados (test).

- **Interpolación**: el cruce está en `t = (iso − a) / (b − a)` a lo largo de la arista. Sin ella, en el centro:
  el contorno se vuelve escalonado.
- **Sillas** (dos esquinas dentro en diagonal): ambiguas. *Separate* las deja aparte, *Join* las une, *Average*
  decide con la media de las cuatro esquinas.
- **Relleno**: se recorre el borde de la celda saltando por el contorno en cada salida. Cada trozo es convexo, así
  que se dibuja directamente. El área de un círculo de radio 20 sale con un error < 0,1 %.

## Marching cubes: la tabla generada

No he copiado la tabla de 256 casos: la genero al arrancar.

1. Cada cara del cubo se contornea como una celda de marching squares, recorrida antihoraria **vista desde
   fuera**. En las sillas, las esquinas interiores quedan separadas.
2. Cada arista cortada pertenece a dos caras: en una es salida y en la otra entrada. Los segmentos encadenan
   en bucles.
3. Cada bucle se triangula.
4. Se escoge el sentido de giro global con el caso 1 (solo la esquina 0 dentro): la normal debe alejarse de ella.

Como la regla de cada cara depende solo de sus cuatro esquinas, dos cubos vecinos cortan la cara igual: no hay
grietas.

### El fallo del abanico

Al principio triangulaba cada bucle en abanico y **8 de 200 campos aleatorios no daban una malla cerrada**. La
causa: un bucle que pasa dos veces por la misma cara (una silla con túnel) recibía una diagonal *sobre la cara*.
El cubo vecino podía dibujar esa misma diagonal, y esa arista acababa compartida por tres o cuatro triángulos.
La solución es triangular buscando diagonales que no estén en ninguna cara, con memoria para no repetir
sub-bucles. Con eso, 0 de 200.

## Comprobaciones de malla

- **Aristas abiertas**: aristas dirigidas sin su inversa. Son 0 si la superficie está cerrada; con *Close the
  surface at the box* desactivado aparecen en las paredes.
- **Aristas mal orientadas**: aristas dirigidas repetidas.
- **Euler** `V − E + F`: 2 por cada burbuja y −2 por cada túnel. Esfera 2, dos esferas 4, giroide −106.
- **Área y volumen** (teorema de la divergencia). Esfera de radio 0,7 en 40³: ambos con error < 0,2 %.
- Las caras traseras se pintan en rojo en el shader: se ve al momento si algo está al revés.

## Un tropiezo de rendimiento

Comprobar la topología de 150.000 triángulos tardaba **70 s**. `long.GetHashCode` hace xor de las dos mitades, y
la clave de la arista (a, b) es `a << 32 | b`, así que casi todas las claves chocaban. Con un hash multiplicativo
baja a milisegundos.

## Normales

Salen del gradiente del campo (diferencias centrales) interpolado igual que la posición, no de los triángulos.
Por eso la superficie se ve suave a baja resolución. Interpolar puede doblar alguna astilla minúscula (< 5 % del
área media); sin interpolar no se dobla ninguna (test).

## Medidas

- Giroide 48³: campo 20 ms, marching cubes 44 ms en el player (Mono), 85.000 triángulos.

## Pendiente

- Versión GPU (compute shader con append buffer): es la base de la demo 04.
- Decidir las sillas interiores del cubo (asymptotic decider); ahora solo se resuelven las de las caras.
