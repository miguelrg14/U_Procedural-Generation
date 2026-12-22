# 12 · Interiores

Escena `IN_Interiors` · código en `Project/Assets/12_Interiors`.

Una casa por dentro: la planta, las puertas, las ventanas, los muebles y alguien que vive en ella.

## La planta (`Plan`)

La casa se corta en dos una y otra vez. Los cortes se escriben como una expresión en notación polaca (Wong y Liu, 1986):
`salón cocina | baño -` es salón y cocina lado a lado, y el baño detrás. Así **ninguna habitación puede pisar a otra ni dejar
huecos**, y todo el esfuerzo va a lo que hace buena una casa.

Se prueban cambios pequeños mientras se enfría (recocido simulado):

- cambiar dos habitaciones de sitio;
- girar una fila de cortes;
- mover un corte de sitio, que cambia la forma del árbol;
- que una habitación ceda o gane algo de área.

Lo que se penaliza: puertas que no caben, habitaciones estrechas o alargadas, sin ventana, y un recibidor que no da a la calle.
Si se enfría con algún fallo, vuelve a empezar desde otro sitio.

## Los muebles (`House`)

- Cada mueble prueba todos los sitios contra las paredes y se queda con el mejor desde el que **aún se puede pasar**: un cuerpo de
  44 cm tiene que llegar a todas las puertas y al frente de cada mueble.
- El sofá y la tele se ponen juntos, y el armario nunca tapa una ventana.
- Si falta algo necesario, la habitación se intenta de nuevo con más azar y muebles más pequeños.

## La luz (`ProcGen-Interiors.shader`)

- Los muros se ven cortados, pero la sombra la da **una casa invisible entera y con techo**. Por eso el sol entra solo por las
  ventanas.
- Cada vértice sabe en qué habitación está: la lámpara no atraviesa paredes, y la sombra de los rincones se calcula con la
  distancia a los muros, sin mirar la pantalla.

## Lo que encontró una medida

Al recorrer la casa entera salían muebles inalcanzables que en su habitación sí se alcanzaban. Cada habitación tenía su propia
rejilla y la casa otra, y en los pasos justos no coincidían. Con las mismas casillas en las dos, 0 en 300 casas.

## Medidas

| | |
|---|---|
| Órdenes de cortes al azar sin ningún fallo | 0 de 150.000 |
| Casas encontradas sin ningún fallo | 300 de 300 |
| Búsqueda, 1 dormitorio · 4 y estudio | 36 · 173 ms (.NET; en el player de Windows, unas 4 veces más) |
| Pruebas de cambio, 1 dormitorio · 4 y estudio | 50.000 · 218.000 |
| Amueblar | unos 5 ms (.NET), unos 50 muebles |

## Referencias

- D. F. Wong, C. L. Liu, *A New Algorithm for Floorplan Design*, DAC 1986.
- P. Merrell, E. Schkufza, V. Koltun, *Computer-Generated Residential Building Layouts*, SIGGRAPH Asia 2010.
