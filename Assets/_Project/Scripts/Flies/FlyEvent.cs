using System.Collections;
using System.Collections.Generic;
using Myrmutation.Ants;
using Myrmutation.Building;
using Myrmutation.Colony;
using Myrmutation.Core;
using Myrmutation.Economy;
using Myrmutation.Expedition;
using Myrmutation.Genetics;
using Myrmutation.Infection;
using Myrmutation.Invaders;
using Myrmutation.Localization;
using UnityEngine;

namespace Myrmutation.Flies
{
    /// <summary>
    /// D15 · Evento de la mosca parásita en la Guardería (como hacen algunas moscas reales con las hormigas).
    ///
    /// - 1–2 veces por partida, en días al azar entre 'firstDay' y 'lastDay' (nunca en los 3 primeros días ni en invierno),
    ///   separadas al menos 'minDaysBetween' días y lejos de los días de las arañas (InvaderEvent) 'spiderMarginDays' días.
    ///   Si el día que toca hay una invasión en marcha o una hormiga infectada (Ophiocordyceps, D14), espera a que se acabe:
    ///   así los tres eventos no se pisan.
    /// - SIN CARTEL: entra volando por la boca del pozo y solo se oye un zumbido mientras está dentro (opcional, E24). Con el
    ///   gen Antenas-radar en la colonia, el registro avisa de que entra.
    /// - Visita de 3 a 5 salas al azar (la Guardería siempre, si está construida), posándose unos segundos en cada una (Fly).
    ///   En la Guardería se posa ~4 s y deja 1–2 huevos falsos entre las crías (Nursery.AddFakeEgg).
    /// - Huevo falso: casi igual que uno de hormiga, pero más alargado y verdoso. Tocar una cría pregunta si se tira
    ///   (FakeBroodTap). Si no se tira, crece como una cría más (come y ocupa sitio) y al llegar a pupa sale una mosca:
    ///   «Una mosca ha salido de la Guardería». Se pierde la comida y el tiempo invertidos.
    /// - Matarla: volando solo la daña la Glándula ácida (C14); posada, al tocarla las defensoras cercanas la atacan (B11).
    ///   Vida 3; si recibe un golpe y no muere, huye. Muerta deja un cadáver que las obreras llevan al Festín como presa
    ///   (biomasa 3).
    /// - Si nadie la mata, la visitante se va por el pozo tras visitar sus salas.
    /// - La mosca que nace de un huevo falso (residente) NO se va: hace rondas por el hormiguero. En la Guardería se posa, se
    ///   come 2–3 huevos o larvas de verdad (Nursery.Devour) y deja 1–2 huevos falsos; luego descansa en 1–2 salas y vuelve a
    ///   empezar. Para que no se desmadre, no pone huevos si ya hay 'maxResidents' entre moscas residentes y huevos falsos.
    ///   Solo se va si la hieren sin matarla (huye por el pozo).
    ///
    /// Nursery lo añade a su objeto si falta (no hay que tocar la escena). Usa tiempo de juego: se pausa y acelera.
    /// En Play, el menú del componente tiene «Soltar una mosca (pruebas)».
    /// </summary>
    public class FlyEvent : MonoBehaviour
    {
        public static FlyEvent Instance { get; private set; }

        [Header("Cuándo")]
        [Tooltip("Veces por partida (al azar entre estos dos valores)")]
        [SerializeField] private int minFlies = 1;
        [SerializeField] private int maxFlies = 2;
        [Tooltip("Primer día posible (los 3 primeros días no hay eventos)")]
        [SerializeField] private int firstDay = 4;
        [Tooltip("Último día posible. Con 5 días por estación el invierno empieza el día 16")]
        [SerializeField] private int lastDay = 15;
        [SerializeField] private int minDaysBetween = 3;
        [Tooltip("No cae en un día de invasión de arañas ni a menos de estos días de él")]
        [SerializeField] private int spiderMarginDays = 1;
        [Tooltip("Segundos de juego tras empezar el día en los que entra (al azar entre los dos)")]
        [SerializeField] private float startDelayMin = 3f;
        [SerializeField] private float startDelayMax = 25f;

        [Header("Visita")]
        [SerializeField] private int minRooms = 3;
        [SerializeField] private int maxRooms = 5;
        [Tooltip("Segundos que se posa en cada sala")]
        [SerializeField] private float roomSeconds = 3f;
        [Tooltip("Segundos que se posa en la Guardería")]
        [SerializeField] private float nurserySeconds = 4f;
        [Tooltip("La Guardería (si está construida) siempre entra en la visita; si no, es una más al azar")]
        [SerializeField] private bool alwaysVisitNursery = true;
        [Tooltip("Huevos falsos que deja en la Guardería (al azar entre los dos)")]
        [SerializeField] private int minEggs = 1;
        [SerializeField] private int maxEggs = 2;
        [Tooltip("Altura (u) sobre la boca del pozo desde la que entra y a la que sube al irse")]
        [SerializeField] private float skyHeight = 2.5f;

        [Header("Moscas nacidas (residentes)")]
        [Tooltip("Las que nacen de un huevo falso se quedan en el hormiguero. Apagado: salen por el pozo (primera versión)")]
        [SerializeField] private bool residentsStay = true;
        [Tooltip("Tope de moscas residentes + huevos/crías falsas a la vez: con tantos, no se ponen más huevos")]
        [SerializeField] private int maxResidents = 3;
        [Tooltip("Huevos o larvas de hormiga que se come en cada ronda (al azar entre los dos)")]
        [SerializeField] private int minEats = 2;
        [SerializeField] private int maxEats = 3;
        [Tooltip("Segundos por bocado o por huevo en la Guardería: la estancia dura (bocados + huevos + 1) × esto")]
        [SerializeField] private float eatSeconds = 2.5f;
        [Tooltip("Salas en las que descansa tras la Guardería (al azar entre las dos) y segundos en cada una")]
        [SerializeField] private int minRestRooms = 1;
        [SerializeField] private int maxRestRooms = 2;
        [SerializeField] private float restSeconds = 6f;

        [Header("Mosca")]
        [Tooltip("Prefab con el componente Fly. Vacío: Resources/Flies/Fly, y si tampoco está, se crea por código con los valores por defecto")]
        [SerializeField] private Fly flyPrefab;

        [Header("Cadáver → Festín")]
        [SerializeField] private string preyName = "Mosca";
        [Tooltip("Biomasa que da al devorarla (Prey.biomass)")]
        [SerializeField] private int preyBiomass = 3;
        [Tooltip("Segundos que se ve el cadáver antes de llevarlo al Festín")]
        [SerializeField] private float corpseSeconds = 2.5f;

        [Header("Sonido (E24, opcional)")]
        [Tooltip("Zumbido en bucle mientras la mosca está dentro")]
        [SerializeField] private AudioClip buzzSound;
        [SerializeField] private AudioClip flyDeathSound;
        [Range(0f, 1f)] [SerializeField] private float volume = 0.6f;

        [Header("Debug")]
        [SerializeField] private bool logSchedule = true;

        private readonly List<int> scheduledDays = new List<int>();
        private readonly List<Fly> flies = new List<Fly>();
        private Fly visitor;          // la que entró volando por el pozo (las que nacen de un huevo no cuentan)
        private bool armed;
        private float armedDelay;

        public IReadOnlyList<int> ScheduledDays => scheduledDays;
        /// <summary>Hay una mosca visitante dentro.</summary>
        public bool InProgress => visitor != null;
        /// <summary>Ha llegado el día y espera el momento (o a que acabe otro evento).</summary>
        public bool Armed => armed;
        public IReadOnlyList<Fly> Flies => flies;

        // ================= CICLO =================

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            // El arte de la mosca (F) se cambia en este prefab, sin tocar escenas.
            if (flyPrefab == null) flyPrefab = Resources.Load<Fly>("Flies/Fly");
            // Tocar una cría de la Guardería pregunta si se tira: así no hay que añadir nada a la escena.
            if (GetComponent<FakeBroodTap>() == null) gameObject.AddComponent<FakeBroodTap>();
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void OnEnable()
        {
            EventBus.Subscribe<DayPassed>(OnDayPassed);
            Nursery.FakeHatched += OnFakeHatched;
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<DayPassed>(OnDayPassed);
            Nursery.FakeHatched -= OnFakeHatched;
        }

        // Un fotograma después: así InvaderEvent ya ha elegido los días de sus invasiones.
        private IEnumerator Start()
        {
            yield return null;
            Schedule();
        }

        private void Update()
        {
            flies.RemoveAll(f => f == null);
            if (!armed) return;
            if (SeasonRules.IsWinter) { armed = false; return; }

            armedDelay -= Time.deltaTime;
            if (armedDelay > 0f || !CanStartNow()) return;
            armed = false;
            StartFly();
        }

        // ================= CUÁNDO =================

        /// <summary>Elige los días del evento (al azar, separados, fuera del invierno y lejos de las arañas).</summary>
        public void Schedule() => Schedule(new System.Random());

        public void Schedule(System.Random rng)
        {
            scheduledDays.Clear();
            int count = rng.Next(Mathf.Max(0, minFlies), Mathf.Max(minFlies, maxFlies) + 1);
            var spiderDays = InvaderEvent.Instance != null ? InvaderEvent.Instance.ScheduledDays : null;
            scheduledDays.AddRange(PickDays(rng, count, firstDay, lastDay, minDaysBetween, spiderDays, spiderMarginDays));
            if (logSchedule) Debug.Log($"[Mosca] Días de la mosca: {string.Join(", ", scheduledDays)}", this);
        }

        /// <summary>
        /// 'count' días entre first y last, separados al menos minGap días entre sí y a más de 'margin' días de cualquiera
        /// de 'avoid' (los días de las arañas). Si no caben todos, salen menos.
        /// </summary>
        public static List<int> PickDays(System.Random rng, int count, int first, int last, int minGap,
                                         IReadOnlyList<int> avoid, int margin)
        {
            var candidates = new List<int>();
            for (int d = Mathf.Max(1, first); d <= last; d++)
            {
                bool tooClose = false;
                if (avoid != null)
                    for (int i = 0; i < avoid.Count; i++)
                        if (Mathf.Abs(d - avoid[i]) <= margin) { tooClose = true; break; }
                if (!tooClose) candidates.Add(d);
            }

            var days = new List<int>();
            for (int i = 0; i < count && candidates.Count > 0; i++)
            {
                int day = candidates[rng.Next(candidates.Count)];
                days.Add(day);
                candidates.RemoveAll(d => Mathf.Abs(d - day) < minGap);
            }
            days.Sort();
            return days;
        }

        private void OnDayPassed(DayPassed e)
        {
            if (!scheduledDays.Contains(e.Day) || SeasonRules.IsWinter) return;
            armed = true;
            armedDelay = Random.Range(startDelayMin, Mathf.Max(startDelayMin, startDelayMax));
        }

        // Los eventos no se pisan: ni con una invasión de arañas en marcha ni con una hormiga infectada.
        private bool CanStartNow()
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.State != GameState.Playing) return false;
            if (visitor != null) return false;
            var invasion = InvaderEvent.Instance;
            if (invasion != null && invasion.InProgress) return false;
            foreach (var a in Ant.All)
                if (AntInfection.IsInfected(a)) return false;
            return true;
        }

        // ================= LA MOSCA =================

        /// <summary>Suelta una mosca ahora (también para pruebas). Null si ya hay una visitante dentro.</summary>
        public Fly StartFly()
        {
            if (visitor != null) return null;

            Vector3 mouth = Mouth();
            Vector3 sky = mouth + Vector3.up * skyHeight;
            var rng = new System.Random();
            var itinerary = BuildItinerary(rng, Room.All, minRooms, maxRooms, alwaysVisitNursery,
                                           roomSeconds, nurserySeconds, minEggs, maxEggs);

            var fly = Spawn(sky);
            fly.Begin(sky, mouth, itinerary);
            visitor = fly;

            // Sin cartel: solo las Antenas-radar la notan al entrar.
            if (GeneQuery.ColonyHasTag(GeneQuery.RadarTag))
                Log(LogCategory.Aviso, Loc.T("log.fly.radar"), fly.transform);
            return fly;
        }

        /// <summary>
        /// Recorrido de la mosca: de 'minRooms' a 'maxRooms' salas construidas al azar (menos si no hay tantas), en orden al
        /// azar, con la Guardería siempre dentro si 'alwaysNursery'. En la Guardería se posa más y deja huevos.
        /// </summary>
        public static List<Fly.Stop> BuildItinerary(System.Random rng, IList<Room> rooms, int minRooms, int maxRooms,
                                                    bool alwaysNursery, float roomSeconds, float nurserySeconds,
                                                    int minEggs, int maxEggs)
        {
            var stops = new List<Fly.Stop>();
            var built = new List<Room>();
            if (rooms != null)
                foreach (var r in rooms)
                    if (r != null && r.IsBuilt && r.Data != null) built.Add(r);
            if (built.Count == 0) return stops;

            int count = Mathf.Min(rng.Next(Mathf.Max(1, minRooms), Mathf.Max(minRooms, maxRooms) + 1), built.Count);
            var chosen = new List<Room>();
            if (alwaysNursery)
            {
                var nursery = built.Find(r => r.Data.type == RoomType.Nursery);
                if (nursery != null) { chosen.Add(nursery); built.Remove(nursery); }
            }
            while (chosen.Count < count && built.Count > 0)
            {
                int i = rng.Next(built.Count);
                chosen.Add(built[i]);
                built.RemoveAt(i);
            }
            for (int i = chosen.Count - 1; i > 0; i--)   // orden al azar
            {
                int j = rng.Next(i + 1);
                var tmp = chosen[i]; chosen[i] = chosen[j]; chosen[j] = tmp;
            }

            foreach (var room in chosen)
            {
                bool isNursery = room.Data.type == RoomType.Nursery;
                stops.Add(new Fly.Stop
                {
                    Room = room,
                    Position = StopPosition(rng, room),
                    Seconds = isNursery ? nurserySeconds : roomSeconds,
                    Eggs = isNursery ? rng.Next(Mathf.Max(0, minEggs), Mathf.Max(minEggs, maxEggs) + 1) : 0,
                });
            }
            return stops;
        }

        /// <summary>
        /// Ronda de una mosca residente: la Guardería (se come 'minEats'–'maxEats' crías y deja 'minEggs'–'maxEggs' huevos) y
        /// después de 'minRest' a 'maxRest' salas más para descansar 'restSeconds'. Con solo la Guardería construida, descansa
        /// en ella. Sin salas, vacía.
        /// </summary>
        public static List<Fly.Stop> BuildResidentRound(System.Random rng, IList<Room> rooms, int minEats, int maxEats,
                                                        int minEggs, int maxEggs, float eatSeconds,
                                                        int minRest, int maxRest, float restSeconds)
        {
            var stops = new List<Fly.Stop>();
            Room nursery = null;
            var others = new List<Room>();
            if (rooms != null)
                foreach (var r in rooms)
                {
                    if (r == null || !r.IsBuilt || r.Data == null) continue;
                    if (r.Data.type == RoomType.Nursery && nursery == null) nursery = r;
                    else others.Add(r);
                }

            if (nursery != null)
            {
                int eats = rng.Next(Mathf.Max(0, minEats), Mathf.Max(minEats, maxEats) + 1);
                int eggs = rng.Next(Mathf.Max(0, minEggs), Mathf.Max(minEggs, maxEggs) + 1);
                stops.Add(new Fly.Stop
                {
                    Room = nursery,
                    Position = StopPosition(rng, nursery),
                    Seconds = (eats + eggs + 1) * eatSeconds,
                    Eats = eats,
                    Eggs = eggs,
                });
            }

            int rest = Mathf.Min(rng.Next(Mathf.Max(0, minRest), Mathf.Max(minRest, maxRest) + 1), others.Count);
            for (int i = 0; i < rest; i++)
            {
                int k = rng.Next(others.Count);
                stops.Add(new Fly.Stop { Room = others[k], Position = StopPosition(rng, others[k]), Seconds = restSeconds });
                others.RemoveAt(k);
            }
            // Sin otras salas pero con Guardería: descansa en ella (así no se come las crías sin parar).
            if (rest == 0 && nursery != null && restSeconds > 0f)
                stops.Add(new Fly.Stop { Room = nursery, Position = StopPosition(rng, nursery), Seconds = restSeconds });
            return stops;
        }

        private static Vector3 StopPosition(System.Random rng, Room room)
        {
            Vector3 p = room.WorkPosition + Vector3.right * ((float)rng.NextDouble() * 0.8f - 0.4f);
            p.z = 0f;
            return p;
        }

        private List<Fly.Stop> NewRound() =>
            BuildResidentRound(new System.Random(), Room.All, minEats, maxEats, minEggs, maxEggs, eatSeconds,
                               minRestRooms, maxRestRooms, restSeconds);

        /// <summary>Una mosca residente en la Guardería ahora mismo (también para pruebas).</summary>
        public Fly SpawnResident()
        {
            var room = Room.FindBuilt(RoomType.Nursery);
            Vector3 pos = room != null ? room.WorkPosition : transform.position;
            pos.z = 0f;
            Vector3 mouth = Mouth();
            var fly = Spawn(pos);
            fly.BeginResident(pos, mouth + Vector3.up * skyHeight, mouth, NewRound());
            return fly;
        }

        private Fly Spawn(Vector3 position)
        {
            Fly fly;
            if (flyPrefab != null) fly = Instantiate(flyPrefab, position, Quaternion.identity);
            else fly = new GameObject("Mosca").AddComponent<Fly>();
            fly.gameObject.name = "Mosca";
            fly.transform.position = position;
            fly.Killed += OnFlyKilled;
            fly.Escaped += OnFlyEscaped;
            fly.EggLaid += OnEggLaid;
            fly.Fed += OnFlyFed;
            fly.RoundFinished += OnRoundFinished;
            fly.SetBuzz(buzzSound, volume);
            flies.Add(fly);
            return fly;
        }

        /// <summary>Un huevo falso ha llegado a pupa: sale una mosca de la Guardería. Se queda (residente) o, si se apaga, se va.</summary>
        private void OnFakeHatched(Brood brood)
        {
            Fly fly;
            if (residentsStay) fly = SpawnResident();
            else
            {
                var room = Room.FindBuilt(RoomType.Nursery);
                Vector3 pos = room != null ? room.WorkPosition : transform.position;
                pos.z = 0f;
                Vector3 mouth = Mouth();
                fly = Spawn(pos);
                fly.BeginLeavingFrom(pos, mouth + Vector3.up * skyHeight, mouth);
            }
            Log(LogCategory.Aviso, Loc.T("log.fly.hatched"), fly.transform);
        }

        private void OnEggLaid(Fly fly, Room room)
        {
            var nursery = Nursery.Instance;
            if (nursery == null) return;
            if (fly != null && fly.Resident && ResidentLoad(nursery) >= maxResidents) return;   // tope: no se desmadra
            nursery.AddFakeEgg(nursery.RandomCaste());   // null si está llena: ese huevo no se pone
        }

        /// <summary>Moscas residentes vivas + huevos, larvas y pupas falsos de la Guardería.</summary>
        private static int ResidentLoad(Nursery nursery)
        {
            int n = 0;
            foreach (var f in Fly.All)
                if (f != null && f.Resident && f.IsAlive) n++;
            foreach (var b in nursery.AllBrood)
                if (b.Fake) n++;
            return n;
        }

        // Se come un huevo o una larva de verdad al azar (las pupas no y las falsas tampoco). Sin crías, no come.
        private void OnFlyFed(Fly fly, Room room)
        {
            var nursery = Nursery.Instance;
            if (nursery == null) return;
            var food = new List<Brood>();
            foreach (var b in nursery.AllBrood)
                if (!b.Fake && b.Stage != BroodStage.Pupa) food.Add(b);
            if (food.Count == 0) return;

            var eaten = food[Random.Range(0, food.Count)];
            bool egg = eaten.Stage == BroodStage.Egg;
            if (nursery.Devour(eaten))
                Log(LogCategory.Aviso, Loc.T(egg ? "log.fly.ate.egg" : "log.fly.ate.larva"), fly != null ? fly.transform : null);
        }

        private void OnRoundFinished(Fly fly) => fly.NewRound(NewRound());

        private void OnFlyEscaped(Fly fly)
        {
            flies.Remove(fly);
            if (visitor == fly) visitor = null;
        }

        private void OnFlyKilled(Fly fly, GameObject killer)
        {
            flies.Remove(fly);
            if (visitor == fly) visitor = null;

            var ant = killer != null ? killer.GetComponent<Ant>() : null;
            var corpse = MakeCorpse(fly);
            Log(LogCategory.Muerte, ant != null ? Loc.T("log.fly.killedBy", ant.Name) : Loc.T("log.fly.died"),
                corpse != null ? corpse.transform : null);
            Play(flyDeathSound);
            StartCoroutine(CarryToFeast(corpse, fly.CurrentSprite));
        }

        // ================= CADÁVER → FESTÍN =================

        /// <summary>Cadáver: la misma mosca, gris y boca arriba, que se ve unos segundos antes de llevarla al Festín.</summary>
        private static GameObject MakeCorpse(Fly fly)
        {
            var src = fly.GetComponent<SpriteRenderer>();
            if (src == null) return null;
            var go = new GameObject("Cadáver de mosca");
            go.transform.SetPositionAndRotation(fly.transform.position, Quaternion.identity);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = FlyArt.Landed;
            sr.sortingLayerID = src.sortingLayerID;
            sr.sortingOrder = src.sortingOrder - 1;
            sr.flipX = src.flipX;
            sr.flipY = true;
            sr.color = new Color(0.55f, 0.55f, 0.55f, 1f);
            return go;
        }

        private IEnumerator CarryToFeast(GameObject corpse, Sprite sprite)
        {
            yield return new WaitForSeconds(corpseSeconds);   // tiempo de juego
            if (corpse != null) Destroy(corpse);

            var exp = ExpeditionSystem.Instance;
            if (exp == null)
            {
                Debug.LogWarning("[Mosca] No hay ExpeditionSystem: el cadáver de la mosca no llega al Festín.", this);
                yield break;
            }
            exp.AddPrey(new Prey { displayName = preyName, gene = null, sprite = sprite, biomass = preyBiomass });
            Log(LogCategory.Info, Loc.T("log.fly.corpse"));
        }

        // ================= PRUEBAS =================

        /// <summary>Mata a todas las moscas (pruebas).</summary>
        public void KillAll()
        {
            foreach (var f in new List<Fly>(flies))
                if (f != null && f.Health != null) f.Health.TakeDamage(9999f, null);
        }

        [ContextMenu("Soltar una mosca residente (pruebas)")]
        private void ReleaseTestResident()
        {
            if (!Application.isPlaying) { Debug.LogWarning("[Mosca] Solo se puede soltar jugando (Play).", this); return; }
            SpawnResident();
        }

        [ContextMenu("Soltar una mosca (pruebas)")]
        private void ReleaseTestFly()
        {
            if (!Application.isPlaying) { Debug.LogWarning("[Mosca] Solo se puede soltar jugando (Play).", this); return; }
            if (StartFly() == null) Debug.Log("[Mosca] Ya hay una mosca dentro.", this);
        }

        // ================= AUXILIARES =================

        private Vector3 Mouth()
        {
            var entrance = NestEntrance.Instance;
            return entrance != null ? entrance.Position : transform.position;
        }

        private void Play(AudioClip clip)
        {
            if (clip == null) return;
            var cam = Camera.main;
            AudioSource.PlayClipAtPoint(clip, cam != null ? cam.transform.position : Vector3.zero, volume);
        }

        private static void Log(LogCategory c, string text, Transform f = null) =>
            EventBus.Publish(new LogMessage(c, text, f));
    }
}
