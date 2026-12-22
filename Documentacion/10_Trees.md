# 10 · Árboles

Escena `TR_Trees` · código en `Project/Assets/10_Trees`.

## Idea

Colonización del espacio (Runions et al., 2007). La copa se llena de puntos de luz y en cada ronda:

1. cada punto tira de la rama más cercana, si está a menos de *Seen from*;
2. cada rama de la que tiran crece 17 cm en la dirección media;
3. los puntos a menos de *Used up from* de una rama se gastan.

De esas tres reglas salen ramas que se abren, se bifurcan y no se tocan. El tronco sube solo hasta ver luz.

Los puntos están en una rejilla y cada uno recuerda su rama más cercana, así que una rama nueva solo mira los de alrededor.
Un árbol de 4.200 puntos crece en unos 10–20 ms.

## Varios árboles

Comparten los puntos, y se los queda quien llega antes. Con seis árboles, el 5 % de la luz acaba en un árbol distinto de
aquel para el que se puso. Las copas se paran donde empieza la vecina.

## Del esqueleto a la malla

- **Grosor**: modelo de tubos. El radio a la 2,35 es la suma de los de sus hijas.
- **Tubos**: cada rama sigue a su hija más gruesa; las demás empiezan dentro de ella, y así no se ve la unión.
- **Hojas**: cometas de cuatro vértices en las ramas finas, con la normal hacia fuera de la copa para una sombra suave.

Cada vértice guarda de dónde sale y cuándo. Crecimiento, viento, color, caída de la hoja y nieve ocurren en el shader:
la malla se hace una sola vez.

## ¿Se parece a un árbol?

El número de Strahler es 1 en las puntas y sube uno donde se juntan dos ramas iguales. En árboles reales cada orden tiene
entre 3 y 5 veces más ramas que el siguiente. Aquí, media de 20 semillas:

| Copa | Razón |
|---|---|
| Redonda | 4,8 |
| Cono | 4,2 |
| Plana | 4,3 |
| Llorona | 3,5 |
| Corazón | 5,4 |

Nada en el código busca ese número. La de corazón se pasa un poco.

## Qué queda por hacer

- Niveles de detalle para un bosque entero.
- Sombra que apague los puntos de debajo, y no solo quien llega antes.
- Obstáculos.

## Referencias

- A. Runions, B. Lane, P. Prusinkiewicz, *Modeling Trees with a Space Colonization Algorithm*, 2007.
- K. Shinozaki et al., *A Quantitative Analysis of Plant Form: The Pipe Model Theory*, 1964.
