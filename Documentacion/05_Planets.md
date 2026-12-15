# 05 · Planetas procedurales

Escena `PL_Planets` · código en `Project/Assets/05_Planets`. Usa el `Noise3D` de la demo 03.

## Del cubo a la esfera

Cada cara del cubo tiene su normal y dos ejes A, B con `A × B = normal`, así todas se enrollan igual. Un punto de
la cara con (u, v) en [0, 1]² pasa a la esfera de dos maneras:

| Mapeo | Celda más grande / más pequeña (64²) |
|-------|--------------------------------------|
| Normalizar | 5,03 |
| *Spherify*: `x' = x·√(1 − y²/2 − z²/2 + y²z²/3)` (y lo análogo para y, z) | 1,29 |

Con *spherify* las celdas quedan mucho más parejas. Las caras se tocan sin costura con los dos mapeos (test).

## Forma

    altura = continentes + cordilleras · tierra + colinas + cráteres

- **Continentes**: fBm 3D de baja frecuencia menos un sesgo, para que parte quede bajo el mar. Con océano, la
  malla se aplana al nivel del mar y el color indica la profundidad.
- **Cordilleras**: ruido *ridged* `(1 − |n|)²` en 4 octavas, solo donde el continente sale del agua.
- **Cráteres**: perfil en x = distancia / radio:
  - cuenco `x² − 1` cortado por un *smooth max* a la altura del fondo: fondo plano;
  - borde gaussiano justo fuera del radio.

  La profundidad escala con el radio.
- **Tamaños de cráter**: ley de potencias truncada, `N(> r) ∝ r^−2,2`, muestreada invirtiendo su distribución.
  Con 400 cráteres, los de radio < 2·mín superan más de 3 veces a los de radio > 4·mín (test). Los centros son
  uniformes en la esfera: un vector gaussiano normalizado.

## LOD por quadtree

- Cada cara empieza como un cuadrado. Se divide en cuatro mientras la cámara esté a menos de `k ×` su anchura
  sobre la esfera (≈ tamaño · π/2 · radio).
- Las hojas son parches de 32² que se construyen en **hilos de trabajo** (`Task.Run`). El hilo principal solo
  crea la `Mesh`, como mucho 64 por frame.
- Un parche que aún no ha llegado lo tapa su antepasado más cercano ya construido.
- Caché con desalojo de lo que lleva 120 frames sin dibujarse.

### Costuras

- **Normales**: cada parche muestrea un anillo extra fuera de su cuadrado, así la normal del borde sale igual
  que la del vecino, incluso entre caras del cubo (el plano de la cara simplemente se prolonga). Test: producto
  escalar > 0,9999.
- **Grietas entre niveles**: un vecino más fino tiene vértices de más en el borde compartido. Una **falda**
  (*skirt*) cuelga del borde hacia el centro y tapa el hueco.

## Medidas

- Parche de 32²: ~9 ms en un hilo para la Tierra, ~23 ms para la Luna (600 cráteres a comprobar por vértice).
- A 14.000 km (escala Tierra): 72 parches, 166.000 triángulos.

## Pendiente

- Índice espacial de cráteres (ahora se recorren todos por vértice).
- Atmósfera y océano con shader propio.
- Morphing entre niveles para que el cambio de LOD no salte.
