# 15 · Crónica

Escena `CH_Chronicle` · código en `Project/Assets/15_Chronicle`. La tierra (relieve, ríos, lluvia, costa) es la de la demo 11; todo lo que pasa encima es nuevo.

## Idea

Muchos generadores hacen un lugar. Este hace además lo que pasó en él: unos pueblos se asientan en un continente pequeño, se viven unos siglos año a año y cada suceso apunta a lo que lo causó. Después se recorre el tiempo sobre un mapa antiguo y a cualquier cosa se le puede preguntar «¿por qué?».

## La tierra (`Land.cs`)

El mapa de la demo 11 se reparte en comarcas cuyas fronteras siguen el terreno difícil. Cada comarca tiene sitio para un pueblo, con lo que puede alimentar y lo que ofrece: río, puerto, altura, madera o volcán. Los caminos se buscan con A*, así que rodean montañas y aprovechan el mar.

## La historia (`History*.cs`)

Cada año hay cosechas, nacimientos y muertes; los pueblos llenos mandan gente fuera y los vacíos quedan en ruinas. Los caminos nacen del comercio y por ellos viajan las pestes. Las coronas pasan a herederos, se casan y se usurpan; las guerras empiezan por un motivo (agravio, fe, ambición, sucesión) y terminan con un resultado; los pueblos lejanos se rebelan y los reinos caídos a veces vuelven. Coronas, espadas y estandartes cambian de mano, se pierden y aparecen.

Todo suceso guarda sus **causas**, sus actores y lo que cambia de dueño. Nada se decide de antemano y la misma semilla da la misma historia. Cada año deja una foto pequeña (dueños, habitantes, fe), de modo que saltar a cualquier año no vuelve a simular.

## Los idiomas (`Tongue.cs`)

Cada pueblo tiene sus sonidos y sus terminaciones para pueblos, ríos, hombres y mujeres. Un nombre se guarda como se dijo la primera vez; cómo se dice en un año sale de los cambios de sonido que el idioma ha sufrido hasta entonces, así que todos sus nombres se mueven a la vez. Un pueblo que pasa mucho tiempo en manos extrañas recibe nombre nuevo.

## Las frases y los cuentos (`Writer.cs`, `Teller.cs`)

Las frases salen de plantillas con varias formas, con artículos y plurales cuidados. El «¿por qué?» sigue hacia atrás la causa principal. «Cuéntame un cuento» puntúa cadenas de 5 a 8 sucesos enlazados por causas (pesan las caídas, las vueltas, los hallazgos; se premia que sigan las mismas personas, cosas o lugares y se castiga repetir), y elige las mejores sin repetirse demasiado.

## El mapa (`MapArt.cs`, `Chronicle-*.shader`)

El suelo lo pinta un shader: pergamino, costas con líneas, y fronteras de reino a brocha que se funden de un año a otro. Montes, bosques, caminos, ruinas, asedios, escudos y letras son tinta en mallas. Los nombres se colocan solo donde caben (`Labels.cs`): ninguno pisa a otro, así que de lejos salen menos. No hay caras: cada reino y cada persona tiene un escudo hecho por reglas (`Arms.cs`).

## Lo medido (tests y equipo de desarrollo)

| Qué | Cuánto |
|---|---|
| 400 años de historia (.NET, editor) | unos 150 ms |
| Tierra, historia y todo lo previo al dibujo | unos 450 ms |
| Mundo listo en el ejecutable, repartido en trozos | 1,5 a 3 s; el trozo más largo, unos 80 ms |
| Saltar a un año cualquiera | unos 15 a 20 ms |
| Parecido de letras entre nombres: mismo idioma / distintos | 0,96 / 0,19 (coseno) |
| Fotogramas en gráfica integrada, 1280 × 720, reproduciendo | entre 90 y 150 por segundo, con algún tirón corto al redibujar |

## Límites

- La población solo crece a largo plazo: las pestes y las guerras la frenan, pero no hay hundimientos de una civilización.
- Las frases salen de plantillas y en una partida larga se reconocen. Los cuentos enlazan causas reales, pero no tienen protagonista ni final buscado.
- De lejos muchos pueblos quedan sin nombre; hay que acercarse.
- No se ha compilado ni medido la versión web de esta demo.
