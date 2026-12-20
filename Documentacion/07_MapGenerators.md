# 07 · Generadores de mapas

Escena `MG_MapGenerators` · código en `Project/Assets/07_MapGenerators`.

Viene de la práctica 4 de IA de 3º de ESNE (generación procedural, enunciado en
[`07_MapGenerators/`](07_MapGenerators/)). Estaba como demo 04 de U_AI_Cookbook; aquí encaja mejor,
junto a los demás generadores, y usa el marco común del proyecto (panel, cámara 2D y lotes de formas).

## Tres formas de hacer un mapa

| Generador | Cada celda depende de | Idea |
|-----------|-----------------------|------|
| Ruido | Solo de sus coordenadas | Perlin fractal (octavas, persistencia) cortado en biomas por altura; modo isla que hunde los bordes |
| Cuevas | Sus 8 vecinas | Autómata celular: roca si más de 4 vecinas son roca, suelo si menos de 4 |
| WFC | Lo ya decidido alrededor | 16 baldosas de carretera; un lado con carretera solo encaja con otro lado con carretera |

## Wave function collapse

Cada celda guarda las baldosas que aún son posibles. Cada paso:

1. Elige la celda no decidida de menor entropía (la que tiene menos opciones), con desempate aleatorio.
2. Fija una de sus baldosas al azar.
3. Propaga: quita de las vecinas las baldosas que ya no encajan, y sigue en cadena mientras algo cambie.

Si una celda se queda sin opciones hay contradicción y se empieza otra vez. En la demo el frente azul
brillante es la entropía baja: la siguiente elección siempre cae junto a lo ya construido.

## Cuevas

Con menos de ~40 % de roca inicial las cuevas se abren en un único espacio; con más de ~52 % se cierran
en bolsas sueltas. En 5 o 6 generaciones el ruido queda estable.

## Tests

`ProcGen.MapGenerators.Tests`: WFC termina con todas las carreteras conectadas en varias semillas, empieza
con todas las baldosas en todas partes, propaga una observación a las vecinas, solo encaja lados iguales,
entropía cero solo en celdas decididas, misma semilla mismo mapa; el ruido es determinista, tiene todos los
biomas, la isla tiene agua en el borde y queda en rango; el autómata quita las celdas aisladas.

## Referencias

- Maxim Gumin, *WaveFunctionCollapse* (2016). La implementación es propia, con baldosas sencillas.
- Ken Perlin, *An Image Synthesizer* (1985).
- Autómatas de cuevas tal como se difundieron en RogueBasin.
