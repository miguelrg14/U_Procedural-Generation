# 09 · Mazmorra

Escena `DG_Dungeon` · código en `Project/Assets/09_Dungeon`.

## Idea

Primero la misión y luego el sitio donde se juega, como haría un diseñador:

1. **Misión** (`Mission`): un grafo de salas, cerraduras, llaves, atajos y caídas.
2. **Comprobación** (`Solver`, `Explorer`): se juega de todas las formas posibles.
3. **Planta** (`Floor`): tamaño y forma de cada sala, y pasillos de dos casillas.
4. **Malla y luz** (`FloorMesh`).

## La misión

El grafo crece por zonas en una cuadrícula. La zona *k* cuelga de una zona anterior a través de una puerta que pide la
llave *k*, y esa llave se pone al final de alguna zona anterior. Por inducción, ninguna llave queda detrás de su puerta.

- **Atajos**: solo entre salas de la misma zona.
- **Caídas** (un solo sentido): solo hacia una zona que pide un subconjunto de las llaves de la de origen.
- **Tensión**: sube dentro de cada zona y vuelve a empezar, algo más alta, en la siguiente. Decide cuántos enemigos hay.
- Detrás de cada puerta hay una sala de descanso, y los fondos de saco sin llave tienen un cofre.

## La comprobación

Una **situación** es una sala y las llaves en la mano. Se recorren todas las alcanzables con Dijkstra y después se va
hacia atrás desde el jefe: la que no aparezca es una trampa.

El explorador no sabe nada: va a la sala sin ver más cercana a la que puede entrar y recuerda las puertas cerradas.

## La luz

Cada esquina de suelo y pared suma las antorchas que ve; la línea de visión va casilla a casilla. Si pasa justo por una
esquina, solo se corta cuando los dos lados están cerrados, y así ver es mutuo. El parpadeo y el farol del que anda se
añaden en el shader. Cada vértice sabe a qué sala pertenece, y una textura de 256 × 1 dice cuáles se han visto.

## Medidas

| | |
|---|---|
| Mazmorras probadas | 3.000 (8–45 salas, 0–6 cerraduras) |
| Situaciones sin salida | 0 |
| Situaciones, como mucho | 342 |
| Explorador frente al camino más corto | 1,6 veces de media |
| Plano · comprobación · luz | unos 7 · 8 · 40 ms la primera vez, en otro hilo |

## Qué queda por hacer

- Llaves que se gastan: el orden en que se usan importaría y habría que comprobar muchas más situaciones.
- Combate de verdad: los enemigos solo decoran.
- Varias plantas.

## Referencias

- J. Dormans, *Adventures in Level Design: Generating Missions and Spaces for Action Adventure Games*, 2010.
- T. Coxon, *metazelda*.
