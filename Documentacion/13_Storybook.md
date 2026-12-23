# 13 · Constructor de cuento

Escena `SB_Storybook` · código en `Project/Assets/13_Storybook`. La idea de que los detalles respondan al dibujo viene de *Tiny Glade*.

## Idea

Se dibujan rectángulos, círculos y líneas. Lo demás (piedras, tejas, vigas, ventanas, puertas, arcos, hiedra, arbustos) no lo coloca nadie.

## Todo sale de un plano corto (`Plan.cs`)

Una casa son ocho números. Un muro o un camino, una lista de puntos. El plano se escribe como texto, y ese texto sirve para deshacer,
copiar, pegar y guardar. Si el texto está mal, no se cambia nada.

## No se corta ninguna malla (`Builder.cs`)

Dos casas que se cruzan no se restan. Cada pieza pregunta si su centro cae dentro de otro cuerpo:

- Si cae dentro, no se pone. Las tejas de dos tejados acaban justo donde se encuentran.
- Una ventana pregunta por varios puntos: si algo la taparía, no existe.
- Las paredes sí se atraviesan, pero lo de dentro no se ve.

Es más barato que las operaciones booleanas y nunca falla por casos raros de geometría.

## Puertas, ventanas y arcos (`Openings.cs`)

| Qué | Cuándo |
|---|---|
| Puerta | Donde un camino llega (a menos de 1,2 m) o atraviesa. Sin camino, en el primer lado libre |
| Ventana | En cada tramo de 1,65 m de cada planta, si nada la tapa ni toca otra |
| Arco | Donde un camino cruza un muro |

Las ventanas se cuentan desde el centro de la fachada. Así, al estirar una casa, aparecen nuevas en los extremos y las demás no saltan.

## Solo crece lo nuevo (`Mason.cs`)

Cada pieza tiene un nombre que no depende de su posición (tejado, fila, columna desde el centro). El albañil recuerda cuándo vio ese
nombre por primera vez y lo escribe en los vértices. El vertex shader hace crecer la pieza desde ese momento, con un pequeño rebote.
Reconstruir la casa entera en cada fotograma no se nota: lo que ya estaba, sigue igual.

## Rehacer solo lo necesario

Cada cosa guarda una huella de sus datos y de los de todo lo que la toca. Al cambiar algo, solo se rehace lo que tiene otra huella: unos
6 ms por cosa en el PC.

## La pradera (`Land.cs`)

Una imagen de 512 × 512 (12 cm por píxel) dice cuánta hierba, camino y sombra de pared hay en cada sitio. La leen el suelo, para los adoquines,
y cada brizna de hierba, para encogerse. Solo se repinta el rectángulo que cambia. Los árboles se encogen si les construyen encima y
vuelven cuando se quita.

## Luz

De noche se encienden las ventanas y los doce faroles más cercanos a donde se mira.
