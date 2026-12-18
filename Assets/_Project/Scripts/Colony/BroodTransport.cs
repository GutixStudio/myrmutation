using System.Collections.Generic;
using Myrmutation.Ants;
using Myrmutation.Core;
using Myrmutation.Core.Data;
using Myrmutation.Localization;
using UnityEngine;
using UnityEngine.Rendering;

namespace Myrmutation.Colony
{
    /// <summary>
    /// B12 · Crías físicas: el huevo que pone la reina en la Sala Real lo lleva una obrera a la Guardería, y allí se ven
    /// las crías (huevo, larva y pupa) en el suelo.
    ///
    /// - Queen.Lay → Lay(casta, posición): el huevo aparece junto a la reina, del tamaño de su casta.
    /// - Quién lo lleva (cada searchInterval s): una obrera asignada a la Guardería (a su paso) o, si no hay, una obrera
    ///   libre, sin sala (más despacio: freeCarrierSpeed). Solo si está tranquila: viva, no es la reina, su cerebro en
    ///   Rutina, Ociosa o Excavando (no comiendo, descansando, peleando ni huyendo), sin hambre ni cansancio y sin otro
    ///   sistema al mando (expedición, Festín, infección: cerebro suspendido). Entre las válidas, la más cercana.
    /// - Para llevarlo le suspende el cerebro (IAntBrain.Suspend) y la mueve con su AntActuator: primero al huevo, lo
    ///   coge (va encima de ella, como la hoja de las expediciones) y luego a la Guardería. Al dejarlo, la Guardería lo
    ///   recibe con su casta (Nursery.AddEgg) y la obrera vuelve a lo suyo (Resume).
    /// - Si muere por el camino, el huevo se cae donde estaba y otra lo recoge. Si otro sistema se la lleva (la manda a otro
    ///   sitio o le reanuda el cerebro), el huevo se queda en el suelo y no se le toca el cerebro.
    /// - Nunca se bloquea: si en maxWaitSeconds nadie ha podido llevarlo (no hay obreras), pasa solo a la Guardería.
    ///
    /// Nursery la añade a su objeto si falta (no hay que tocar la escena). Los tiempos van en Tick(dt) para los tests.
    /// </summary>
    [DisallowMultipleComponent]
    public class BroodTransport : MonoBehaviour
    {
        public static BroodTransport Instance { get; private set; }

        public enum EggPhase { Waiting, Fetching, Carrying }

        /// <summary>Un huevo fuera de la Guardería: en el suelo o a cuestas de una obrera.</summary>
        public class Egg
        {
            public int Id;
            public CasteData Caste;
            public GameObject View;
            public EggPhase Phase;
            public Ant Carrier;
            public float SpeedScale = 1f;
            public Vector3 Target;           // destino que se le dio al actuador (para notar si otro la manda a otro sitio)
            public Vector3 LastCarrierPos;   // si la obrera muere, el huevo cae aquí
            public float Waited;             // segundos esperando a que alguien lo lleve
            public Vector3 Position => View != null ? View.transform.position : LastCarrierPos;
        }

        [Header("Quién lo lleva")]
        [Tooltip("Velocidad de una obrera libre (sin sala) llevando el huevo, × la suya. Las de la Guardería van a ×1")]
        [SerializeField] private float freeCarrierSpeed = 0.6f;
        [Tooltip("Segundos entre intentos de buscar quién lo lleve")]
        [SerializeField] private float searchInterval = 0.5f;
        [Tooltip("Si en este tiempo nadie ha podido llevarlo (no hay obreras), pasa solo a la Guardería: la cría nunca se bloquea")]
        [SerializeField] private float maxWaitSeconds = 90f;
        [Tooltip("Distancia (u) a la que cuenta que ha llegado al huevo o a la Guardería")]
        [SerializeField] private float arriveDistance = 0.35f;
        [Tooltip("Segundos sin volver a probar con una obrera que no encontró camino")]
        [SerializeField] private float noPathCooldown = 5f;

        [Header("Dibujo (placeholders hasta F22)")]
        [Tooltip("Vacío: dibujo provisional (BroodSprites)")]
        [SerializeField] private Sprite eggSprite;
        [SerializeField] private Sprite larvaSprite;
        [SerializeField] private Sprite pupaSprite;
        [Tooltip("D15 · Huevo, larva y pupa falsos (de la mosca parásita). Vacío: dibujo provisional, más alargado y verdoso")]
        [SerializeField] private Sprite fakeEggSprite;
        [SerializeField] private Sprite fakeLarvaSprite;
        [SerializeField] private Sprite fakePupaSprite;
        [Tooltip("Tamaño de la cría según su casta")]
        [SerializeField] private float minorScale = 1f;
        [SerializeField] private float mediaScale = 1.25f;
        [SerializeField] private float majorScale = 1.5f;
        [Tooltip("Posición del huevo a cuestas respecto a la hormiga, en casillas (como la hoja de las expediciones)")]
        [SerializeField] private Vector2 carryOffsetCells = new Vector2(0f, 0.55f);
        [Tooltip("Separación máxima (u) entre crías en el suelo de la Guardería")]
        [SerializeField] private float broodSpacing = 0.3f;
        [Tooltip("Orden de dibujo de las crías en el suelo (las hormigas van del 10 en adelante: quedan por detrás)")]
        [SerializeField] private int floorSortingOrder = 9;

        [Header("Debug")]
        [SerializeField] private bool logEvents = true;

        private readonly List<Egg> eggs = new List<Egg>();
        private readonly HashSet<Ant> busy = new HashSet<Ant>();
        private readonly Dictionary<Ant, float> noPathUntil = new Dictionary<Ant, float>();
        private readonly Dictionary<Brood, GameObject> views = new Dictionary<Brood, GameObject>();
        private readonly Dictionary<Brood, BroodStage> viewStage = new Dictionary<Brood, BroodStage>();
        private readonly List<Brood> gone = new List<Brood>();
        private float clock;
        private float searchTimer;
        private int nextId = 1;

        /// <summary>Huevos fuera de la Guardería (en el suelo o a cuestas).</summary>
        public IReadOnlyList<Egg> Eggs => eggs;
        public int InTransit => eggs.Count;

        /// <summary>
        /// D15 · Centro del dibujo de una cría de la Guardería (para saber si el jugador la ha tocado). False si no se ve.
        /// </summary>
        public bool TryGetBroodPosition(Brood b, out Vector3 position)
        {
            position = default;
            if (b == null || !views.TryGetValue(b, out var go) || go == null) return false;
            position = go.TryGetComponent<SpriteRenderer>(out var sr) && sr.sprite != null ? sr.bounds.center : go.transform.position;
            return true;
        }

        /// <summary>Algún huevo lleva un rato sin nadie que lo lleve (para avisar en el panel de la Guardería).</summary>
        public bool AnyWaitingForCarrier
        {
            get
            {
                foreach (var e in eggs) if (e.Phase == EggPhase.Waiting && e.Waited >= 3f) return true;
                return false;
            }
        }

        // ================= CICLO =================

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt > 0f) Tick(dt);
        }

        // Después de que las hormigas se muevan: el huevo a cuestas va pegado a la suya.
        private void LateUpdate() => FollowCarriers();

        private void Tick(float dt)
        {
            clock += dt;
            searchTimer -= dt;
            bool search = searchTimer <= 0f;
            if (search) searchTimer = searchInterval;

            for (int i = eggs.Count - 1; i >= 0; i--)
            {
                var e = eggs[i];
                switch (e.Phase)
                {
                    case EggPhase.Waiting:
                        e.Waited += dt;
                        if (e.Waited >= maxWaitSeconds) Deliver(e);   // nadie puede: pasa solo, nunca se bloquea
                        else if (search) TryAssign(e);
                        break;
                    case EggPhase.Fetching: TickFetch(e); break;
                    case EggPhase.Carrying: TickCarry(e); break;
                }
            }

            FollowCarriers();
            SyncNurseryViews();
        }

        // ================= API =================

        /// <summary>La reina pone un huevo de esa casta en 'position'. Devuelve su transform (foco del registro).</summary>
        public Transform Lay(CasteData caste, Vector3 position)
        {
            var e = new Egg { Id = nextId++, Caste = caste, Phase = EggPhase.Waiting, LastCarrierPos = position };
            e.View = CreateView($"Huevo #{e.Id}", BroodStage.Egg, caste);
            e.View.transform.position = new Vector3(position.x, position.y, 0f);
            eggs.Add(e);
            searchTimer = 0f;   // que busque quién lo lleve ya
            return e.View.transform;
        }

        // ================= QUIÉN LO LLEVA =================

        private void TryAssign(Egg e)
        {
            Ant best = null;
            bool bestInNursery = false;
            float bestDist = float.MaxValue;
            foreach (var a in Ant.All)
            {
                if (!CanCarry(a)) continue;
                bool inNursery = IsNurseryWorker(a);
                if (!inNursery && a.AssignedRoom != null) continue;   // tiene otra sala: a lo suyo
                float d = (a.transform.position - e.Position).sqrMagnitude;
                bool better = best == null || (inNursery && !bestInNursery) || (inNursery == bestInNursery && d < bestDist);
                if (!better) continue;
                best = a;
                bestInNursery = inNursery;
                bestDist = d;
            }
            if (best == null) return;

            e.Carrier = best;
            e.SpeedScale = bestInNursery ? 1f : freeCarrierSpeed;
            e.LastCarrierPos = best.transform.position;
            busy.Add(best);
            best.GetComponent<IAntBrain>().Suspend();

            if (Arrived(best, e.Position)) { PickUp(e); return; }
            if (!SendTo(e, e.Position)) { Release(e, resume: true, noPath: true); return; }
            e.Phase = EggPhase.Fetching;
        }

        private bool CanCarry(Ant a)
        {
            if (a == null || !a.IsAlive || a.IsQueen || busy.Contains(a)) return false;
            if (noPathUntil.TryGetValue(a, out float until) && clock < until) return false;
            var brain = a.GetComponent<IAntBrain>();
            if (brain == null || brain.IsSuspended || a.GetComponent<AntActuator>() == null) return false;
            if (brain.Goal != BrainGoal.Routine && brain.Goal != BrainGoal.Idle && brain.Goal != BrainGoal.Dig) return false;
            var sensor = a.GetComponent<AntSensor>();
            if (sensor != null && (sensor.IsHungry || sensor.IsTired || !sensor.CanWork)) return false;
            return true;
        }

        private static bool IsNurseryWorker(Ant a) =>
            a.AssignedRoom != null && a.AssignedRoom.Data != null && a.AssignedRoom.Data.type == RoomType.Nursery;

        // ================= IR, COGER Y DEJAR =================

        private void TickFetch(Egg e)
        {
            if (CarrierLost(e, out _)) { Release(e, resume: false, noPath: false); return; }
            e.LastCarrierPos = e.Carrier.transform.position;
            if (Arrived(e.Carrier, e.Position) || (Arrived(e.Carrier, e.Target) && Actuator(e).Current != AntAction.Moving))
            {
                PickUp(e);
                return;
            }
            // Se ha parado sin llegar (la ruta acabó antes): lo intenta otra vez.
            if (Actuator(e).Current != AntAction.Moving && !SendTo(e, e.Position)) Release(e, resume: true, noPath: true);
        }

        private void PickUp(Egg e)
        {
            e.Phase = EggPhase.Carrying;
            SetCarriedLook(e, true);
            FollowCarriers();
            if (!SendTo(e, NurseryPosition()))
            {
                Drop(e, resumeCarrier: true, carrierDied: false);
                return;
            }
            Log(LogCategory.Info, Loc.T("log.brood.carry", e.Carrier.Name), e.Carrier.transform);
        }

        private void TickCarry(Egg e)
        {
            // Muerta: el huevo cae y se avisa. La tiene otro sistema: cae sin tocarle el cerebro.
            if (CarrierLost(e, out bool alive)) { Drop(e, resumeCarrier: false, carrierDied: !alive); return; }
            e.LastCarrierPos = e.Carrier.transform.position;
            if (Arrived(e.Carrier, e.Target) || Arrived(e.Carrier, NurseryPosition()))
            {
                Deliver(e);
                return;
            }
            if (Actuator(e).Current != AntAction.Moving && !SendTo(e, NurseryPosition())) Drop(e, resumeCarrier: true, carrierDied: false);
        }

        /// <summary>El huevo entra en la Guardería con su casta. Con obrera: la suelta (vuelve a lo suyo).</summary>
        private void Deliver(Egg e)
        {
            var nursery = Nursery.Instance;
            if (nursery != null) nursery.AddEgg(e.Caste, reserved: true);
            var carrier = e.Carrier;
            e.Carrier = null;
            if ((object)carrier != null) busy.Remove(carrier);
            if (carrier != null)
            {
                if (carrier.IsAlive)
                {
                    carrier.GetComponent<AntActuator>().Stop();
                    carrier.GetComponent<IAntBrain>().Resume();
                }
            }
            DestroyView(e.View);
            eggs.Remove(e);
            SyncNurseryViews();
        }

        /// <summary>El huevo se cae donde estaba la obrera y espera a otra.</summary>
        private void Drop(Egg e, bool resumeCarrier, bool carrierDied)
        {
            Release(e, resume: resumeCarrier, noPath: resumeCarrier);
            SetCarriedLook(e, false);
            if (e.View != null) e.View.transform.position = new Vector3(e.LastCarrierPos.x, e.LastCarrierPos.y, 0f);
            if (carrierDied) Log(LogCategory.Aviso, Loc.T("log.brood.dropped"), e.View != null ? e.View.transform : null);
        }

        /// <summary>
        /// Suelta a la obrera: el huevo vuelve a esperar. 'resume': le devuelve el cerebro (no si murió o la tiene otro
        /// sistema). 'noPath': no se la vuelve a llamar en un rato.
        /// </summary>
        private void Release(Egg e, bool resume, bool noPath)
        {
            var carrier = e.Carrier;
            e.Carrier = null;
            e.Phase = EggPhase.Waiting;
            e.Waited = 0f;
            if ((object)carrier != null) busy.Remove(carrier);
            if (carrier == null) return;   // destruida
            if (noPath) noPathUntil[carrier] = clock + noPathCooldown;
            if (!resume || !carrier.IsAlive) return;
            var brain = carrier.GetComponent<IAntBrain>();
            if (brain == null || !brain.IsSuspended) return;
            carrier.GetComponent<AntActuator>().Stop();
            brain.Resume();
        }

        /// <summary>
        /// La obrera ya no es nuestra: muerta (alive = false), o la tiene otro sistema (le han reanudado el cerebro o la
        /// han mandado a otro sitio).
        /// </summary>
        private bool CarrierLost(Egg e, out bool alive)
        {
            var a = e.Carrier;
            alive = a != null && a.IsAlive;
            if (!alive) return true;
            var brain = a.GetComponent<IAntBrain>();
            if (brain == null || !brain.IsSuspended) return true;
            var actuator = a.GetComponent<AntActuator>();
            if (actuator == null) return true;
            return actuator.Current == AntAction.Moving && Flat(actuator.Destination - e.Target).sqrMagnitude > 0.0025f;
        }

        private bool SendTo(Egg e, Vector3 destination)
        {
            var actuator = Actuator(e);
            if (actuator == null || !actuator.MoveTo(destination, e.SpeedScale)) return false;
            e.Target = actuator.Destination;
            return true;
        }

        private static AntActuator Actuator(Egg e) => e.Carrier != null ? e.Carrier.GetComponent<AntActuator>() : null;

        private bool Arrived(Ant a, Vector3 point) => Flat(a.transform.position - point).sqrMagnitude <= arriveDistance * arriveDistance;

        private static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.y);

        private static Vector3 NurseryPosition()
        {
            var room = Room.FindBuilt(RoomType.Nursery);
            if (room != null) return room.WorkPosition;
            return Nursery.Instance != null ? Nursery.Instance.transform.position : Vector3.zero;
        }

        // ================= DIBUJO =================

        /// <summary>Los huevos a cuestas van encima de su obrera (sin ser hijos suyos: si muere, el huevo no se borra).</summary>
        private void FollowCarriers()
        {
            float cell = AntSpread.CellSize;
            foreach (var e in eggs)
            {
                if (e.Phase != EggPhase.Carrying || e.Carrier == null || e.View == null) continue;
                Vector3 p = e.Carrier.transform.position;
                e.View.transform.position = new Vector3(p.x + carryOffsetCells.x * cell, p.y + carryOffsetCells.y * cell, p.z - 0.01f);
            }
        }

        private void SetCarriedLook(Egg e, bool carried)
        {
            if (e.View == null || !e.View.TryGetComponent<SpriteRenderer>(out var sr)) return;
            sr.sortingOrder = floorSortingOrder;
            if (!carried || e.Carrier == null) return;
            // Encima de su obrera: el orden de su bloque de dibujo (AntSpread), más uno.
            var visual = e.Carrier.transform.Find("Visual");
            var group = visual != null ? visual.GetComponent<SortingGroup>() : null;
            if (group != null) { sr.sortingLayerID = group.sortingLayerID; sr.sortingOrder = group.sortingOrder + 1; }
            else sr.sortingOrder = floorSortingOrder + 100;
        }

        /// <summary>Las crías de la Guardería, en fila en su suelo, con el dibujo de su fase.</summary>
        private void SyncNurseryViews()
        {
            var nursery = Nursery.Instance;
            gone.Clear();
            foreach (var pair in views)
                if (nursery == null || !Contains(nursery.AllBrood, pair.Key)) gone.Add(pair.Key);
            foreach (var b in gone)
            {
                DestroyView(views[b]);
                views.Remove(b);
                viewStage.Remove(b);
            }
            if (nursery == null) return;

            var room = Room.FindBuilt(RoomType.Nursery);
            Vector3 center = room != null ? room.WorkPosition : nursery.transform.position;
            float half = room != null ? Mathf.Max(0f, AntSpread.HalfWidth(room) - 0.5f) : 1f;
            int slots = Mathf.Max(1, nursery.Capacity);
            float spacing = Mathf.Min(broodSpacing, slots > 1 ? 2f * half / (slots - 1) : broodSpacing);

            for (int i = 0; i < nursery.AllBrood.Count; i++)
            {
                var b = nursery.AllBrood[i];
                if (!views.TryGetValue(b, out var go) || go == null)
                {
                    go = CreateView($"Cría #{b.Id}", b.Stage, b.Caste, b.Fake);
                    views[b] = go;
                    viewStage[b] = b.Stage;
                }
                else if (viewStage[b] != b.Stage)
                {
                    go.GetComponent<SpriteRenderer>().sprite = SpriteFor(b.Stage, b.Fake);
                    viewStage[b] = b.Stage;
                }
                // Sin casta (huevos de pruebas): tamaño de la Media hasta que la tenga.
                go.transform.localScale = Vector3.one * ScaleFor(b.Caste);
                float x = center.x + (i - (slots - 1) * 0.5f) * spacing;
                go.transform.position = new Vector3(x, center.y, 0f);
            }
        }

        private static bool Contains(IReadOnlyList<Brood> list, Brood b)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == b) return true;
            return false;
        }

        private GameObject CreateView(string name, BroodStage stage, CasteData caste, bool fake = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, true);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = SpriteFor(stage, fake);
            sr.sortingOrder = floorSortingOrder;
            go.transform.localScale = Vector3.one * ScaleFor(caste);
            return go;
        }

        private Sprite SpriteFor(BroodStage stage, bool fake = false)
        {
            if (fake)
            {
                switch (stage)
                {
                    case BroodStage.Larva: return fakeLarvaSprite != null ? fakeLarvaSprite : BroodSprites.Get(stage, true);
                    case BroodStage.Pupa:  return fakePupaSprite != null ? fakePupaSprite : BroodSprites.Get(stage, true);
                    default:               return fakeEggSprite != null ? fakeEggSprite : BroodSprites.Get(stage, true);
                }
            }
            switch (stage)
            {
                case BroodStage.Larva: return larvaSprite != null ? larvaSprite : BroodSprites.Get(stage);
                case BroodStage.Pupa:  return pupaSprite != null ? pupaSprite : BroodSprites.Get(stage);
                default:               return eggSprite != null ? eggSprite : BroodSprites.Get(stage);
            }
        }

        private float ScaleFor(CasteData caste)
        {
            if (caste == null) return mediaScale;
            switch (caste.caste)
            {
                case CasteType.Minor: return minorScale;
                case CasteType.Major: return majorScale;
                default: return mediaScale;
            }
        }

        private static void DestroyView(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        private void Log(LogCategory category, string text, Transform focus)
        {
            if (logEvents) EventBus.Publish(new LogMessage(category, text, focus));
        }
    }
}
