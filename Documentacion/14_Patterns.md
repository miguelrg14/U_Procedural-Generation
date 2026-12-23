# 14 · Patrones vivos

Escena `PT_Patterns` · código en `Project/Assets/14_Patterns`. La idea de los tres sistemas viene de vídeos de Sebastian Lague; el código y el taller de alfarería son propios.

## Idea

Nadie pinta las vasijas: el esmalte crece solo. Hay tres maneras de que crezca, y las tres dan la vuelta al mundo (lo que sale por un lado entra por el otro), así que no hay costura en la vasija.

## Reacción (`Growers.cs`, clase `Reaction`)

Dos sustancias, A y B. A se vierte en todas partes, B se come a A para hacer más B, y B se retira a cierto ritmo. A se extiende el doble de rápido que B, y eso basta para que salgan manchas en vez de una mezcla uniforme.

- Solo cambian dos números (cuánto A entra y cuánto B se quita) entre leopardo, cebra, laberinto y agujeros.
- **Inclinar**: si B se extiende más hacia los lados que hacia arriba, las rayas se ordenan.
- **Mapa**: todas las reacciones en una imagen. El eje horizontal no es la cantidad que se quita sin más, sino su distancia a la línea `sqrt(f)/2 - f`, donde un mundo lleno de B deja de poder alimentarse. Todo lo interesante está alrededor de esa línea; sin este cambio, la mayor parte del mapa sale lisa.

## Anillos (clases `Rule`, `Rings` y `Hunt`)

Cada celda está viva o no. Mira qué parte de sus vecinas vive en un anillo cercano y en otro lejano, y cada franja de la regla dice si vive o muere. La última que se cumple gana.

La regla entera sale de un número. La mayoría mueren, lo llenan todo o se quedan en ruido. `Hunt.Good` prueba cada una en una placa de 64 × 64 durante 45 pasos y mide tres cosas: cuántas viven, cuántas cambian todavía y cuántas parejas de vecinas son distintas, comparado con lo que daría el azar. Pasa más o menos una de cada siete.

## Moho (clase `Slime`)

65.536 caminantes. Cada uno deja rastro, huele tres puntos por delante y gira hacia el más fuerte. El rastro se extiende y se borra. Con varias clases, el rastro ajeno resta, y nunca comparten terreno.

## En la tarjeta gráfica (`Patterns-Grow.shader`, `Grower.cs`)

WebGL no tiene compute shaders. Cada paso es una imagen pintada a partir de la anterior:

| Sistema | Qué guarda la imagen | Pasos |
|---|---|---|
| Reacción | A y B en dos canales de 32 bits | Una pasada |
| Anillos | Viva o no, y la memoria de los últimos momentos | Una pasada de 361 lecturas |
| Moho | Lugar, rumbo y clase de cada caminante | Mover, dibujar un punto por caminante sumando, extender y borrar |

La versión en C# es la referencia. Las pruebas comparan las dos: tras 400 pasos la reacción difiere en menos de una millonésima, y en los anillos no hay ni una celda distinta. Sin tarjeta gráfica (en la integración continua) esas tres pruebas se saltan.

## Vasijas (`Pot.cs`)

Una vasija es el radio a 65 alturas. El patrón se coloca a lo largo de la pared, midiendo la curva, para que no se estire. Con el barro (3) la mano tira del radio. Para saber dónde toca el ratón se camina por el rayo hasta entrar en la vasija.

El sombreado (`Patterns-Studio.shader`) no usa mapas de sombra: conoce el lugar y el tamaño de cada vasija y calcula cuánto tapa la ventana.

## Controles

G: qué crece · N: otro patrón, o buscar otra regla · 1, 2, 3: añadir, borrar, barro · C: colores · F: cocer · P: otra vasija · V: plano · botón derecho: girar · rueda: acercar · R: empezar · espacio: parar

## Para hacer imágenes

`-ptKind 0-2 -ptWhich N -ptColor N -ptPot N -ptSteps N -ptView 0-2 -ptFar D -ptTurn A -ptFire 1`
