# Documentación · Procedural Generation

Apuntes de estudio de cada demo: qué técnica es, de dónde sale, qué he hecho distinto y qué queda por hacer.

## Método de trabajo

1. Ver el vídeo o leer el artículo de referencia.
2. Leer el código original **solo como referencia** (los repos de Sebastian Lague están en
   <https://github.com/SebLague>).
3. Cerrar el original y escribir la demo desde cero en este repo: núcleo en C# puro (`Scripts/Core`), un
   MonoBehaviour con `[DemoScene("Nombre")]` y tests EditMode que **midan** algo.
4. Añadir algo que el original no tenga y contarlo en el README.
5. Registrar la demo en `_Menu/Scripts/DemoCatalog.cs` y ejecutar **Lab → Rebuild scenes and build settings**.

## Hoja de ruta

| # | Demo | Referencia | Qué aporto yo |
|---|------|------------|---------------|
| 01 | Heightmaps | Lague, *Procedural Landmass Generation*; Perlin; Gustavson; Quilez | Tres ruidos escritos desde cero, histogramas comparados, warping, isla |
| 02 | Erosión hidráulica | Beyer (2015); Lague, *Hydraulic-Erosion* (`R18`), *Erosion-Demo* (`R12`) | Contabilidad de masa exacta, mapa de cambios, nivel de base contra pozos sin fondo |
| 03 | Marching squares/cubes | Lorensen & Cline; Bourke; Lague, *Marching-Cubes* (`R21`) | Tabla generada, no copiada; tests de malla cerrada, Euler, área y volumen |
| 04 | Terraforming | Lague, *Terraforming* (`R42`) | Malla dibujada sin pasar por la CPU; copia CPU espejo verificada; GPU vs CPU medido |
| 05 | Planetas procedurales | Lague, *Procedural Planets*, *Solar-System* (`R36`) | Cráteres con ley de potencias, LOD por quadtree en hilos, mapeo cubo-esfera medido |
| 06 | La Tierra con datos reales | Lague, *Geographical-Adventures* (`R17`); Snyder; Šavrič et al. | Siete proyecciones directa e inversa, Tissot por el jacobiano, distorsión medida |
| 07 | Generadores de mapas | Práctica de IA (ESNE); Gumin, *WaveFunctionCollapse*; Perlin | Ruido, autómata de cuevas y WFC en un panel; movido desde U_AI_Cookbook |
| 08 | Ciudad | Chen et al. (2008); Parish & Müller (2001) | Grafo comprobado con Euler, rodeo medido contra 4/π, ventanas sin texturas, tráfico |
| 09 | Mazmorra | Dormans (2010); Coxon, *metazelda* | Todas las situaciones comprobadas, explorador que no sabe nada, luz de antorchas calculada |
| 10 | Árboles | Runions et al. (2007); Shinozaki et al. (1964) | Luz compartida entre árboles, estaciones en el shader, ramificación contrastada con árboles reales |
| 11 | Atlas | Braun y Willett (2013); Barnes et al. (2014) | Mundo entero por pasos, idiomas propios, mapa dibujado a plumilla con letras de trazo |
| 12 | Interiores | Wong y Liu (1986); Merrell et al. (2010) | Búsqueda a la vista, muebles que dejan pasar, sol por las ventanas con los muros cortados |
| 13 | Constructor de cuento | *Tiny Glade* (2024), solo la idea | Escrito desde cero: sin operaciones booleanas, piezas con nombre propio que crecen, deshacer y compartir como texto |
| 14 | Patrones vivos | Turing (1952); Pearson (1993); Jones (2010); vídeos de Sebastian Lague, solo la idea | Escrito desde cero: sin compute shaders, versión de referencia en C#, caza de reglas, vasijas al torno |
| 15 | Crónica | Grinblat y Bucklew (2017); Ryan (2018); Rosenfelder | Historia con causas, idiomas que cambian, mapa en pergamino, cuentos elegidos solos, sobre la tierra de la demo 11 |
- [01 · Heightmaps](01_Heightmaps.md)
- [02 · Erosión](02_Erosion.md)
- [03 · Isosuperficies](03_Isosurfaces.md)
- [04 · Terraforming](04_Terraforming.md)
- [05 · Planetas](05_Planets.md)
- [06 · La Tierra](06_Earth.md)
- [07 · Generadores de mapas](07_MapGenerators.md)
- [08 · Ciudad](08_City.md)
- [09 · Mazmorra](09_Dungeon.md)
- [10 · Árboles](10_Trees.md)
- [11 · Atlas](11_Atlas.md)
- [12 · Interiores](12_Interiors.md)
- [13 · Constructor de cuento](13_Storybook.md)
- [14 · Patrones vivos](14_Patterns.md)
- [15 · Crónica](15_Chronicle.md)
