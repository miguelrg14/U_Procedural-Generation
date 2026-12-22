# 11 · Atlas

Escena `AT_Atlas` · código en `Project/Assets/11_Atlas`.

Un mundo por pasos, cada uno apoyado solo en los anteriores, y el mapa antiguo que alguien habría dibujado de él.

## El mundo (`World`)

1. **Puntos** (`Web`): un panal con cada punto algo movido. Siempre seis vecinos, sin triangular nada.
2. **Costa**: ruido por encima de un nivel elegido para que la tierra ocupe lo pedido.
3. **Relieve**: el terreno sube y los ríos lo cortan, más cuanta más agua llevan. El agua entra desde el mar por el camino más bajo, y así no quedan pozos.
4. **Lluvia**: el viento coge agua del mar y la suelta al subir. Detrás de las montañas llega seco.
5. **Pueblos** donde hay río, puerto y llano. **Reinos** desde cada capital, por días de viaje.
6. **Caminos**: el más rápido, y más barato si ya hay uno, así que se juntan. Lo que queda aparte se une por mar.
7. **Nombres** (`Tongue`): cada pueblo tiene sus sonidos, sus sílabas y sus terminaciones.

## El dibujo (`Chart`, `Pen`, `Lettering`)

- Los triángulos se guardan en el orden en que se dibujan: enseñar solo los primeros es ver el mapa a medio hacer.
- Las letras son trazos de una plumilla ancha inclinada. Sale gruesa o fina según hacia dónde va, sin fuente.
- Los nombres se colocan de mayor a menor, probando sitios, y ninguno puede tapar a otro.

## Lo que encontró un test

Los contornos salían con el lado alto a la derecha y no a la izquierda. En el mapa solo se notaba en que cada reino pintaba su frontera en el lado del vecino.

## Medidas

| | |
|---|---|
| Mundo · mapa | unos 190 · 160 ms en el player de Windows |
| Triángulos de tinta | unos 110.000 |
| Nombres que se tapan | 0 en 12 semillas |

## Referencias

- J. Braun, S. Willett, *A very efficient O(n), implicit and parallel method to solve the stream power equation*, 2013.
- R. Barnes, C. Lehman, D. Mulla, *Priority-Flood*, 2014.
