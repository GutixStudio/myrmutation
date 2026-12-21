# Inventario de assets · Beta (v0.2.1)

Versión presentada: **v0.2.1** (itch.io), compilada desde `develop` (commit `7d0edc0`, tag `v0.2.1`).

Este inventario recoge qué assets hay en el proyecto, quién los ha hecho, de dónde salen, si son definitivos y qué los va a sustituir. Todo es propio del equipo salvo la fuente (Red Hat, incluida en TextMesh Pro, SIL OFL 1.1) y la UI por defecto de Unity. No hay assets descargados de internet.

**Estados:**
- **Def.:** definitivo.
- **Prov.:** provisional (placeholder).
- **A sustituir:** se hizo como definitivo, pero hay que rehacerlo en pixel art.
- **Por integrar:** arte terminado que todavía no está en la build.

## 1. Lo que se ve en la v0.2.1

| Asset | Ruta | Nº | Autor | Procedencia / licencia | Estado | Sustitución prevista |
|---|---|---|---|---|---|---|
| Ilustraciones de salas (Real, Guardería, Despensa, Hongos, Festín y vacía) | `Art/Rooms/room_*.png` | 6 | Naroa Jiménez | Propio (alfa, F1 y F3) | A sustituir (estilo cartoon) | Salas en pixel art (F15, R1, P0) |
| Piezas del túnel (marching squares) | `Art/Tiles/Placeholder/ms_*.png` | 15 | Ayoze González | Propio, generadas por script (A6) | Prov. | Túnel en pixel art de Naroa (hecho, por integrar) → A14 (R1, P0) |
| Piezas del plano azul (relleno y contorno) | `Art/Tiles/Placeholder/Blueprint/ms_*_bp`, `_line` | 30 | Ayoze González | Propio, generadas por script (A9) | Prov. | Se generan a partir del túnel de Naroa al integrarlo (A14) |
| Ruido del papel del plano | `Art/Tiles/Placeholder/Blueprint/bp_paper_noise.png` | 1 | Ayoze González | Propio, generado por script | Def. | — |
| Grieta y terrones de excavación | Generados por código (`DigCracks`, `DigChunks`) | — | Ayoze González | Propio | Prov. | `dig_crack_1..3` y `dirt_chunk_1..3` de Naroa (F15, R1) |
| Hormiga y reina | Formas por código + `Art/PlaceHolders/Circle.png` y `Square.png` | 2 | Equipo (alfa) | Propio | Prov. | Hormiga por capas en pixel art (B9 + F16, R1, P0) |
| Iconos de genes (Glotona, Mandíbula cortadora, Patas corredoras) | `Data/Genes/Icons/Icon_*.png` | 3 | Alonso Cancela *(confirmar autoría)* | Propio *(confirmar)* | Prov. | Iconos en pixel art (F18, R2, P1) |
| Shaders del plano (rejilla por niveles y silueta de las hormigas) | `Shaders/BlueprintGrid.*` y `BlueprintSilhouette.*` | 2 + 2 materiales | Ayoze González | Propio | Def. | — |
| Fuente | `TextMesh Pro/Fonts/LiberationSans.ttf` | 1 | Red Hat (incluida en TextMesh Pro) | SIL Open Font License 1.1 (`LiberationSans - OFL.txt`) | Prov. | Fuente pixel con tildes y ñ, con licencia CC0 u OFL (E21, R1–R2, P1) |
| Botones, paneles y barras de la UI | Sprites por defecto de Unity UI | — | Unity Technologies | Incluidos en el motor | Prov. | E21 (9-slice) y F19 (R3, P2) |
| Plantilla web | `WebGLTemplates/Myrmutation/` | 1 | Equipo | Propio | Def. | — |
| **Sonido (música y efectos)** | `Audio/` (vacía) | 0 | — | — | **No hay** | Gestor de audio, música y efectos con licencia CC0 o CC BY, apuntados en Créditos (E24, R1–R2, P0) |

## 2. Hecho y pendiente de integrar

| Asset | Dónde está | Nº | Autor | Estado | Falta |
|---|---|---|---|---|---|
| Túnel en pixel art (16 × 16) | Rama `featura/A16-hormiga-pixel`, `Art/Pixel/Tiles/` | 15 | Naroa Jiménez | Def. (por integrar) | Fusionar en `develop` (A14) |
| Interior oscuro del túnel (15 máscaras × 3 variantes) | Rama `featura/A16-hormiga-pixel`, `Art/Pixel/Tiles/Interior/` | 45 | Naroa Jiménez | Def. (por integrar) | Fusionar (A14) |
| Primera hormiga Media (patas ×4, abdomen, tórax y cabeza) | Rama `featura/A16-hormiga-pixel`, `Art/Pixel/Ant/` | 7 | Naroa Jiménez | Por integrar | Faltan las cabezas Menor y Mayor, las mandíbulas, las antenas, las patas paradas y la reina (F16) |
| Hormiga por capas (`AntVisual`, B9) con placeholders de colores planos | `develop`, `Art/Ants/Placeholder/` (fusionada después de la v0.2.1) | 14 (los 10 de la reina, borrados) | Iñigo García | Prov. | Arte de Naroa (F16). Al fusionar la rama del pixel art hay que elegir un solo sistema de hormiga |
| Reina (5 fotogramas de parada y 12 de andar, 58 × 32) | `Art/Pixel/Ant/Queen/queen_*.png` | 17 | Naroa Jiménez | Def. (integrado) | — |
| Mosca (volar 8, posada 4, poner 6 y muerte 9; 56 × 48) | `Art/Pixel/Fly/fly_*.png` | 27 | Naroa Jiménez | Def. (integrado) | — |
| Tallo del parásito (Ophiocordyceps, 23 × 22) | `Resources/Infection/infeccion_hongo.png` | 1 | Naroa Jiménez | Def. (integrado) | — |

## 3. Sustituciones pendientes y planificación

| Qué | Issue | Responsable | Sprint | Prioridad |
|---|---|---|---|---|
| Paleta y prueba de pixel art dentro del juego | F14 | Naroa | R1 | P0 |
| Cámara con zoom entero y escala del pixel art | A13 | Ayoze | R1 | P0 |
| Túnel, grieta y terrones en pixel art, integrados | A14 | Ayoze | R1 | P0 |
| 5 salas en pixel art (336 × 192 y 432 × 240) e iconos de tarjeta | F15 | Naroa | R1 | P0 |
| Hormiga y reina por capas | B9 (código, ya en `develop`) + F16 (arte) | Íñigo + Naroa | R1 | P0 |
| Sonido: gestor de audio, música y efectos | E24 | Por asignar | R1–R2 | P0 |
| UI en pixel art: lienzo virtual y fuente | E21 | Por asignar | R1–R2 | P1 |
| Estratos, superficie y montículo | F17 | Naroa | R2 | P1 |
| Iconos (modo Construcción, estado, log y genes) | F18 | Naroa, o un pack CC0 recoloreado | R2 | P1 |
| Botones, paneles, pantallas y busto de la Dra. Coleóptera | F19 | Naroa | R3 | P2 |
| Logo, portada de itch, banners, capturas y gif | F20 | Naroa | R3 | P1 |

**Plan B del arte.** Si a mitad de R1 falta arte, las piezas que no lleguen se cubren con packs CC0 de pixel art recoloreados con la paleta. Su autor y su licencia se apuntan en este inventario y en Créditos.

**Regla para los assets de terceros.** Antes de subir cualquiera, se apuntan en esta tabla y en la pantalla de Créditos su autor, el enlace de origen y la licencia.
