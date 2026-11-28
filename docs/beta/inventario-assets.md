# Inventario de assets · Beta (v0.2.1)

Versión presentada: **v0.2.1** (itch.io). Su código está en el tag `v0.2.1` del repositorio (rama `featura/A16-hormiga-pixel`).

Este inventario recoge qué assets hay, quién los ha hecho, de dónde salen, si son definitivos y qué los va a sustituir. Todo es propio del equipo salvo la fuente (Red Hat, incluida en TextMesh Pro, con licencia SIL OFL 1.1) y la UI por defecto de Unity. No hay assets descargados de internet.

**Leyenda de estado:**
- **Def.:** definitivo.
- **Prov.:** provisional (placeholder).
- **A sustituir:** se hizo como definitivo, pero hay que rehacerlo en pixel art.

## 1. Lo que se ve en la v0.2.1

| Asset | Ruta | Nº | Autor | Procedencia / licencia | Estado | Sustitución prevista |
|---|---|---|---|---|---|---|
| Túnel en pixel art (marching squares, 16 × 16) | `Art/Pixel/Tiles/ms_*.png` | 15 | Naroa Jiménez | Propio | Def. | — (faltan las variantes `ms_1111_b` y `ms_1111_c`, en F15) |
| Interior oscuro del túnel (15 máscaras × 3 variantes) | `Art/Pixel/Tiles/Interior/` | 45 | Naroa Jiménez | Propio | Def. | — |
| Piezas del plano azul (relleno y contorno) | `Art/Pixel/Tiles/Blueprint/` | 30 | Generadas por script a partir del túnel de Naroa (herramienta de Ayoze González) | Propio | Def. | Se regeneran solas si cambia el túnel |
| Ruido del papel del plano | `Art/Tiles/Placeholder/Blueprint/bp_paper_noise.png` | 1 | Ayoze González | Propio, generado por script | Def. | — |
| Hormiga obrera Media (patas ×4, abdomen, tórax, cabeza) | `Art/Pixel/Ant/` | 7 | Naroa Jiménez | Propio | Def. (primera versión) | Faltan las cabezas Menor y Mayor, las mandíbulas, las antenas, las patas paradas y la reina (F16). Mientras tanto, las tres castas usan la cabeza Media y la reina mide como una obrera |
| Grieta y terrones de excavación | `Art/PlaceHolders/FX/` | 6 | Ayoze González | Propio, generados | Prov. | `dig_crack_1..3` y `dirt_chunk_1..3` de Naroa (F15, R1) |
| Ilustraciones de salas (Real, Guardería, Despensa, Hongos, Festín y vacía) | `Art/Rooms/room_*.png` | 6 | Naroa Jiménez | Propio (alfa, F1 y F3) | A sustituir (estilo cartoon) | Salas en pixel art (F15, R1, P0) |
| Iconos de genes (Glotona, Mandíbula cortadora, Patas corredoras) | `Data/Genes/Icons/Icon_*.png` | 3 | Alonso Cancela *(confirmar autoría)* | Propio *(confirmar)* | Prov. | Iconos en pixel art (F18, R2, P1) |
| Formas de respaldo de la hormiga | `Art/PlaceHolders/Circle.png`, `Square.png` | 2 | Equipo (alfa) | Propio | Prov. | Se quitan cuando estén todas las piezas de la hormiga (F16) |
| Shaders del plano (rejilla por niveles y silueta de las hormigas) | `Shaders/BlueprintGrid.*`, `BlueprintSilhouette.*` | 2 + 2 materiales | Ayoze González | Propio | Def. | — |
| Fuente | `TextMesh Pro/Fonts/LiberationSans.ttf` | 1 | Red Hat (incluida en TextMesh Pro) | SIL Open Font License 1.1 (`LiberationSans - OFL.txt`) | Prov. | Fuente pixel con tildes y ñ, con licencia CC0 u OFL (E21, R1–R2, P1) |
| Botones, paneles y barras de la UI | Sprites por defecto de Unity UI | — | Unity Technologies | Incluidos en el motor | Prov. | E21 (9-slice) y F19 (R3, P2) |
| Plantilla web | `WebGLTemplates/Myrmutation/` | 1 | Equipo | Propio | Def. | — |
| **Sonido (música y efectos)** | `Audio/` (vacía) | 0 | — | — | **No hay** | Gestor de audio, música y efectos con licencia CC0 o CC BY, apuntados en los créditos (E24, R1–R2, P0) |

## 2. En el repositorio, pero no en la v0.2.1

| Asset | Ruta | Nº | Autor | Estado | Nota |
|---|---|---|---|---|---|
| Piezas antiguas de túnel y plano (80 px) | `Art/Tiles/Placeholder/` | 15 + 30 | Ayoze González, generadas por script (A6 y A9) | Prov. | Solo las usan escenas de prueba de otras áreas (`Test_B6`, `Test_B8`, `D7` y `Test_E12`). Se borran cuando esas escenas pasen al arte nuevo |
| Hormiga por capas con `AntVisual` (B9), en colores planos | `Art/Ants/Placeholder/` (rama `develop`) | 24 | Iñigo García | Prov. | Se fusionó en `develop` después de compilar la v0.2.1. Al juntar las ramas hay que elegir entre `AntVisual` (B9) y `AntPixelVisual` (el que usa la v0.2.1) |

## 3. Sustituciones pendientes y planificación

| Qué | Issue | Responsable | Sprint | Prioridad |
|---|---|---|---|---|
| Paleta de 32 colores | F14 | Naroa | R1 | P0 |
| Juntar la rama de la v0.2.1 con `develop` y elegir el sistema de hormiga (B9 o `AntPixelVisual`) | A13 / B9 | Ayoze e Íñigo | R1 | P0 |
| Grieta, terrones y variantes del túnel | F15 / A14 | Naroa y Ayoze | R1 | P0 |
| 5 salas en pixel art (336 × 192 y 432 × 240) e iconos de tarjeta | F15 | Naroa | R1 | P0 |
| Resto de la hormiga (cabezas de casta, mandíbulas, antenas y patas paradas) y la reina | F16 | Naroa | R1 | P0 |
| Sonido: gestor de audio, música y efectos | E24 | Por asignar | R1–R2 | P0 |
| UI en pixel art: lienzo virtual y fuente | E21 | Por asignar | R1–R2 | P1 |
| Estratos, superficie y montículo | F17 | Naroa | R2 | P1 |
| Iconos (modo Construcción, estado, log y genes) | F18 | Naroa, o un pack CC0 recoloreado | R2 | P1 |
| Botones, paneles, pantallas y busto de la Dra. Coleóptera | F19 | Naroa | R3 | P2 |
| Logo, portada de itch, banners, capturas y gif | F20 | Naroa | R3 | P1 |

**Plan B del arte:** si a mitad de R1 falta arte, las piezas que no lleguen se cubren con packs CC0 de pixel art recoloreados con la paleta. El autor y la licencia de cada uno se apuntan en este inventario y en Créditos.

**Regla para los assets de terceros:** antes de subir cualquiera, se apuntan su autor, el enlace de origen y la licencia en esta tabla y en la pantalla de Créditos.
