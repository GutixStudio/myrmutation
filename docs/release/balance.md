# Hoja de balance · release

Valores del inspector de la escena `Game.unity` y de los assets (`Data/`) después de D12 (12/12/2026). Los que cambia D12 van marcados con **(D12)** y salen en la sección 14. Cada tabla dice dónde se cambia cada valor. Si cambias uno, apúntalo aquí con la fecha y el motivo (sección final) para que la hoja no se quede vieja.

## 1. Duración de la partida

| | Valor |
|---|---|
| GDD | 30–45 min para la release |
| D12 (pendiente de confirmar en el triaje) | **20–25 min**: en web y móvil se juega en sesiones cortas y no hay guardado a mitad de partida |
| Antes de D12 | 4 estaciones × 5 días × 20 s = **400 s ≈ 6 min 40 s** |
| Ahora | `GameManager.secondsPerDay` **20 → 60** s: 20 días × 60 s = **20 min** a x1 (≈ 10 min a x2, ≈ 7 min a x3) |

Por qué alargar el día y no añadir días: los sistemas que cuentan días (invasiones días 4–15, aviso de invierno a 2 días, mantenimiento por día) siguen igual. Lo que cambia es que la partida dura el triple de segundos con la misma comida inicial: con solo este cambio las colonias se morían de hambre en verano (partidas 1–3, sección 13), así que D12 también da más comida (secciones 3, 6, 7 y 10).

## 2. Calendario · `GameManager` (Game.unity)

| Campo | Valor | Notas |
|---|---|---|
| `secondsPerDay` | **60 (D12)** | antes 20 |
| `daysPerSeason` | 5 | primavera 1–5, verano 6–10, otoño 11–15, invierno 16–20 |
| `finalSeason` | Invierno | al terminar el invierno se gana |
| Velocidades | x1, x2, x3 | |

## 3. Recursos iniciales · `ResourceManager` (Game.unity)

| Recurso | Inicial |
|---|---|
| Comida | **80 (D12)** · antes 50 |
| Hojas | **40 (D12)** · antes 20 |
| Hongo | 0 |
| Biomasa | 0 |

## 4. Consumo

### Hambre · `AntNeeds` (prefab `Ant`) × casta

| Campo | Valor |
|---|---|
| `hungerRateScale` | 0,5 (multiplica el `hungerRate` de la casta) |
| `hungryThreshold` | 0,6 (con 60 % de hambre va a comer) |
| `mealRelief` | 1 (una comida la deja saciada) |
| Ración (`AntActuator.defaultRation`) | 1 de comida (Glotona: doble) |
| `eatDuration` | 1,5 s |
| `starvationDelay` | 10 s con el hambre al 100 % y muere |

| Casta | `hungerRate` | Hambre/s real (× 0,5) | Va a comer cada | Comida/min aprox. |
|---|---|---|---|---|
| Menor | 0,015 | 0,0075 | 80 s | 0,75 |
| Media | 0,020 | 0,010 | 60 s | 1,0 |
| Mayor | 0,035 | 0,0175 | 34 s | 1,75 |

### Estaciones · `SeasonRules` (Game.unity)

| Campo | Primavera | Verano | Otoño | Invierno |
|---|---|---|---|---|
| `foodPerAntPerDay` (mantenimiento al pasar el día) | 0 | 0 | 0 | 1 |
| `hungerMultiplier` | ×1 | ×1 | ×1 | ×1,5 |
| Expediciones | sí | sí | sí | no (`expeditionsInWinter` = 0) |

`queenPaysUpkeep` = sí · `starveIfNotEnoughFood` = sí (muere una obrera por cada día que no se puede pagar).

## 5. Energía · `AntNeeds` (prefab `Ant`) × casta

| Campo | Valor |
|---|---|
| `workingEnergyFactor` (trabajar, **excavar** y pelear) | 1 |
| `walkingEnergyFactor` | 0,3 |
| `idleEnergyFactor` (parada o comiendo) | 0,3 |
| `restRecoveryPerSecond` | 0,1 (10 s de 0 a 1) |
| `tiredThreshold` / `restedThreshold` | 0,25 / 0,95 |
| `tirelessThreshold` (gen Incansable) | 0,10 |

| Casta | `energyRate` | Trabajando, de 1 a 0,25 |
|---|---|---|
| Menor | 0,015 | 50 s |
| Media | 0,015 | 50 s |
| Mayor | 0,020 | 37,5 s |

**Decidido (pendiente B6 en `decisiones.md`, 26/10):** excavar gasta energía como trabajar. Ya está así en el código desde B6: `AntNeeds.EnergyDrainFactor` trata `AntAction.Digging` igual que `Working`. Con 20 s por día las cuadrillas no pasaban demasiado tiempo fuera; se vuelve a mirar en las partidas de prueba.

## 6. Producción · `ColonyProduction` (Game.unity)

| Campo | Valor | Qué es |
|---|---|---|
| `fungusCycleSeconds` | 10 | segundos de un ciclo de la Sala de Hongos (obrera con eficiencia 1) |
| `leavesPerCycle` | 2 | hojas que gasta cada ciclo |
| `fungusPerCycle` | **3 (D12)** · antes 2 | hongo que da cada ciclo |
| `storageCycleSeconds` | 5 | segundos de una conversión en la Despensa |
| `fungusPerConversion` | 1 | hongo que gasta |
| `foodPerConversion` | **3 (D12)** · antes 2 | comida que da |
| `growWithoutGarden` | **true (D12)** | si no hay Sala de hongos construida, las hojas se convierten igualmente en hongo |
| `idleGardenPercent` | **25 (D12)** · primero 50 | ritmo sin Sala de hongos, en % de una obrera (3 hojas/min → 4,5 hongo/min) |
| `idleStoragePercent` | 25 % | ritmo de la Despensa sin obreras |
| `convertWithoutStorage` | sí | sin Despensa se convierte igual, al ritmo sin obreras |
| `onlyCountWorkingAnts` | sí | solo cuentan las que están trabajando en la sala |

Por obrera con eficiencia 1: **Sala de Hongos** 12 hojas/min → 18 hongo/min · **Despensa** 12 hongo/min → 36 comida/min (sin obreras, al 25 %: 9 comida/min). Eficiencia = `workRate` × afinidad de la casta (sección 8).

Las hojas solo llegan por expedición, así que marcan el techo: **1 hoja = 4,5 de comida** (antes de D12, 2).

## 7. Cría, reina y biomasa

### `Queen` (Game.unity)

| Campo | Valor |
|---|---|
| `layIntervalSeconds` | **25 (D12)** · antes 15 |
| `eggFoodCost` | 2 |
| `requireBuiltNursery` | sí |
| `stopInWinter` | no |

### `Nursery` (Game.unity)

| Campo | Valor |
|---|---|
| `capacity` | 6 (huevos + larvas + pupas) |
| `eggSeconds` / `larvaSeconds` / `pupaSeconds` | 10 / 10 / 10 |
| `speedBonusPerWorker` | 0,25 (velocidad = 1 + 0,25 × suma de eficiencias de las obreras de la Guardería) |
| `autoFeedAfterSeconds` | 0 (nunca) |
| `biomassSpeedMultiplier` (D11) | ×2 |
| `biomassSecondsPerUnit` (D11) | 5 s de crecimiento por cría = 1 biomasa (12/min por cría, ≈ 3 por hormiga) |

Coste de una hormiga: huevo 2 + alimentar la larva (Menor 3 · Media 6 · Mayor 10) = **5 / 8 / 12 de comida**. Sin obreras ni biomasa tarda 30 s.

## 8. Castas · `Data/Castes/Caste_*.asset`

| | Menor | Media | Mayor |
|---|---|---|---|
| Coste de criar (`foodCostToRaise`) | 3 | 6 | 10 |
| Fuerza (excavar y cazar) | 0,7 | 1 | 2 |
| Velocidad | 1,6 | 1,5 | 1,1 |
| Hambre | 0,015 | 0,020 | 0,035 |
| Energía | 0,015 | 0,015 | 0,020 |
| Carga | 1 | 1,5 | 3 |
| `workRate` | 1 | 1 | 1 |
| Vida | 6 | 10 | 20 |
| Afinidades | Guardería +50 %, Sala de Hongos +50 % | Despensa +25 % | Guardería −50 %, Sala de Hongos −50 % |
| Escala cuerpo / cabeza | 0,85 / 0,9 | 1 / 1 | 1,25 / 1,4 |

## 9. Salas y excavación

### Salas · `Data/Rooms/Room_*.asset`

| Sala | Coste de trabajo (`workCost`) | Obreras | Tamaño (casillas) | Se construye |
|---|---|---|---|---|
| Sala Real | — | 4 | 27 × 15 | no (viene hecha) |
| Despensa | 20 | 4 | 21 × 12 | sí |
| Guardería | 30 | 4 | 21 × 12 | sí |
| Sala de Hongos | 35 | 4 | 21 × 12 | sí |
| Cámara del Festín | 40 | 4 | 21 × 12 | sí |

### Excavación · `DigPlanner` y `NestGrid` (prefab `Nest`)

| Campo | Valor |
|---|---|
| `tunnelChunkCost` | 1,5 (trabajo por bloque de túnel de 3 × 3 casillas) |
| `roomCostIncrease` | +25 % por cada sala que ya hay |
| Estratos | tierra 24 filas ×1 · arcilla 27 filas ×1,33 · roca 27 filas ×2 |
| Rejilla | 182 × 78 casillas de 0,25 u, superficie de 20 filas |
| Obreras por bloque | 2 como mucho |

El trabajo por segundo de una obrera es su fuerza (Mayor 2, Media 1, Menor 0,7).

## 10. Expediciones (D4, D7, D10) · `ExpeditionSystem` (Game.unity)

| Campo | Valor |
|---|---|
| `duration` | 20 s fuera del mapa (más la ida y la vuelta andando) |
| `maxHungerToGo` | 0,85 (con más hambre no puede ir) |
| Hojas | `leavesBase` **9 (D12, antes 6)** × (suma de carga)^`leavesExponent` 0,85 × (1 ± `leavesVariation` 0,15) |
| Presa | 1 − (1 − `preyChancePerStrength` 0,2)^(suma de fuerza), tope `preyChanceCap` 0,8 |
| Más presas | una más cada `strengthPerExtraPrey` 4 de fuerza, hasta `maxPreyPerExpedition` 3 |
| Presas posibles (mismo peso) | Hormiga del desierto (Patas de corredora) · Hormiga cortadora (Mandíbula cortadora) · Hormiga higienista (Higienista) |

| Grupo | Carga | Fuerza | Hojas (media) | Presa |
|---|---|---|---|---|
| 1 Menor | 1 | 0,7 | 9 | 14 % |
| 1 Media | 1,5 | 1 | 13 | 20 % |
| 1 Mayor | 3 | 2 | 23 | 36 % |
| 3 Medias | 4,5 | 3 | 32 | 49 % |
| 2 Mayores + 2 Medias | 9 | 6 | 58 | 74 % (2.ª presa 36 %) |

## 11. Festín y genes

### `FeastSystem` (Game.unity)

| Se devora | Gen | Tara | Nada | Biomasa |
|---|---|---|---|---|
| Hormiga propia con genes | 80 % (copia uno) | 20 % | — | 3 |
| Hormiga propia sin genes | — | 40 % | 60 % | 3 |
| Presa | 70 % (el suyo) | 20 % | 10 % | 5 |

`requireFeastRoom` = sí. Taras: Glotona.

### Genes · `Data/Genes/*.asset`

| Gen | Efecto | Modificadores |
|---|---|---|
| Patas de corredora | +50 % velocidad, se cansa antes | velocidad +50 %, energía +25 % |
| Mandíbula cortadora | +30 % fuerza, carga 1 más | fuerza +30 %, carga +1 |
| Incansable | −50 % cansancio, solo descansa al límite | energía −50 %, umbral 0,10 |
| Abdomen-despensa | −50 % hambre, −30 % velocidad | hambre −50 %, velocidad −30 % |
| Higienista | −70 % de probabilidad de contagio | (comportamiento) |
| Coraza | ×0,5 de daño recibido, −20 % velocidad | daño recibido −50 %, velocidad −20 % |
| Glándula ácida (C14) | escupe una gota de ácido a 2–6 casillas con línea libre: daño ×3 de la fuerza, recarga 5 s, puede fallar | (comportamiento) |
| Aguijón venenoso | veneno: 1 de vida/s durante 5 s | (comportamiento) |
| Antenas-radar | aviso de invasión 10 s antes; acude a defender | (comportamiento) |
| **Tara** Glotona | +100 % hambre, come doble ración | hambre +100 % |
| **Tara** Patas cortas | −40 % velocidad | velocidad −40 % |
| **Tara** Frágil | −50 % de vida máxima | vida −50 % |

## 12. Combate e invasiones (B11, D13)

| Campo | Valor |
|---|---|
| `Brawl.Reach` / `HitInterval` | 0,45 u / 1 golpe por segundo (daño = fuerza) |
| `AntBrain.alertRadius` | 4 u (16 casillas): las defensoras acuden dentro de este radio |
| `AntBrain.fleeThreshold` | 0,3: con menos del 30 % de vida huye |
| Araña (`Spider`) | vida 15 · fuerza 1,5 · velocidad 1,5 · roba 1 de comida cada 3 s · se va con 5 o tras 15 s sin poder robar · contraataca a menos de 1,5 u |
| Tope de Glándula ácida (`AcidQuota`) | 1 hormiga con el gen por cada 15 de la colonia sin contar a la reina, y una más al pasar cada múltiplo: 1 hasta 15 hormigas, 2 de 16 a 30, 3 de 31 a 45… (siempre ≥ 1). Si no cabe otra, el gen no entra (Festín ni herencia al nacer). Las que ya lo tienen lo conservan |
| `InvaderEvent` | 2 invasiones, días 4–15, separadas ≥ 3 días · aviso 10 s (+10 s con Antenas-radar) · 2–3 arañas, una cada 1,5 s · cadáver al Festín a los 2,5 s |

1 Mayor contra 1 araña: la mata en 8 s y acaba con 8 de vida (40 %). Contra 2 arañas a la vez baja del 30 % y huye.

### Mosca parásita (D15)

| Campo | Valor |
|---|---|
| `FlyEvent` · cuándo | 1–2 veces por partida, días 4–15 (nunca en los 3 primeros ni en invierno), separadas ≥ 3 días y a más de 1 día de una invasión de arañas · entra 3–25 s de juego tras empezar el día · espera si hay invasión o una hormiga infectada |
| `FlyEvent` · visita | 3–5 salas al azar (la Guardería siempre) · 3 s posada en cada sala, 4 s en la Guardería · 1–2 huevos falsos |
| `Fly` | vida 6 · no hace daño · velocidad 1,6 (×1,6 al huir) · vuela a 0,12 u del suelo con un vaivén de 0,06 u a 1,4 ciclos/s |
| Matarla | volando solo la daña la Glándula ácida: **2 de daño por gota** sea quien sea quien dispare (`Fly.acidDamage`; a las arañas les sigue haciendo fuerza × 3), así que hacen falta 3 gotas · posada, al tocarla (radio 0,4 u) la atacan las Mayores y las de gen de combate a menos de `alertRadius` · huye por el pozo cuando le queda **menos de 1/3 de vida** (menos de 2 de 6, `Fly.fleeBelowFraction`) sin morir; con más, sigue su recorrido, así que la primera gota «abre» y las demás la rematan al posarse (3 gotas, o un Mayor en 3 s) |
| Huevo falso | ocupa 1 hueco de la Guardería · tarda **el doble** que una cría de verdad en cada fase (`Nursery.fakeGrowthSlowdown` = 2: 20 + 20 + 20 s = 60 s a ×1, en vez de 10 + 10 + 10) · al pasar a larva se lleva `foodCostToRaise` de una casta al azar (Menor 3 · Media 6 · Mayor 10) · al acabar la pupa nace una mosca residente |
| Mosca residente (la que nace) | **se queda en el hormiguero** (`residentsStay`). Ronda: Guardería (se come 2–3 huevos o larvas de verdad, uno cada 2,5 s, y deja 1–2 huevos falsos; estancia = (bocados + huevos + 1) × 2,5 s) → descansa 6 s en 1–2 salas más → otra ronda. Solo se va si la hieren sin matarla |
| Tope de residentes (`maxResidents`) | 3 entre moscas residentes vivas y crías falsas (huevo, larva o pupa): con 3 no pone más. Los huevos de la visitante no cuentan |
| Qué se come | huevos y larvas de hormiga de verdad al azar; no las pupas ni las crías falsas. Se pierde lo invertido |
| Ácida que persigue a la mosca | una vez que la persigue no la suelta aunque se aleje de `alertRadius` (4 u): matarla va por delante de volver a su sala. La suelta si muere, se posa sin marcar o se va |
| Tirar una cría | tocarla (radio 0,2 u) y confirmar · se pierde lo invertido, sea falsa o de verdad |
| Cadáver | a los 2,5 s se lleva al Festín como presa «Mosca» · biomasa 3 (`Prey.biomass`; las demás presas dan 5, `FeastSystem.preyBiomass`) · sin gen |

## 13. Partidas de prueba

Métrica del feedback: **un jugador nuevo que manda la 1.ª expedición antes del día 5 llega al invierno con comida.**

### Modelo de la economía

Antes de jugar se calculó la comida segundo a segundo con un modelo simple (hambre, ración, huevos, larvas alimentadas como Menor, Sala de Hongos, Despensa y expediciones; reina + 4 obreras al empezar). Comida al empezar cada estación:

| Valores | Jugador | Verano (día 6) | Otoño (día 11) | Invierno (día 16) | Resultado |
|---|---|---|---|---|---|
| Antes de D12, días de 60 s | nuevo (1 en Hongos, 1 en Despensa, 2 de expedición desde el día 4) | 16 | 24 | 20 | gana justo |
| Antes de D12, días de 60 s | flojo (expedición cada 2 días) | 33 | 29 | 38 | pierde día 18 |
| Antes de D12, días de 60 s | sin jugar | 13 | — | — | pierde día 10 |
| **D12** | nuevo | 168 | 234 | 268 | gana |
| **D12** | flojo | 170 | 218 | 235 | gana |
| **D12** | todas en salas, ninguna expedición | 166 | 27 | — | pierde día 13 |
| **D12** | sin jugar | 43 | 18 | 0 | pierde día 16 |

Margen grande a propósito: el modelo no cuenta lo que andan las hormigas para comer ni las larvas de Media o Mayor, y en las partidas reales la colonia gastaba bastante más de lo que dice. Sin jugar (o sin mandar expediciones) se sigue perdiendo, que es lo que queremos.

**Resultado:** con los valores de D12 la partida 5, jugada como un jugador nuevo, gana. Se cumple la métrica del feedback.

### Partidas

| # | Fecha | Quién | Valores | Velocidad | Expediciones | Comida verano / otoño / invierno | Resultado | Notas |
|---|---|---|---|---|---|---|---|---|
| 1 | 12/12 | Ignacio (como nuevo) | días de 60 s, resto antes de D12 | x3 | 2 (días 1 y 5) | — | **pierde día 10**: se acaba la comida, mueren de hambre y la reina | quedan 2 hormigas |
| 2 | 12/12 | Ignacio | + comida 80, hojas 40, `leavesBase` 9, `layIntervalSeconds` 25 | x3 | 1 (día 1) | 32 / 11 / — | **pierde día 14** (hambre desde el 13) | sin asignar obreras ni alimentar larvas: no produce nada |
| 3 | 12/12 | Ignacio | igual que la 2 | x3 | 0 | 0 en el día 6 | pierde | todas las obreras en salas y nadie trae hojas: la Sala de Hongos se queda sin hojas en 2 min |
| 4 | 12/12 | Ignacio (como nuevo) | D12 | x3 | 2 hormigas, desde el día 1 | 48 / 21 / 0 (día 15) | **pierde día 16** (hambre desde el 15, quedan 2) | 1 obrera en Guardería y 1 en Despensa, **nadie en Hongos**: las hojas no se convierten en hongo y la Despensa no tiene nada que transformar |
| 5 | 12/12 | Ignacio (como nuevo) | D12 + `idleGardenPercent` 50 | x3 | 2 hormigas, desde el día 1 | no apuntada | **gana** (llega al día 21) | igual que la 4 (1 en Guardería, 1 en Despensa, sin Sala de hongos): las hojas ya se convierten en hongo y la colonia aguanta el invierno |

Cómo leer los datos: la comida al empezar el invierno sale en el registro (aviso *"El invierno llega en 2 días: comida para X días"*, D9) y en el HUD; el resultado, en la pantalla final.

## 14. Cambios de balance

| Fecha | Valor | Antes → después | Motivo |
|---|---|---|---|
| 2026-12-12 | Hoja creada (D12) | — | Primera versión con los valores de `develop` |
| 2026-12-12 | `GameManager.secondsPerDay` | 20 → 60 | Partida de 20 min a x1 (sección 1) |
| 2026-12-12 | `ResourceManager` comida / hojas iniciales | 50 / 20 → 80 / 40 | Con días de 60 s la colonia se moría de hambre en verano |
| 2026-12-12 | `ExpeditionSystem.leavesBase` | 6 → 9 | Las hojas solo llegan por expedición |
| 2026-12-12 | `Queen.layIntervalSeconds` | 15 → 25 | Los huevos (2 de comida cada uno) eran el mayor gasto: 8 → 5 de comida/min |
| 2026-12-12 | `ColonyProduction.fungusPerCycle` / `foodPerConversion` | 2 / 2 → 3 / 3 | 1 hoja da 4,5 de comida en vez de 2: una expedición pequeña ya se nota |
| 2026-12-12 | `ColonyStats.fallbackSecondsPerDay` | 20 → 60 | Igual que el `GameManager` (solo se usa si falta) |
| 2026-12-12 | `ColonyProduction.growWithoutGarden` / `idleGardenPercent` (nuevo) | — → true / 50 % | Partida 4: la colonia empieza sin Sala de hongos y un jugador nuevo no sabe que tiene que construirla; las hojas de las expediciones se amontonaban sin dar comida. Ahora sin Sala se sobrevive justo con expediciones, y construirla da mucho margen |
| 2026-12-13 | `ColonyProduction.idleGardenPercent` | 50 → 25 % | Revisión del equipo: al 50 % construir la Sala de hongos no compensaba. Al 25 % sin Sala se va muy justo y hay que construirla |
| 2026-12-18 | Fila de la Glándula ácida (sección 11) | primer golpe ×3 → gota de ácido, daño ×3 de la fuerza, recarga 5 s | La fila se había quedado en el diseño viejo; C14 la convirtió en un proyectil |
| 2026-12-18 | Mosca parásita (D15, sección 12) | — → valores nuevos | Primera versión: 1–2 por partida, cadáver de 3 de biomasa |
| 2026-12-18 | `Prey.biomass` (nuevo) | — → 0 = la normal (5) | La presa de la mosca da 3 y el Festín daba siempre 5 |
| 2026-12-18 | La mosca nacida de un huevo falso (D15) | sale por el pozo → se queda: come 2–3 crías de verdad por ronda y pone 1–2 huevos falsos (tope 3 entre moscas y falsas) | Decisión del equipo tras probarla: irse no suponía ninguna amenaza continua; así hay que matarla (ácido en vuelo o marcarla posada) o la Guardería se vacía |
| 2026-12-18 | `Fly` vida / daño del ácido a la mosca (D15) | 3 / fuerza × 3 → 6 / 2 fijo | Con 3 de vida y 3 de ácido, la primera gota la mataba siempre y nunca se veía a una mosca herida huyendo |
| 2026-12-18 | `Fly.fleeBelowFraction` (nuevo) | cualquier golpe → menos de 1/3 de vida | Con 6 de vida un golpe flojo la hacía huir al instante y nunca se remataba: ahora la primera gota abre y las demás la rematan |
| 2026-12-18 | `AcidQuota` (nuevo) | sin tope → 1 ácida por cada 15 hormigas (sin reina) | El ácido mata solo a distancia: con la herencia de la reina lo tendrían todas |
| 2026-12-18 | `Nursery.fakeGrowthSlowdown` (nuevo) | huevo falso como una cría (30 s) → ×2 (60 s) | Dar más tiempo a matar a la intrusa antes de que nazca la mosca |

## Genes y taras de C13 (29/12/2026)

| Gen / tara | Valor | Dónde se cambia |
|---|---|---|
| Hibernante | mantenimiento x0,5 en invierno (cada dos ahorran 1); velocidad x0,8 el resto del año | `SeasonRules.CountPayingAnts` · `AntGenome.hibernatorOffSeasonSpeed` |
| Legionaria | `CarryCapacity` +50 %; +0,2 de hambre al volver de expedición | asset del gen · `LegionaryHunger.ExtraHunger` |
| Mandíbula torcida | `CarryCapacity` -50 %, mínimo 1 | asset del gen · `AntGenome` |
| Estéril | la reina no hereda sus genes | `QueenGenome.InheritFrom` |
