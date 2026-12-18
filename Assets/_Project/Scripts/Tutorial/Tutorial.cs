using System.Collections.Generic;
using Myrmutation.Building;
using Myrmutation.Colony;
using Myrmutation.Core;
using Myrmutation.Economy;
using Myrmutation.Expedition;
using Myrmutation.Genetics;
using UnityEngine;
using UnityEngine.UI;
using Myrmutation.Localization;

namespace Myrmutation.Onboarding
{
    /// <summary>
    /// E22 · Tutorial con la Dra. Coleóptera.
    ///
    /// Primera partida: siete pasos cortos (qué hace cada sala, colocar una sala, conectarla con un túnel, elegir casta,
    /// mandar una expedición, el Festín y el invierno). Cada uno es un capítulo con varios pasitos: la doctora dice qué hacer, una flecha señala dónde y el
    /// paso avanza SOLO cuando el jugador hace la acción (nunca hay "Siguiente"). Si el jugador ya lo ha hecho por su cuenta,
    /// el capítulo se da por hecho sin enseñarlo; si todavía no se puede (no hay larva, no hay presa…), espera su turno.
    /// Siempre se puede "Saltar paso" o "Saltar tutorial".
    ///
    /// Partidas posteriores: consejos sueltos, una sola vez en la vida cada uno, cuando pasa algo por primera vez
    /// (comida baja, primera larva, primera presa, otoño, invierno, primera muerte, primera mutación).
    ///
    /// Se guarda si el tutorial se terminó o se saltó (TutorialProgress, PlayerPrefs). Si se deja a medias, la partida
    /// siguiente lo vuelve a empezar desde el principio (la escena también empieza de cero). "Repetir tutorial" en el menú
    /// principal lo borra y empieza una partida nueva. Lo crea TutorialBootstrap al cargar la escena Game: no hay que poner nada en la escena.
    /// Los textos están en TutorialTexts (con claves, para la tabla de localización E23).
    ///
    /// No pausa la partida (el modo Construcción ya lo hace solo) y todo va en tiempo sin escala.
    /// </summary>
    public class Tutorial : MonoBehaviour
    {
        public static Tutorial Instance { get; private set; }

        // Ids de los capítulos (se guardan en TutorialProgress.chapters: no cambiarlos).
        public const string ChRooms = "rooms";
        public const string ChRoom = "room";
        public const string ChDig = "dig";
        public const string ChCaste = "caste";
        public const string ChExpedition = "expedition";
        public const string ChFeast = "feast";
        public const string ChWinter = "winter";

        [Header("Ritmo (segundos de tiempo real)")]
        [Tooltip("Espera al empezar la partida antes de que salga la doctora")]
        [SerializeField] private float startDelay = 1.5f;
        [Tooltip("Cuánto se queda el comentario de la doctora al terminar un paso")]
        [SerializeField] private float praiseSeconds = 4.5f;
        [Tooltip("Cuánto se queda el mensaje final del invierno")]
        [SerializeField] private float finaleSeconds = 11f;

        [Header("Consejos sueltos")]
        [Tooltip("Mínimo de segundos entre dos consejos")]
        [SerializeField] private float hintCooldown = 25f;
        [Tooltip("Un consejo se queda como mínimo estos segundos")]
        [SerializeField] private float hintMinSeconds = 6f;
        [Tooltip("...más esto por cada letra del texto")]
        [SerializeField] private float hintSecondsPerLetter = 0.06f;
        [Tooltip("Con esta comida o menos (y bajando) sale el consejo de comida baja")]
        [SerializeField] private int foodLowAmount = 8;

        private enum Phase { Waiting, Idle, Guide, Praise, Finished }

        private Phase phase = Phase.Waiting;
        private TutorialUI ui;
        private TutorialProgress progress;
        private readonly List<TutorialChapter> chapters = new List<TutorialChapter>();
        private readonly List<string> chapterIds = new List<string>();
        private TutorialChapter active;
        private int stageIndex;
        private float phaseUntil;      // fin de la espera inicial o del comentario
        private float nextPickAt;      // no mirar qué capítulo toca más de 4 veces por segundo
        private float stageShownAt;
        private bool missedWarned;

        // Consejos sueltos
        private readonly TutorialHintQueue hintQueue = new TutorialHintQueue();
        private TutorialHint hintFood, hintLarva, hintPrey, hintAutumn, hintWinter, hintDeath, hintMutation;
        private TutorialHint shownHint;
        private float hintUntil, nextHintAt, nextPollAt;

        // Lo que se ha visto hacer al jugador en esta partida
        private bool tunnelPaintedNow, roomPlannedNow;   // en el modo Construcción abierto ahora
        private bool tunnelCommitted, roomCommitted;     // confirmado con Aceptar
        private bool expSent, feastSeen, casteFed;
        private bool wasBuildOpen;
        private float reachCheckedAt = -1f;
        private bool reachValue;
        private int chunksAtOpen, roomsAtOpen;
        private float nextNurseryCheck;

        // Cosas de la escena que se buscan una vez
        private BuildModeController build;
        private float buildLookupAt;
        private FeastMenuUI feastMenu;
        private float feastMenuLookupAt;

        /// <summary>La doctora está guiando un paso ahora mismo.</summary>
        public bool IsGuiding => phase == Phase.Guide;

        // ================= CICLO =================

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (ui != null) Destroy(ui.gameObject);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<BuildPlanned>(OnBuildPlanned);
            EventBus.Subscribe<ExpeditionSent>(OnExpeditionSent);
            EventBus.Subscribe<PreyStockChanged>(OnPreyStock);
            EventBus.Subscribe<LogMessage>(OnLog);
            EventBus.Subscribe<AntDied>(OnAntDied);
            EventBus.Subscribe<AntMutated>(OnAntMutated);
            EventBus.Subscribe<SeasonChanged>(OnSeasonChanged);
            EventBus.Subscribe<GameStateChanged>(OnGameState);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<BuildPlanned>(OnBuildPlanned);
            EventBus.Unsubscribe<ExpeditionSent>(OnExpeditionSent);
            EventBus.Unsubscribe<PreyStockChanged>(OnPreyStock);
            EventBus.Unsubscribe<LogMessage>(OnLog);
            EventBus.Unsubscribe<AntDied>(OnAntDied);
            EventBus.Unsubscribe<AntMutated>(OnAntMutated);
            EventBus.Unsubscribe<SeasonChanged>(OnSeasonChanged);
            EventBus.Unsubscribe<GameStateChanged>(OnGameState);
        }

        private void Start()
        {
            if (Instance != this) return;

            progress = TutorialProgress.Current;
            progress.games++;
            TutorialTargets.ClearCache();

            ui = TutorialUI.Create();
            ui.SkipStepClicked += SkipChapter;
            ui.SkipAllClicked += SkipAll;
            ui.TipClicked += DismissTip;

            BuildChapters();
            BuildHints();

            // Partida nueva = escena nueva: si la guía no se terminó ni se saltó, empieza otra vez desde el primer paso.
            progress.BeginRun(chapterIds);
            TutorialProgress.Save();

            phaseUntil = Time.unscaledTime + startDelay;
        }

        private void Update()
        {
            if (Instance != this || ui == null || phase == Phase.Finished) return;
            float now = Time.unscaledTime;

            var gm = GameManager.Instance;
            if (gm != null && (gm.State == GameState.Victory || gm.State == GameState.GameOver)) { Finish(); return; }

            ObserveBuildMode();
            ObserveNursery(now);

            switch (phase)
            {
                case Phase.Waiting:
                    if (now >= phaseUntil) phase = Phase.Idle;
                    break;
                case Phase.Idle:
                    TickIdle(now);
                    break;
                case Phase.Guide:
                    TickGuide(now);
                    break;
                case Phase.Praise:
                    if (now >= phaseUntil)
                    {
                        ui.Hide();
                        phase = Phase.Idle;
                        nextPickAt = now + 0.5f;
                    }
                    break;
            }
        }

        // ================= LA GUÍA =================

        private bool GuideOver => progress == null || progress.skipped;

        private void TickIdle(float now)
        {
            if (!GuideOver && now >= nextPickAt)
            {
                nextPickAt = now + 0.25f;
                var next = TutorialFlow.PickNext(chapters, id => progress.IsChapterDone(id), MarkDone);
                if (next != null) { StartChapter(next); return; }
            }
            TickHints(now);
        }

        private void StartChapter(TutorialChapter chapter)
        {
            shownHint = null;   // si había un consejo en pantalla, la guía manda
            active = chapter;
            stageIndex = TutorialFlow.FirstPending(chapter.Stages, 0);
            if (stageIndex >= chapter.Stages.Count)
            {
                // Ya estaba todo hecho: se da por hecho sin enseñarlo.
                MarkDone(chapter);
                active = null;
                ui.Hide();
                return;
            }
            phase = Phase.Guide;
            ShowStage();
        }

        private void ShowStage()
        {
            var stage = active.Stages[stageIndex];
            stageShownAt = Time.unscaledTime;
            missedWarned = false;
            ui.ShowGuide(TutorialTexts.Get(stage.Key), stage.Target != null ? stage.Target() : default);
        }

        private void TickGuide(float now)
        {
            if (active == null || stageIndex < 0 || stageIndex >= active.Stages.Count) { LeaveChapter(); return; }
            var stage = active.Stages[stageIndex];

            // Un capítulo que depende de algo (una presa, el invierno…) se deja si eso desaparece.
            if (active.DropIfNotReady && !active.IsReady()) { LeaveChapter(); return; }

            if (stage.Abort != null && stage.Abort())
            {
                stageIndex = TutorialFlow.FirstPending(active.Stages, 0);
                if (stageIndex >= active.Stages.Count) CompleteChapter(now);
                else ShowStage();
                return;
            }

            if (stage.Done != null && stage.Done())
            {
                stageIndex = TutorialFlow.FirstPending(active.Stages, stageIndex + 1);
                if (stageIndex >= active.Stages.Count) CompleteChapter(now);
                else ShowStage();
                return;
            }

            TutorialTarget spot = stage.Target != null ? stage.Target() : default;
            ui.SetTarget(spot);
            if (stage.Target != null && !spot.Valid && !missedWarned && now - stageShownAt > 3f)
            {
                // Lleva 3 s sin encontrar a qué apuntar: puede que hayan renombrado algún objeto.
                missedWarned = true;
                Debug.Log($"[Tutorial] El paso '{stage.Key}' no encuentra su objetivo en pantalla (sin flecha).");
            }
        }

        private void CompleteChapter(float now)
        {
            var chapter = active;
            active = null;
            MarkDone(chapter);

            if (string.IsNullOrEmpty(chapter.DoneKey))
            {
                ui.Hide();
                phase = Phase.Idle;
                nextPickAt = now + 0.5f;
                return;
            }
            ui.ShowMessage(TutorialTexts.Get(chapter.DoneKey));
            phase = Phase.Praise;
            // Un comentario largo se queda más: lo mismo que un consejo suelto, por letra.
            float readTime = TutorialTexts.VisibleLength(TutorialTexts.Get(chapter.DoneKey)) * hintSecondsPerLetter;
            phaseUntil = now + Mathf.Max(chapter.Id == ChWinter ? finaleSeconds : praiseSeconds, readTime);
        }

        /// <summary>Se deja el capítulo a medias sin darlo por hecho (volverá a tocar cuando vuelva a estar listo).</summary>
        private void LeaveChapter()
        {
            active = null;
            ui.Hide();
            phase = Phase.Idle;
            nextPickAt = Time.unscaledTime + 1f;
        }

        private void MarkDone(TutorialChapter chapter)
        {
            if (chapter != null && progress.MarkChapter(chapter.Id)) TutorialProgress.Save();
        }

        // ---------- Botones del globo ----------

        /// <summary>"Saltar paso": da por hecho el capítulo actual.</summary>
        private void SkipChapter()
        {
            if (phase != Phase.Guide || active == null) return;
            MarkDone(active);
            LeaveChapter();
        }

        /// <summary>"Saltar tutorial": no vuelve a salir la guía (sí los consejos sueltos). Se recupera con "Repetir tutorial".</summary>
        private void SkipAll()
        {
            progress.skipped = true;
            TutorialProgress.Save();
            LeaveChapter();
        }

        private void Finish()
        {
            phase = Phase.Finished;
            active = null;
            shownHint = null;
            ui.Hide();
        }

        // ================= LO QUE SE VE HACER AL JUGADOR =================

        private BuildModeController Build
        {
            get
            {
                if (build == null && Time.unscaledTime >= buildLookupAt)
                {
                    buildLookupAt = Time.unscaledTime + 1f;
                    build = FindFirstObjectByType<BuildModeController>();
                }
                return build;
            }
        }

        private bool BuildOpen => Build != null && Build.IsOpen;

        private void ObserveBuildMode()
        {
            var b = Build;
            bool open = b != null && b.IsOpen;
            if (open && !wasBuildOpen)
            {
                tunnelPaintedNow = roomPlannedNow = false;
                chunksAtOpen = b.Planner != null ? b.Planner.PlannedChunks : 0;
                roomsAtOpen = b.Planner != null ? b.Planner.RoomCount : 0;
            }
            else if (!open && wasBuildOpen)
            {
                // Al salir con Aceptar los planos se quedan (más bloques o salas en plano que al entrar);
                // con Cancelar vuelven a como estaban.
                int chunks = b != null && b.Planner != null ? b.Planner.PlannedChunks : 0;
                int rooms = b != null && b.Planner != null ? b.Planner.RoomCount : 0;
                if (tunnelPaintedNow && chunks > chunksAtOpen) tunnelCommitted = true;
                if (roomPlannedNow && rooms > roomsAtOpen) roomCommitted = true;
                tunnelPaintedNow = roomPlannedNow = false;
            }
            wasBuildOpen = open;
        }

        // B12: elegir casta encarga un huevo a la reina. Ya ha elegido si la reina ha recibido algún encargo.
        private void ObserveNursery(float now)
        {
            if (now < nextNurseryCheck) return;
            nextNurseryCheck = now + 0.25f;
            var queen = Queen.Current;
            if (queen != null && queen.OrdersPlaced > 0) casteFed = true;
        }

        // B12: la Guardería está vacía (sin crías ni huevos encargados o de camino) y la reina puede poner uno.
        private static bool LarvaWaiting()
        {
            var nursery = Nursery.Instance;
            var queen = Queen.Current;
            if (nursery == null || queen == null || nursery.AllBrood.Count + nursery.Incoming > 0) return false;
            foreach (var caste in nursery.Castes)
                if (queen.CanOrder(caste)) return true;
            return false;
        }

        // Los botones de un panel solo están activos con el panel abierto: así no depende de cómo se llame el panel.
        private static bool NurseryOpen => TutorialTargets.Find<Button>("MinorButton") != null;
        private static bool ExpeditionOpen => TutorialTargets.Find<Button>("SendButton") != null;
        private static bool FoodDetailOpen => TutorialTargets.Find<RectTransform>("HudDetail") != null;

        private bool FeastMenuOpen
        {
            get
            {
                if (feastMenu == null && Time.unscaledTime >= feastMenuLookupAt)
                {
                    feastMenuLookupAt = Time.unscaledTime + 1f;
                    feastMenu = FindFirstObjectByType<FeastMenuUI>();
                }
                return feastMenu != null && feastMenu.IsOpen;
            }
        }

        private void OnBuildPlanned(BuildPlanned e)
        {
            if (e.Room == null) tunnelPaintedNow = true;   // Room = null para túneles
            else roomPlannedNow = true;
        }

        private void OnExpeditionSent(ExpeditionSent e) => expSent = true;

        // Cada Festín cuenta su resultado en el registro con la categoría Mutación; devorar a una hormiga la mata de Comida.
        private void OnLog(LogMessage e)
        {
            if (e.Category == LogCategory.Mutacion) feastSeen = true;
        }

        private void OnAntDied(AntDied e)
        {
            if (e.Cause == DeathCause.Eaten) feastSeen = true;
            else EnqueueHint(hintDeath);
        }

        private void OnAntMutated(AntMutated e) => EnqueueHint(hintMutation);

        private void OnPreyStock(PreyStockChanged e)
        {
            if (e.Count > 0) EnqueueHint(hintPrey);
        }

        private void OnSeasonChanged(SeasonChanged e)
        {
            if (e.Season == Season.Autumn) EnqueueHint(hintAutumn);
            else if (e.Season == Season.Winter) EnqueueHint(hintWinter);
        }

        private void OnGameState(GameStateChanged e)
        {
            if (e.State == GameState.Victory || e.State == GameState.GameOver) Finish();
        }

        // ================= LOS CAPÍTULOS =================

        // Un botón del HUD por su nombre de objeto. Sin flecha (nunca error) si no existe.
        private System.Func<TutorialTarget> Btn(string objectName) => () =>
        {
            var button = TutorialTargets.Find<Button>(objectName);
            if (button == null && Time.unscaledTime - stageShownAt > 3f) TutorialTargets.WarnMissing(objectName);
            return TutorialTargets.Of(button);
        };

        private System.Func<TutorialTarget> RoomPickTarget() => () =>
        {
            var b = Build;
            if (b == null || !b.IsOpen) return default;
            if (b.Tool != BuildTool.Room) return TutorialTargets.Of(TutorialTargets.Find<Button>("RoomButton"));
            if (b.SelectedRoom != null) return default;
            return TutorialTargets.Of(TutorialTargets.FindCard("RoomCard", RoomType.Feast.LocName()));
        };

        private System.Func<TutorialTarget> GhostConfirmTarget() => () =>
        {
            var b = Build;
            if (b == null || !b.IsOpen || !b.HasPendingRoom) return default;
            return TutorialTargets.Of(TutorialTargets.Find<Button>("GhostConfirmButton"));
        };

        // Hacia dónde hay que cavar: la última sala que se ha puesto en plano; si no hay, la sala del Festín ya hecha o la Real.
        private TutorialTarget NewRoomTarget()
        {
            var b = Build;
            var planner = b != null ? b.Planner : null;
            var grid = NestGrid.Instance;
            if (planner != null && grid != null && planner.RoomCount > 0)
            {
                planner.GetRoom(planner.RoomCount - 1, out _, out RectInt rect);
                var centre = new Vector2Int(rect.x + rect.width / 2, rect.y + rect.height / 2);
                return TutorialTargets.AtWorld(grid.CellToWorld(centre), 110f);
            }
            var built = Room.FindBuilt(RoomType.Feast);
            return TutorialTargets.AtRoom(built != null ? built : Room.FindBuilt(RoomType.Royal));
        }

        // ¿Llega un túnel (en plano o ya cavado) desde el nido hasta la entrada de la última sala puesta en plano?
        // Las salas sin túnel no tienen acceso (RoomDigState.NoAccess): el túnel tiene que tocar una de sus dos zonas de
        // entrada (la casilla de 3×3 a cada lado de la huella) y estar unido al nido por casillas abiertas o en plano.
        // Sin ninguna sala en plano no hay a dónde llegar: vale con haber trazado un túnel. Se mira como mucho 3 veces por segundo.
        private bool RoomReached()
        {
            float now = Time.unscaledTime;
            if (now - reachCheckedAt < 0.33f) return reachValue;
            reachCheckedAt = now;
            reachValue = ComputeRoomReached();
            return reachValue;
        }

        private bool ComputeRoomReached()
        {
            var b = Build;
            var planner = b != null ? b.Planner : null;
            var grid = NestGrid.Instance;
            if (planner == null || grid == null) return false;
            int count = planner.RoomCount;
            if (count == 0) return tunnelCommitted || tunnelPaintedNow;

            var footprints = new RectInt[count];
            for (int i = 0; i < count; i++) planner.GetRoom(i, out _, out footprints[i]);
            RectInt last = footprints[count - 1];
            int door = NestGrid.DoorSize;
            var targets = new[]
            {
                new RectInt(last.xMin - door, last.yMin, door, door),   // zona de entrada a la izquierda
                new RectInt(last.xMax, last.yMin, door, door),          // y a la derecha (mismas medidas que DigPlanner)
            };

            var seeds = new List<Vector2Int>();
            foreach (var room in Room.All)
                if (room != null && room.IsBuilt) seeds.Add(grid.WorldToCell(room.WorkPosition));

            bool Passable(Vector2Int c)
            {
                if (NestGrid.IsOpen(grid.Get(c))) return true;
                if (!planner.IsPlanned(c)) return false;
                foreach (var f in footprints) if (f.Contains(c)) return false;   // la huella en plano de una sala no es camino
                return true;
            }

            return TutorialReach.Reaches(grid.Width, grid.Height, seeds, Passable, targets);
        }

        /// <summary>Túnel aceptado que une el nido con la sala nueva.</summary>
        private bool TunnelJoined() => tunnelCommitted && RoomReached();

        // Qué sala enseña el panel de sala ahora mismo (al tocarla en el mapa).
        private static bool PanelShows(RoomType type)
        {
            var panel = Myrmutation.UI.RoomPanelUI.Instance;
            var room = panel != null ? panel.Current : null;
            return room != null && room.Data != null && room.Data.type == type;
        }

        // Paso "toca esta sala": hecho al abrirse su panel (o si la sala no existe, para no atascar el capítulo).
        private static System.Func<bool> RoomSeen(RoomType type) => () => Room.FindBuilt(type) == null || PanelShows(type);

        private static System.Func<TutorialTarget> RoomAt(RoomType type) => () => TutorialTargets.AtRoom(Room.FindBuilt(type));

        private static TutorialTarget CasteButtons() =>
            TutorialTargets.Union(TutorialTargets.Find<Button>("MinorButton"),
                                  TutorialTargets.Find<Button>("MediaButton"),
                                  TutorialTargets.Find<Button>("MajorButton"));

        private static TutorialTarget FoodTarget()
        {
            Component food = TutorialTargets.Find<Button>("FoodText");
            if (food == null) food = TutorialTargets.Find<TMPro.TMP_Text>("FoodText");
            return TutorialTargets.Of(food);
        }

        private bool AllOthersDone(string exceptId)
        {
            foreach (var id in chapterIds)
                if (id != exceptId && !progress.IsChapterDone(id)) return false;
            return true;
        }

        private void BuildChapters()
        {
            chapters.Clear();
            chapterIds.Clear();

            // 0 · Qué hace cada sala: tocar la Sala Real, la Guardería y la Despensa (salen en el panel de sala).
            chapters.Add(new TutorialChapter(ChRooms, TutorialTexts.Keys.RoomsDone)
                .Add(new TutorialStage(TutorialTexts.Keys.RoomsRoyal, done: RoomSeen(RoomType.Royal), target: RoomAt(RoomType.Royal)))
                .Add(new TutorialStage(TutorialTexts.Keys.RoomsNursery, done: RoomSeen(RoomType.Nursery), target: RoomAt(RoomType.Nursery)))
                .Add(new TutorialStage(TutorialTexts.Keys.RoomsStorage, done: RoomSeen(RoomType.Storage), target: RoomAt(RoomType.Storage))));

            // 1 · Colocar una sala (en tierra firme, lejos de los túneles): Construir → Salas → elegir → colocar → Aceptar.
            chapters.Add(new TutorialChapter(ChRoom, TutorialTexts.Keys.RoomDone,
                    ready: () => progress.IsChapterDone(ChRooms), satisfied: () => roomCommitted)
                .Add(new TutorialStage(TutorialTexts.Keys.RoomOpen,
                    done: () => BuildOpen || roomCommitted,
                    target: Btn("BuildButton")))
                .Add(new TutorialStage(TutorialTexts.Keys.RoomPick,
                    done: () => (Build != null && Build.SelectedRoom != null) || roomPlannedNow || roomCommitted,
                    target: RoomPickTarget(),
                    abort: () => !BuildOpen && !roomCommitted))
                .Add(new TutorialStage(TutorialTexts.Keys.RoomPlace,
                    done: () => roomPlannedNow || roomCommitted,
                    target: GhostConfirmTarget(),
                    abort: () => (!BuildOpen && !roomCommitted) || (BuildOpen && Build.SelectedRoom == null && !roomPlannedNow)))
                .Add(new TutorialStage(TutorialTexts.Keys.RoomConfirm,
                    done: () => roomCommitted,
                    target: Btn("ConfirmButton"),
                    abort: () => !BuildOpen && !roomCommitted)));

            // 2 · Conectarla con un túnel: Construir → pintar → que llegue a la entrada de la sala y al nido → Aceptar.
            // Un túnel cualquiera no vale: tiene que unir el nido con la sala.
            chapters.Add(new TutorialChapter(ChDig, TutorialTexts.Keys.DigDone,
                    ready: () => progress.IsChapterDone(ChRoom), satisfied: TunnelJoined)
                .Add(new TutorialStage(TutorialTexts.Keys.DigOpen,
                    done: () => BuildOpen || TunnelJoined(),
                    target: Btn("BuildButton")))
                .Add(new TutorialStage(TutorialTexts.Keys.DigPaint,
                    done: () => tunnelPaintedNow || TunnelJoined(),
                    target: NewRoomTarget,
                    abort: () => !BuildOpen && !TunnelJoined()))
                .Add(new TutorialStage(TutorialTexts.Keys.DigReach,
                    done: () => RoomReached(),
                    target: NewRoomTarget,
                    abort: () => !BuildOpen && !TunnelJoined()))
                .Add(new TutorialStage(TutorialTexts.Keys.DigConfirm,
                    done: TunnelJoined,
                    target: Btn("ConfirmButton"),
                    abort: () => (!BuildOpen && !TunnelJoined()) || (BuildOpen && !RoomReached()))));

            // 3 · Elegir casta (B12: encargar un huevo a la reina): hace falta que la Guardería esté vacía y se pueda.
            chapters.Add(new TutorialChapter(ChCaste, TutorialTexts.Keys.CasteDone,
                    ready: LarvaWaiting, satisfied: () => casteFed)
                .Add(new TutorialStage(TutorialTexts.Keys.CasteTab,
                    done: () => NurseryOpen || casteFed,
                    target: Btn("NurseryTab")))
                .Add(new TutorialStage(TutorialTexts.Keys.CastePick,
                    done: () => casteFed,
                    target: CasteButtons,
                    abort: () => !NurseryOpen && !casteFed)));

            // 4 · Mandar una expedición (no se puede en invierno ni con una fuera).
            chapters.Add(new TutorialChapter(ChExpedition, TutorialTexts.Keys.ExpDone,
                    ready: () => SeasonRules.ExpeditionsAllowed && ExpeditionSystem.Instance != null && !ExpeditionSystem.Instance.IsAway,
                    satisfied: () => expSent, dropIfNotReady: true)
                .Add(new TutorialStage(TutorialTexts.Keys.ExpTab,
                    done: () => ExpeditionOpen || expSent,
                    target: Btn("ExpeditionTab")))
                .Add(new TutorialStage(TutorialTexts.Keys.ExpSend,
                    done: () => expSent,
                    target: Btn("SendButton"),
                    abort: () => !ExpeditionOpen && !expSent)));

            // 5 · El Festín: con una presa guardada y la Cámara del Festín construida, tocar la cámara y elegir.
            chapters.Add(new TutorialChapter(ChFeast, TutorialTexts.Keys.FeastDone,
                    ready: () => FeastSystem.Instance != null && FeastSystem.Instance.FeastAvailable
                                 && Room.FindBuilt(RoomType.Feast) != null
                                 && ExpeditionSystem.Instance != null && ExpeditionSystem.Instance.HasPrey,
                    satisfied: () => feastSeen, dropIfNotReady: true)
                .Add(new TutorialStage(TutorialTexts.Keys.FeastRoom,
                    done: () => FeastMenuOpen || feastSeen,
                    target: () => TutorialTargets.AtRoom(Room.FindBuilt(RoomType.Feast))))
                .Add(new TutorialStage(TutorialTexts.Keys.FeastMenu,
                    done: () => feastSeen,
                    abort: () => !FeastMenuOpen && !feastSeen)));

            // 6 · El invierno: la previsión de arriba. Sale en otoño o cuando ya no queda otra cosa que enseñar.
            chapters.Add(new TutorialChapter(ChWinter, TutorialTexts.Keys.WinterEnd,
                    ready: () => (GameManager.Instance != null && GameManager.Instance.CurrentSeason >= Season.Autumn) || AllOthersDone(ChWinter))
                .Add(new TutorialStage(TutorialTexts.Keys.WinterLook,
                    done: () => FoodDetailOpen,
                    target: FoodTarget)));

            foreach (var c in chapters) chapterIds.Add(c.Id);
        }

        // ================= CONSEJOS SUELTOS =================

        private bool HintsEnabled => progress != null && progress.HintsEnabled(chapterIds);

        private static int FoodAmount() =>
            ResourceManager.Instance != null ? ResourceManager.Instance.Get(ResourceType.Food) : int.MaxValue;

        private static bool InSeason(Season season) =>
            GameManager.Instance != null && GameManager.Instance.CurrentSeason == season;

        private void BuildHints()
        {
            hintFood = new TutorialHint(TutorialHint.FoodLow, TutorialTexts.Keys.HintFoodLow, 8, () => FoodAmount() <= foodLowAmount + 4);
            hintLarva = new TutorialHint(TutorialHint.Larva, TutorialTexts.Keys.HintLarva, 6, LarvaWaiting);
            hintPrey = new TutorialHint(TutorialHint.Prey, TutorialTexts.Keys.HintPrey, 6,
                () => ExpeditionSystem.Instance != null && ExpeditionSystem.Instance.HasPrey);
            hintAutumn = new TutorialHint(TutorialHint.Autumn, TutorialTexts.Keys.HintAutumn, 9, () => InSeason(Season.Autumn));
            hintWinter = new TutorialHint(TutorialHint.Winter, TutorialTexts.Keys.HintWinter, 10, () => InSeason(Season.Winter));
            hintDeath = new TutorialHint(TutorialHint.Death, TutorialTexts.Keys.HintDeath, 5);
            hintMutation = new TutorialHint(TutorialHint.Mutation, TutorialTexts.Keys.HintMutation, 4);
        }

        private void EnqueueHint(TutorialHint hint)
        {
            if (hint == null || !HintsEnabled) return;
            hintQueue.Enqueue(hint, progress);
        }

        private void TickHints(float now)
        {
            if (now >= nextPollAt)
            {
                nextPollAt = now + 1f;
                if (HintsEnabled)
                {
                    if (FoodAmount() <= foodLowAmount) EnqueueHint(hintFood);
                    if (LarvaWaiting()) EnqueueHint(hintLarva);
                    if (ExpeditionSystem.Instance != null && ExpeditionSystem.Instance.HasPrey) EnqueueHint(hintPrey);
                }
            }

            if (shownHint != null)
            {
                if (now >= hintUntil || BuildOpen) HideTip(now);
                return;
            }

            if (!HintsEnabled || hintQueue.Count == 0 || now < nextHintAt || BuildOpen) return;
            var hint = hintQueue.Dequeue();
            if (hint == null) return;

            shownHint = hint;
            if (progress.MarkHint(hint.Id)) TutorialProgress.Save();
            string text = TutorialTexts.Get(hint.Key);
            ui.ShowTip(text);
            hintUntil = now + Mathf.Max(hintMinSeconds, TutorialTexts.VisibleLength(text) * hintSecondsPerLetter);
        }

        private void HideTip(float now)
        {
            shownHint = null;
            ui.Hide();
            nextHintAt = now + hintCooldown;
        }

        private void DismissTip()
        {
            if (shownHint != null) HideTip(Time.unscaledTime);
        }
    }
}
