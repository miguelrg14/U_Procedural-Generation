# 08 · Ciudad

Escena `CT_City` · código en `Project/Assets/08_City`.

## Idea

Una ciudad entera desde una semilla, en cinco pasos en los que cada uno solo usa el anterior:

1. **Campo de direcciones** (`StreetField`): en cada punto, hacia dónde van las calles.
2. **Calles** (`Tracer`): líneas que siguen el campo a una distancia fija unas de otras.
3. **Grafo** (`StreetGraph`): dónde se cruzan. Sus caras son las manzanas.
4. **Parcelas y edificios** (`Plot`, `CityPlan`): la manzana se parte hasta el tamaño pedido y cada trozo se retranquea.
5. **Malla y tráfico** (`CityMesh`, `Traffic`).

Las vistas *Field*, *Streets* y *City* enseñan los pasos 1, 3 y 5.

## El campo

Una calle no tiene sentido, solo dirección: 0° y 180° son la misma. Si se suman vectores, dos cuadrículas opuestas
se anulan. Se suman con el **ángulo doblado** (cos 2θ, sin 2θ) y al final se divide entre dos. Es lo mismo que sumar
tensores simétricos sin traza, como en Chen et al. (2008).

- `AddGrid`: una dirección fija que pierde peso con la distancia.
- `AddRadial`: anillos alrededor de un centro, y radios en la otra familia.
- *Winding* gira el campo despacio con ondas suaves.

La segunda familia de calles es siempre la perpendicular, y por eso casi todas las esquinas son rectas.

## Las calles

Cada línea avanza por el campo hasta salir de la ciudad o acercarse demasiado a otra de su familia. Las avenidas van
primero; las calles rellenan lo que queda. Solo las avenidas cruzan el río. Una línea que se queda corta se alarga
hasta la siguiente, y las que aun así no cierran nada se podan.

## Un grafo sin cruces falsos

Las manzanas se sacan recorriendo cada calle con la manzana a la izquierda y girando a la izquierda en cada esquina.
Eso solo funciona si ninguna calle pasa por encima de otra sin esquina. Se comprueba con Euler: V − E + F = 2.

Al principio fallaba: unir las esquinas que están a menos de 5 m mueve un poco las calles y crea cruces nuevos. Repetir
el paso no bastaba, porque algunas parejas se empujaban sin fin. La solución fue repetirlo **uniendo cada vez desde
menos lejos** (×0,6). En 240 ciudades (3 estilos, 2 radios, 40 semillas) la fórmula sale 2 en todas y las manzanas
cubren el disco con un error menor del 2 %.

## Parcelas

- `SplitDents` corta la manzana en piezas convexas: retranquear una pieza convexa es solo cortar por planos.
- `Divide` parte por el lado largo de su caja mínima hasta el tamaño pedido (420 m² en las afueras, 1.500 en el centro).
- `Inset` mete cada lado una distancia propia: media calle más la acera si da a la calle, poco si es medianera.
- Una parcela sin fachada, muy estrecha o demasiado pegada a una calle ajena se queda en jardín.

La densidad (dos centros con caída gaussiana) decide torre, bloque o casa y las plantas.

## Dibujo

Toda la ciudad es una malla de unos 98.000 vértices. El shader coloca las ventanas en metros, sin texturas: de lejos,
cuando son menores que un píxel, se funden con su media para que no parpadeen. De noche cada ventana decide con un
hash si hay alguien. La sombra es la de URP, con la distancia ampliada mientras la escena está abierta y devuelta al salir.

Los 480 coches recorren el grafo: van por la derecha, frenan en las esquinas y ante el coche de delante. No se ceden
el paso en los cruces.

## Medidas

| | |
|---|---|
| Calles | unos 40–44 km en un radio de 620 m |
| Edificios | unos 1.500 |
| Rodeo medio por las calles | 17–25 % más que en línea recta |
| Cuadrícula infinita | 4/π − 1 = 27 % |
| Plano · malla | unos 440 · 140 ms en el player de Windows; el plano se calcula en otro hilo |

## Qué queda por hacer

- Relieve: ahora todo es llano.
- Cruces con prioridad o semáforos.
- Fachadas con balcones y entradas.

## Referencias

- G. Chen, G. Esch, P. Wonka, P. Müller, E. Zhang, *Interactive Procedural Street Modeling*, SIGGRAPH 2008.
- Y. Parish, P. Müller, *Procedural Modeling of Cities*, SIGGRAPH 2001.
- B. Jobard, W. Lefer, *Creating Evenly-Spaced Streamlines of Arbitrary Density*, 1997.
