# Myrmutation

**Gestión de colonia + roguelite en 2D (vista lateral).** Dirige un hormiguero de *Glotonas*, una especie que evoluciona **comiéndose** a otras criaturas… y a sí misma. Excava salas, cría obreras, cultiva hongos y decide a quién devorar para que tu colonia herede los mejores rasgos antes de que llegue el invierno.

Proyecto de **Gutix (GutixStudio)** para *Juegos para Web y Redes Sociales* · Grado en Diseño y Desarrollo de Videojuegos · URJC · 2025-26.

| | |
|---|---|
| Versión actual | **v0.2.1** (beta) |
| Motor | Unity **6000.0.57f1** LTS · URP 2D · Input System |
| Plataforma | WebGL (Chrome y Firefox · PC, tablet y móvil) |
| Diseño | [GDD](docs/GDD.md) · [IA de las hormigas](docs/IA_Hormigas.md) · [Construcción](docs/beta/diseno-construccion-beta.md) |
| Beta | [Inventario de assets](docs/beta/inventario-assets.md) · [Registro de pruebas e incidencias](docs/beta/registro-pruebas.md) · [Decisiones técnicas](docs/beta/decisiones.md) |
| Enlaces | [docs/enlaces.txt](docs/enlaces.txt) |

## Cómo jugar (beta)
- **Cámara:** arrastrar para moverla · rueda o pellizco para el zoom.
- **Construir:** botón *Construir* → se pausa el tiempo y aparece el plano azul.
  - *Túnel:* arrastrar para dibujarlo (en móvil sale una lupa sobre el dedo).
  - *Salas:* elegir una y colocar el fantasma (verde si cabe, rojo si no, con el motivo).
  - *Borrar:* quita planos; tocar una sala en plano la cancela.
  - ✓ guarda el plano, ✕ lo descarta, ▶ deja correr el tiempo sin salir. Las obreras libres lo excavan solas.
  - En el modo: un dedo o clic izquierdo usa la herramienta; dos dedos, clic derecho o rueda pulsada mueven la cámara.
- **Hormigas:** tocar una para ver su panel → *Asignar a sala*, *Devorar*, *Comer presa*, *Apuntar a expedición*. Botón *Hormigas* (borde izquierdo): lista de todas, con filtro y envío a expedición.
- **Salas:** tocar una sala → panel con obreras, producción y estado, y *Añadir obrera libre*.
- **Guardería:** pestaña inferior → elegir la casta de cada larva (Menor, Media o Mayor).
- **Expedición:** pestaña inferior o lista de hormigas → elegir cuántas y cuáles → *Enviar*. Salen y vuelven por la entrada; más hormigas o más fuertes traen más.
- **Festín:** tocar la Cámara del Festín → elegir presa y quién la devora.
- **Tiempo:** pausa, ×1, ×2 y ×3. Se gana al sobrevivir al invierno; se pierde si muere la reina.

## Abrir el proyecto
1. Instalar **Unity 6000.0.57f1** con *Web Build Support* (misma versión exacta; no actualizar el proyecto).
2. Clonar con Git LFS:
   ```bash
   git clone https://github.com/GutixStudio/myrmutation.git
   cd myrmutation
   git lfs install
   ```
3. Unity Hub → *Add project from disk* → carpeta del repositorio.
4. Abrir `Assets/_Project/Scenes/MainMenu.unity` y pulsar Play.

## Estructura
```
Assets/_Project/
├── Scripts/
│   ├── Core/      Contratos base: EventBus, GameManager, ResourceManager, Ant, Room y datos (ScriptableObjects)
│   ├── Ants/      IA de las hormigas: AntActuator, AntSensor, AntBrain, AntNeeds, selección y panel
│   ├── Building/  Rejilla del hormiguero, dibujo, navegación por rejilla (A*), excavación, salas, modo Construcción y cámara
│   ├── Colony/    Reina y Guardería
│   ├── Economy/   Producción, estadísticas, log de economía y reglas de las estaciones
│   ├── Expedition/Expediciones
│   ├── Genetics/  Genoma, Festín y efectos de mutación
│   └── UI/        Pantallas, HUD, paneles, lista de hormigas y registro de sucesos
├── Data/          Castas, genes y salas (ScriptableObjects)
├── Prefabs/       Hormiga, hormiguero (Nest), salas, expedición, Festín y UI
├── Art/           Ilustraciones y placeholders
├── Shaders/       Plano del modo Construcción
├── Tests/Editor/  Tests EditMode (Test Runner)
└── Scenes/        MainMenu · Game · Credits · GameOver (+ Test/ con las escenas de prueba de cada tarea)
```

## Flujo de trabajo
- Ramas: `main` (entregas, con tag por versión) · `develop` (integración) · `feature/<ID>-<nombre>` (una por tarea).
- Toda la integración en `develop` va por **pull request** revisada.
- Tablero, issues y sprints en GitHub Projects. Comunicación del equipo por Discord.

## Equipo
**Gutix Studio**

- **Ayoze González** ([@lMayol](https://github.com/lMayol)) — Jefe de proyecto y construcción: rejilla del hormiguero, excavación, navegación, salas, modo Construcción, cámara e integración del pixel art.
- **Naroa Jiménez** ([@lanaroua](https://github.com/lanaroua)) — Arte: pixel art de túneles, hormigas, superficie e iconos.
- **Íñigo García** ([@Inigo-GG](https://github.com/Inigo-GG)) — IA de las hormigas: cerebro (FSM), necesidades, hormiga por capas, combate, selección y registro de eventos.
- **Alonso Cancela** ([@Rojonso05](https://github.com/Rojonso05)) — Genética: genoma, herencia, Festín, mutaciones, genes visibles y Mirmecodex.
- **Ignacio Perea** ([@Althax](https://github.com/Althax)) — Economía y colonia: producción, reina y cría, castas, Despensa, expediciones, estadísticas e invasión de arañas.
- **Nicolás Rosón** ([@nrosm](https://github.com/nrosm)) — Interfaz y comportamiento: acción de excavar, iconos de estado de hormigas y salas, panel de sala y HUD.
