# Registro de pruebas, cambios e incidencias · Beta (v0.2.1)

Versión presentada: **v0.2.1** (itch.io), compilada el 25/11/2026 desde la rama del pixel art (`featura/A16-hormiga-pixel`, etiqueta `v0.2.1` en el repositorio). Incluye el pixel art del túnel y de la hormiga y corrige el fallo de la v0.2-beta, en la que las obreras no excavaban.

## 1. Pruebas automáticas (Unity Test Framework, EditMode)

Se ejecutan en el editor (Test Runner → Run All) y en batchmode antes de cada PR del área A. **136 tests en la v0.2.1, todos en verde.**

| Archivo | Tests | Qué comprueba |
|---|---|---|
| `NestGridTests` | 10 | Tipos de casilla, estratos, holgura, anillo de pared, montículo y entrada |
| `GridNavigatorTests` | 17 | A\*, que un túnel diagonal pintado con el pincel quede conectado, salas solo por las puertas, recolocación de hormigas atrapadas |
| `DigPlannerTests` | 35 | Pincel y borrado, colocación de salas y sus motivos de rechazo, coste con estratos y +25 %, reparto por ruta, excavación continua, cesión de reservas, ofertas a obreras que piden a destiempo |
| `DigJobTests` | 11 | 2 obreras por bloque, liberar sin quitar el hueco de otra, conservar el progreso al soltar, cancelar |
| `RoomSpawnerTests` | 8 | Prefab al terminar la sala, salas iniciales, hormigas bajadas al suelo |
| `BuildModeTests` | 7 | Confirmar y cancelar el plano, pausa y velocidad al salir, botones bloqueados |
| `DigCracksTests` | 7 | Fases de la grieta, trozos por casilla, grieta tenue en un bloque abandonado |
| `DigChunksTests` | 4 | Terrones por casilla excavada y reutilización del pool |
| `DigTestDriverTests` | 7 | Cuadrilla de prueba (obsoleta; se borra con ella) |
| `CalendarTests` | 1 | Calendario de estaciones |
| `PixelArtTests` | 21 | Zoom por niveles enteros (1–4) y ajuste a la rejilla de píxeles; la hormiga nunca gira ni se escala; patas según la distancia recorrida; giro de 90° en los pozos; posturas al excavar (de lado, hacia abajo, en salas y en pozos de 3), sin que dos obreras se monten; silueta en el modo Construcción; reina sin escala |
| `PixelPiecesTests` | 8 | Las 15 piezas del túnel en el prefab; qué casillas son interior oscuro; 45 variantes de interior y variante fija por posición; repintado al excavar; el plano coincide con la forma de cada pieza |

Las áreas B, C, D y E no tienen tests automáticos: se prueban con escenas de prueba y partidas.

## 2. Escenas de prueba

Una escena por tarea, con el ID en el nombre (`Scenes/Test/`): `Test_A6`, `Test_A7`, `Test_A13` (copia completa de `Game`, para la construcción y el pixel art), `Test_B6`, `Test_B8`, `B_Demo`, `C3`, `D7`, `Test_E12`, `Test_E13` y `Test_E17`.

## 3. Pruebas de juego

| Fecha | Quién | Prueba | Resultado | Acción |
|---|---|---|---|---|
| 26/10 | Ayoze | Partida 1: primera expedición hacia el día 9 | Hambre del día 5 al 10. Se gana por poco el día 21, comiéndose 4 hormigas en el Festín | Aviso de comida baja (D9) |
| 26/10 | Ayoze | Partida 2: expediciones desde el día 3 | 131 de comida al llegar el invierno; se gana con 11 hormigas vivas | El invierno se gana si se mandan expediciones pronto: hace falta tutorial (E22) |
| 26/10 | Ayoze | Modo Construcción en un móvil real | La lupa no se distingue bien y la lista de salas estorba al colocar | A15 (release, P1) |
| 26/10 | Ayoze | Medición de la cuadrilla de excavación | El hambre llega antes que el cansancio; las obreras tardaban unos 2 min en volver a cavar | Vuelta a cavar en cuanto comen |
| 23/10 | Íñigo | UI en móvil (E15) | El botón ×3 quedaba tapado por el botón de pantalla completa de itch | Barra de velocidad movida y tamaños mínimos táctiles |
| 08/11 | Ayoze | Excavación con el cerebro de B6 en `Test_A13` | **Ninguna obrera conseguía bloque:** 1.300 ofertas perdidas y 0 recogidas en 40 s | Corregido (arreglo de Ayoze y #161 de Íñigo; se queda el de Íñigo) |
| 08–09/11 | Ayoze | Posturas al excavar en `Game` (×3) | De lado, hacia abajo y en salas, correctas. Hacia arriba solo se ha probado en tests | — |
| 15/11 | Equipo | Montaje final en `Game` | La cuadrilla de prueba y el cerebro se pisaban | Cuadrilla quitada de `Game` |
| 25/11 | Ayoze | Build v0.2-beta publicada | **No excavaba:** se compiló antes del arreglo del reparto | Hotfix v0.2.1 con el arreglo y el pixel art |

*(Añadir aquí las partidas de T4, el testeo general del equipo: día de la 1.ª expedición, comida al llegar el invierno y resultado.)*

## 4. Cambios respecto a la alfa (v0.1-alpha)

| Sistema | Alfa | Beta |
|---|---|---|
| Construcción | 8 zonas fijas, un menú por zona y un mínimo de obreras por obra | Hormiguero excavable en una rejilla fina, con planos de túneles y salas que excavan las obreras libres. La velocidad depende de la fuerza y del estrato |
| Modo Construcción | — | Plano azul con rejilla por niveles, pincel, fantasma de sala, Confirmar/Cancelar, lupa táctil y hormigas en silueta |
| Salas | Se colocan en una zona | Prefabs de tamaño fijo con puertas laterales; el coste sube un 25 % por cada sala y se excavan por capas |
| Navegación | Waypoints a mano y A\* | A\* sobre la rejilla, con rutas suavizadas y caché |
| Superficie | — | Montículo con cráter (única entrada) y hierba transitable |
| IA | Comer, descansar y trabajar | Además, Excavar (B6), obreras ociosas que pasean (B8) y reparto por el suelo de las salas |
| Economía | El hongo se convertía en comida solo | La Despensa produce con obreras y cada sala dice por qué no produce (D8) |
| Expediciones | 1–3 hormigas que desaparecen | Salen y vuelven andando por la entrada; tamaño libre y botín que escala con la fuerza y los genes (D7, D10) |
| Genética | Devorar desde el panel de la hormiga | Menú del Festín con descubrimiento de especies (C9) y efecto de cada gen a la vista (C7) |
| Claridad | HUD básico | Log de sucesos (E11), estadísticas y previsión de invierno (D6, E12), burbuja de estado (B7), panel e icono de sala (E13, E14), lista de hormigas (E17) |
| Arte | Cartoon; hormigas con formas básicas | Pixel art: túnel de Naroa con interior oscuro, primera hormiga por capas (que voltea, no gira, y adopta posturas al excavar), cámara con zoom por niveles enteros. Las salas siguen siendo las de la alfa |

## 5. Incidencias pendientes por gravedad

**Crítica (bloquea el recorrido principal):** ninguna conocida en la v0.2.1. *(Confirmar en itch con una partida completa en PC y en móvil.)*

| Gravedad | Incidencia | Dónde se ve | Plan |
|---|---|---|---|
| Alta | No hay sonido | Todo el juego | E24 (R1–R2, P0) |
| Alta | Mezcla de estilos: túnel y hormiga en pixel art, salas en cartoon y UI por defecto de Unity | Todo el juego | F15–F18, E21 (R1–R2) |
| Media | Solo hay arte para la obrera Media: las tres castas llevan la misma cabeza y la reina mide como una obrera | Hormigas | F16 (R1, P0) |
| Alta | Un jugador nuevo se queda sin comida si no manda expediciones pronto | Primeras partidas | E22 tutorial (P0) y D12 balance (P0) |
| Alta | En móvil la lupa casi no se ve y la lista de salas tapa al colocar | Modo Construcción | A15: pincel por bloques, Deshacer y salas que se arrastran (P1) |
| Media | La biomasa se acumula pero no sirve para nada | HUD | D11 (P1) |
| Media | Excavar gasta energía como estar parada y no como trabajar (pendiente de decidir) | Balance | D12 |
| Media | La partida dura unos 7 min a ×1; el objetivo está por decidir | Balance | E20 y D12 |
| Baja | En las capas altas de una sala, la obrera cava desde el suelo con el bloque por encima | Excavar salas | Aceptado (la grieta lo disimula). Alternativa de rampa y bancos guardada |
| Baja | En cuevas grandes pintadas a mano, las rutas cruzan por el centro y no por el suelo | Navegación | Solo si molesta en el feedback |
| Baja | La boca del cráter acaba en un corte recto | Superficie | La tapa el arte del montículo (F17) |
| Baja | Rayas diagonales en los planos y flechas en las puertas, sin hacer | Modo Construcción | Probablemente sobran con el plano en cuadrados; se cierra en A15 |
| Técnica | `DigTestDriver` (la cuadrilla de prueba) sigue en el código aunque ya no se usa; `Test_B6`, `Test_B8`, `D7` y `Test_E12` usan piezas antiguas | Proyecto | Borrarlo con sus tests y actualizar esas escenas (A16) |
| Técnica | El paquete `com.unity.feature.2d` da 8 errores CS0234 la primera vez que se abre sin `Library` (los arregla el API Updater) | Al clonar | Sustituirlo por los paquetes 2D sueltos (A13) |
| Técnica | La v0.2.1 está en una rama sin fusionar: `develop` no tiene el pixel art, y entretanto entró en `develop` otra hormiga por capas (`AntVisual`, B9, a 32 px por unidad) | Repositorio | Fusionar en R1 y elegir un único sistema de hormiga, con la escala de 64 px por unidad |

Detalle de cada decisión y cambio técnico: `docs/beta/decisiones.md`. Planificación de la release: issues con etiquetas `P0` / `P1` / `P2` en GitHub.
