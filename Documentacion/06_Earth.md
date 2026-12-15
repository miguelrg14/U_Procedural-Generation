# 06 · La Tierra con datos reales

Escena `EA_Earth` · código en `Project/Assets/06_Earth` · datos generados con `Tools/EarthData`.

## Datos

| Fichero | Origen (dominio público) | Contenido |
|---------|--------------------------|-----------|
| `ProcGen-EarthHeight.bytes` | NASA Visible Earth, *Topography* (16384 × 8192, 16 bits) | Media por cajas a 1024 × 512, equirectangular, 0 = nivel del mar |
| `ProcGen-EarthCountries.bytes` | Natural Earth, *Admin 0 countries* 1:110m (GeoJSON) | 177 países, solo el anillo exterior de cada polígono, 10 640 puntos |

`Tools/EarthData` es una consola .NET con un lector PNG de 16 bits mínimo y un lector GeoJSON que mide la
profundidad de los arrays en vez de fiarse del tipo (`Polygon` / `MultiPolygon`). Se ejecuta una vez:

    dotnet run -c Release -- <topografía.png> <países.geojson> Project/Assets/06_Earth/Resources

## Proyecciones

Todas en la esfera unidad, con `Forward(λ, φ) → (x, y)` e `Inverse(x, y) → (λ, φ)`:

| Proyección | Fórmula | Conserva |
|------------|---------|----------|
| Plate carrée | x = λ, y = φ | distancias en meridianos |
| Mercator | y = ln tan(π/4 + φ/2), cortada en ±85,05° | ángulos (conforme) |
| Lambert cilíndrica | y = sin φ | área |
| Mollweide | 2θ + sin 2θ = π sin φ (Newton); x = 2√2/π · λ cos θ, y = √2 sin θ | área |
| Equal Earth | polinomio en θ = asin(√3/2 · sin φ) (Šavrič et al., 2018); inversa por Newton | área |
| Ortográfica | el globo visto desde lejos; la cara oculta no se dibuja | nada, pero se ve natural |
| Azimutal equidistante | distancia al centro = ángulo c | distancias desde el centro |

El mapa se pinta al revés: cada píxel se invierte a (λ, φ) y toma el color del mapa sombreado. Fronteras,
retícula y elipses van hacia delante, y la línea se levanta donde salta la costura de ±180°.

## Distorsión: indicatriz de Tissot

El jacobiano se aproxima con diferencias centrales: una columna es el paso hacia el este (dividido por cos φ,
la longitud real de ese paso) y otra hacia el norte. Sus valores singulares a ≥ b son los semiejes de la
elipse en que se convierte un círculo pequeño:

- escala de área = a · b;
- distorsión angular máxima = 2 asin((a − b) / (a + b)).

Medido en la demo:

| Proyección | Área | Groenlandia / Congo |
|------------|------|---------------------|
| Esfera (verdad) | — | 0,94 |
| Plate carrée | 1 – 6,4× | 3,57 |
| Mercator | 1 – 40× | 15,4 |
| Lambert, Mollweide, Equal Earth | 1 en todas partes | 0,94 |

Ningún mapa plano conserva a la vez área y ángulos (Gauss, *Theorema Egregium*).

## Tests (`ProcGen.Earth.Tests`)

- Las siete proyecciones van y vuelven con error < 1e-9.
- Valores conocidos: Mercator a 45°, el polo de Mollweide, los límites de Equal Earth, la cara oculta del globo.
- Las equivalentes tienen área 1 en todas las latitudes; Mercator es conforme con área 1 / cos²φ.
- Los datos: mar en mitad del Atlántico, montaña en el Himalaya y el Altiplano.
- Groenlandia y Congo dan su área oficial con error < 3 %; las equivalentes conservan su proporción.

## Idea tomada

Sebastian Lague, *Geographical Adventures* (`R17`): usar datos reales de la Tierra. Aquí el foco es otro:
comparar proyecciones y medir lo que deforma cada una.
