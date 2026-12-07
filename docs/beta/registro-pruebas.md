# Registro de pruebas, cambios e incidencias · Beta (v0.2.1)

Versión presentada: **v0.2.1** (itch.io), compilada el 25/11/2026 desde `develop` (commit `7d0edc0`, tag `v0.2.1`). Corrige el fallo de la v0.2-beta, en la que las obreras no excavaban.

## 1. Pruebas automáticas (Unity Test Framework, EditMode)

Se ejecutan en el editor (Test Runner → Run All) y en batchmode antes de cada PR del área A. **La v0.2.1 tiene 105 tests, todos en verde.**

| Archivo | Tests | Qué comprueba |
|---|---|---|
| `NestGridTests` | 10 | Tipos de casilla, estratos, holgura, anillo de pared, montículo y entrada |
| `GridNavigatorTests` | 17 | A\*, que un túnel diagonal pintado con el pincel quede conectado, que a las salas solo se entre por las puertas y la recolocación de hormigas atrapadas |
| `DigPlannerTests` | 33 | Pincel y borrado, colocación de salas y sus motivos de rechazo, coste con estratos y +25 %, reparto por ruta, excavación continua, cesión de reservas y ofertas a obreras que piden a destiempo |
| `DigJobTests` | 11 | Dos obreras por bloque, liberar sin quitar el hueco a otra, conservar el progreso al soltar y cancelar |
| `RoomSpawnerTests` | 8 | Prefab al terminar la sala, salas iniciales y hormigas bajadas al suelo |
| `BuildModeTests` | 7 | Confirmar y cancelar el plano, pausa y velocidad al salir, botones bloqueados |
| `DigCracksTests` | 7 | Fases de la grieta, trozos por casilla y grieta tenue en un bloque abandonado |
| `DigChunksTests` | 4 | Terrones por casilla excavada y reutilización del pool |
| `DigTestDriverTests` | 7 | Cuadrilla de prueba (obsoleta; se borra con ella) |
| `CalendarTests` | 1 | Calendario de estaciones |

Las áreas B, C, D y E no tienen tests automáticos: se prueban con escenas de prueba y partidas. En la rama del pixel art (`featura/A16-hormiga-pixel`) hay 31 tests más (`PixelArtTests` y `PixelPiecesTests`), que entrarán cuando se fusione.

## 2. Escenas de prueba

Hay una escena por tarea, con el ID en el nombre, en `Scenes/Test/`:
- Construcción: `Test_A6` a `Test_A11`.
- `Test_B6`, `Test_B8` y `B_Demo`.
- `C3` y `D7`.
- `Test_E12`, `Test_E13` y `Test_E17`.

## 3. Pruebas de juego

| Fecha | Quién | Prueba | Resultado | Acción |
|---|---|---|---|---|
| 23/10 | Íñigo | UI en móvil (E15) | El botón ×3 quedaba tapado por el de pantalla completa de itch | Barra de velocidad movida y tamaños mínimos táctiles |
| 26/10 | Ayoze | Partida 1: primera expedición hacia el día 9 | Hambre del día 5 al 10. Se gana por poco el día 21, comiéndose 4 hormigas en el Festín | Aviso de comida baja (D9) |
| 26/10 | Ayoze | Partida 2: expediciones desde el día 3 | 131 de comida al llegar el invierno; se gana con 11 hormigas vivas | El invierno solo se gana si se mandan expediciones pronto: hace falta un tutorial (E22) |
| 26/10 | Ayoze | Modo Construcción en un móvil real | La lupa no se distingue bien y la lista de salas estorba al colocar una sala | A15 (release, P1) |
| 26/10 | Ayoze | Medición de la cuadrilla de excavación | El hambre llega antes que el cansancio; las obreras tardaban unos 2 min en volver a cavar | Vuelven a cavar en cuanto comen |
| 08/11 | Ayoze | Excavación con el cerebro de B6, en escena de prueba | **Ninguna obrera conseguía bloque:** 1.300 ofertas perdidas y 0 recogidas en 40 s | Corregido en #161 (Íñigo, 24/11) |
| 15/11 | Equipo | Montaje final en `Game` | La cuadrilla de prueba y el cerebro se pisaban | Cuadrilla quitada de `Game` |
| 25/11 | Ayoze | Build v0.2-beta publicada | **No excavaba:** se compiló antes de #161 | Hotfix v0.2.1 desde `develop` |

*(Añadir aquí las partidas de T4, el testeo general del equipo: día de la 1.ª expedición, comida al llegar el invierno y resultado.)*

## 4. Cambios respecto a la alfa (v0.1-alpha)

| Sistema | Alfa | Beta |
|---|---|---|
| Construcción | 8 zonas fijas, un menú por zona y un mínimo de obreras por obra | Hormiguero excavable en una rejilla fina. El jugador dibuja planos de túneles y salas, y los excavan las obreras libres. La velocidad depende de la fuerza y del estrato |
| Modo Construcción | — | Plano azul con rejilla por niveles, pincel, fantasma de sala, Confirmar y Cancelar, lupa táctil y hormigas en silueta |
| Salas | Se colocan en una zona | Prefabs de tamaño fijo con puertas laterales. El coste sube un 25 % con cada sala y se excavan por capas |
| Navegación | Waypoints a mano y A\* | A\* sobre la rejilla, con rutas suavizadas y caché |
| Superficie | — | Montículo con cráter (la única entrada) y hierba transitable |
| IA | Comer, descansar y trabajar | Además, Excavar (B6), obreras ociosas que pasean (B8) y reparto por el suelo de las salas |
| Economía | El hongo se convertía en comida solo | La Despensa produce con obreras y cada sala dice por qué no produce (D8) |
| Expediciones | 1–3 hormigas que desaparecen | Salen y vuelven andando por la entrada. Tamaño libre y botín que escala con la fuerza y los genes (D7, D10) |
| Genética | Devorar desde el panel de la hormiga | Menú del Festín con descubrimiento de especies (C9) y el efecto de cada gen a la vista (C7) |
| Claridad | HUD básico | Log de sucesos (E11), estadísticas y previsión de invierno (D6, E12), burbuja de estado (B7), panel e icono de sala (E13, E14) y lista de hormigas (E17) |
| Arte | Cartoon; hormigas con formas básicas | Se decide pasar a pixel art. El túnel y la primera hormiga de Naroa están hechos y montados en la rama `featura/A16-hormiga-pixel`, pendientes de fusionar |

## 5. Incidencias pendientes por gravedad

**Crítica (bloquea el recorrido principal):** ninguna conocida en la v0.2.1. *(Confirmar en itch con una partida completa en PC y en móvil.)*

| Gravedad | Incidencia | Dónde se ve | Plan |
|---|---|---|---|
| Alta | No hay sonido | Todo el juego | E24 (R1–R2, P0) |
| Alta | Arte provisional en túneles, hormigas, UI e iconos; el pixel art no está en la build | Todo el juego | A13, A14, B9, F14–F18 (R1–R2) |
| Alta | Un jugador nuevo se queda sin comida si no manda expediciones pronto | Primeras partidas | Tutorial E22 (P0) y balance D12 (P0) |
| Alta | En móvil, la lupa casi no se ve y la lista de salas tapa al colocar | Modo Construcción | A15: pincel por bloques, Deshacer y salas que se arrastran (P1) |
| Media | La biomasa se acumula pero no sirve para nada | HUD | D11 (P1) |
| Media | Excavar gasta energía como estar parada, no como trabajar (pendiente de decidir) | Balance | D12 |
| Media | La partida dura unos 7 min a ×1; el objetivo de duración está por decidir | Balance | E20 y D12 |
| Baja | La hormiga se inclina en las cuestas en cualquier ángulo (con pixel art se deformará) | Hormigas | Ya resuelto en la rama del pixel art (A13) |
| Baja | En las capas altas de una sala, la obrera cava desde el suelo con el bloque por encima | Excavación de salas | Aceptado (la grieta lo disimula). La alternativa de rampa y bancos está guardada |
| Baja | En cuevas grandes pintadas a mano, las rutas cruzan por el centro y no por el suelo | Navegación | Solo si molesta en el feedback |
| Baja | La boca del cráter acaba en un corte recto | Superficie | La tapará el arte del montículo (F17) |
| Baja | Faltan las rayas diagonales en los planos y las flechas en las puertas | Modo Construcción | Probablemente sobran con el plano en cuadrados; se cierra en A15 |
| Técnica | `DigTestDriver` (la cuadrilla de prueba) sigue en el código y en `Test_A8` a `Test_A11` aunque ya no se usa | Proyecto | Borrarlo con sus tests y sus escenas (A16) |
| Técnica | El paquete `com.unity.feature.2d` da 8 errores CS0234 la primera vez que se abre el proyecto sin `Library` (los arregla el API Updater) | Al clonar | Sustituirlo por los paquetes 2D sueltos (A13) |
| Técnica | Dos sistemas de hormiga por capas: `AntVisual` (B9, en `develop`, a 32 px por unidad) y `AntPixelVisual` (rama del pixel art, a 64) | Al fusionar | **Resuelto** (07/12): decidido `AntVisual`. La escala de 64 px por unidad va en otra PR |

Detalle de cada decisión y cambio técnico: `docs/beta/decisiones.md`. Planificación de la release: issues con etiquetas `P0`, `P1` y `P2` en GitHub.
