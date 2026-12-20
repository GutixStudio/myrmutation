# Hormiga por capas (B9)

La hormiga se dibuja con **capas de pixel art apiladas** (`Scripts/Ants/AntVisual.cs`). Este documento fija las medidas para que el arte definitivo (F16) sustituya a los placeholders sin tocar código. Si A13 (contrato de escala) cambia algún número, se actualiza aquí y en `AntVisual.PixelsPerUnit`.

> **La reina ya no va por capas (2026-12-13):** son dibujos enteros de Naroa, ver [Reina](#reina-fotogramas-enteros). Lo demás de este documento es de la obrera.

## Lienzo y colocación

| | Obrera |
|---|---|
| Lienzo de cada capa | 32 × 20 px |
| Mirando a | la derecha |
| Pivote | abajo al centro |
| Píxeles por unidad | 32 |
| Tamaño en el juego | 1 × 0,625 u |

- **Todas las capas usan el mismo lienzo entero** (no se recortan), así se apilan en la misma posición y no hace falta colocarlas a mano.
- Los pies tocan la **fila inferior** del lienzo (fila 0).
- Importación: Sprite (Single), Pixels Per Unit 32, Pivot *Bottom Center*, Filter *Point*, Compression *None*, **Read/Write activado** (lo necesita el cambio de paleta).

## Capas (de atrás adelante)

| Capa | Obrera | Notas |
|---|---|---|
| Patas | `legs_0` … `legs_3`, `legs_idle` | 4 fotogramas al andar y 1 parada |
| Abdomen | `abdomen` | |
| Tórax | `thorax` | incluye el peciolo |
| Cabeza | `head_menor`, `head_media`, `head_mayor` | la casta se distingue por la cabeza |
| Mandíbula | `mandible_menor`, `mandible_media`, `mandible_mayor` | |
| Antenas | `antenna` | |

Placeholders en `Art/Ants/Placeholder/` (colores planos, tamaño exacto). El arte definitivo puede ir en otra carpeta: basta con arrastrarlo a los huecos del componente **AntVisual** del prefab `Ant`.

## Reina: fotogramas enteros

- `Art/Pixel/Ant/Queen/`: `queen_idle_1` … `queen_idle_5` (parada, en bucle) y `queen_walk_1` … `queen_walk_12` (andar). Lienzo de **58 × 32 px** a 64 píxeles por unidad (0,906 × 0,5 u), **mirando a la izquierda**, con los pies en la fila de abajo en todos y el mismo encaje.
- `queen_idle_1` y `queen_walk_1` son el mismo dibujo: así se pasa de andar a parada sin salto.
- La carpeta fija la importación sola (`PixelArtImporter`: pivote abajo al centro, Read/Write).
- Para sustituirlos, mismo nombre de archivo. Si cambia el número de fotogramas: *Myrmutation → Hormiga → Asignar fotogramas de la reina*, que los pone en el prefab `Ant`. Si cambia el lienzo, `AntVisual.QueenCanvas`.
- Velocidad: `queenIdleRate` (6 fotogramas por segundo, parada) y `queenStride` (0,09 u recorridas por fotograma, andar), en `AntVisual`.
- Sin piezas de genes: es un dibujo entero. Una tara cambiaría el tono de todo, también de la corona.

## Colores: dibujar con 4 grises

Para que las taras cambien de **paleta** (no de tinte), el cuerpo se dibuja solo con estos 4 grises exactos; el juego los cambia por la paleta de la casta o de la tara:

| Tono | RGB | Uso |
|---|---|---|
| 0 | 32, 32, 32 | contorno |
| 1 | 96, 96, 96 | sombra |
| 2 | 160, 160, 160 | base |
| 3 | 224, 224, 224 | brillo |

Cualquier otro color (ojos, detalles) se queda tal cual.

## Animación (la hace el código)

- **Andar:** cambia el fotograma de patas cada 0,09 u recorridas; en los fotogramas 1 y 3 el cuerpo sube **1 px**.
- **Trabajar:** el cuerpo sube y baja 1 px. **Comer:** la cabeza baja 1 px a ratos.
- **Excavar:** cabeceo; cabeza, mandíbula y antenas bajan 1 px y avanzan 1 px a golpes.
- Todo se mueve en **píxeles enteros**: no hace falta dibujar fotogramas para eso.

## API para genes (C10)

- `AntVisual.SetPart(BodySlot, Sprite)`: cambia una pieza por otra del mismo lienzo (`null` vuelve a la normal).
- `AntVisual.SetPalette(Color[4])` / `ClearPalette()`: paleta propia.
- Sin llamar a nada: al publicarse `AntMutated`, la hormiga aplica sola `GeneData.bodyPart` en su hueco (`GeneData.slot`) y, si el gen es una tara, una paleta con el color del gen (`GeneData.tint`) y el sombreado de la normal.
