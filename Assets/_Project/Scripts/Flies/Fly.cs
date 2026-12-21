using System;
using System.Collections.Generic;
using Myrmutation.Building;
using Myrmutation.Combat;
using Myrmutation.Core;
using UnityEngine;

namespace Myrmutation.Flies
{
    /// <summary>
    /// D15 · Mosca parásita. Entra volando por la boca del pozo, recorre el hormiguero siguiendo los túneles (GridNavigator)
    /// con un vaivén, se posa unos segundos en las salas que visita y, si nadie la mata, se va por el pozo.
    ///
    /// - Vuela a unos centímetros del suelo, con un vaivén, y nunca atraviesa la tierra: si la casilla de arriba está cerrada,
    ///   baja (Displace). Posada, el vaivén se para y la mosca se apoya en el suelo.
    /// - En la sala de la Guardería deja huevos falsos (EggLaid; FlyEvent los pone en Nursery).
    /// - RESIDENTE (la que nace de un huevo falso, BeginResident): no se va. Hace rondas: en la Guardería se come huevos o
    ///   larvas de verdad (Fed; FlyEvent los quita de Nursery) y deja sus huevos, descansa en otras salas, y al acabar la
    ///   ronda pide otra (RoundFinished → NewRound). Solo se va si la hieren.
    /// - Es un ICombatant del bando invasor (vida 6, no hace daño; cada gota de ácido le quita 2, IFixedAcidDamage) y un IConditionalFoe (Combat/ConditionalFoe.cs):
    ///     · volando solo la daña la Glándula ácida (su gota); el forcejeo no la alcanza y a las hormigas no les asusta;
    ///     · posada es vulnerable: al tocarla con el dedo queda marcada y las defensoras cercanas (Mayores y gen de combate)
    ///       la atacan. Sin marcar, nadie la ataca ni huye de ella.
    ///     · si la hieren de gravedad (le queda menos de 1/3 de vida) y no muere, huye por el pozo y ya no se vuelve a posar.
    ///       Con un golpe flojo sigue su recorrido (la primera gota de ácido «abre» y las demás la rematan al posarse).
    /// - Usa Time.deltaTime: respeta la pausa y ×2/×3. Tick(dt) es lo que llama Update (los tests, a mano).
    /// - Arte (Art/Pixel/Fly, mira a la izquierda, pivote en los pies): volar y posada en bucle, poner al dejar cada huevo y,
    ///   al morir, la muerte (revienta) y desaparece. Los fotogramas los asigna Myrmutation → Mosca → Asignar fotogramas.
    ///
    /// La crea y la sigue FlyEvent (log, presa para el Festín y zumbido).
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class Fly : MonoBehaviour, ICombatant, IConditionalFoe, IFixedAcidDamage
    {
        public enum FlyState { Entering, Visiting, Landed, Leaving, Gone }

        /// <summary>Una parada del recorrido: dónde se posa, cuánto y cuántos huevos deja.</summary>
        public class Stop
        {
            public Room Room;
            public Vector3 Position;
            public float Seconds = 3f;
            public int Eggs;
            /// <summary>Huevos o larvas de hormiga que se come aquí (solo las residentes).</summary>
            public int Eats;
        }

        [Header("Combate")]
        [Tooltip("Vida. Con poca vida huye")]
        [SerializeField] private float maxHealth = 6f;
        [Tooltip("Daño de cada gota de ácido, dispare quien dispare (sin esto, fuerza × 3)")]
        [SerializeField] private float acidDamage = 2f;
        [Tooltip("Huye por el pozo cuando le queda menos de esta fracción de su vida (1/3: con 6 de vida, menos de 2)")]
        [SerializeField] [Range(0f, 1f)] private float fleeBelowFraction = 1f / 3f;

        [Header("Vuelo")]
        [Tooltip("Unidades por segundo")]
        [SerializeField] private float speed = 1.6f;
        [Tooltip("Al huir (herida o tras visitar las salas) va más rápido: × esto")]
        [SerializeField] private float fleeSpeedMultiplier = 1.6f;
        [SerializeField] private float arriveDistance = 0.05f;
        [Tooltip("Altura (u) de los pies sobre el suelo a la que vuela. Igual que el vaivén: así los pies no se meten en el suelo")]
        [SerializeField] private float hoverHeight = 0.06f;
        [Tooltip("Vaivén: cuánto sube y baja (u) y a qué ritmo (ciclos por segundo)")]
        [SerializeField] private float wobbleAmplitude = 0.06f;
        [SerializeField] private float wobbleHz = 1.4f;
        [Tooltip("Velocidad (u/s) con la que despega y aterriza")]
        [SerializeField] private float landingSpeed = 0.5f;

        [Header("Toque")]
        [Tooltip("Distancia máxima (u) entre el toque y el centro del cuerpo de la mosca posada para marcarla (cuerpo de unos 29 × 21 px)")]
        [SerializeField] private float tapRadius = 0.35f;
        [Tooltip("Altura (u) del centro del cuerpo sobre los pies (el pivote): desde ahí se mide el toque")]
        [SerializeField] private float bodyHeight = 10f / PixelArt.PPU;
        [SerializeField] private Color markedColor = new Color(1f, 0.55f, 0.5f, 1f);

        [Header("Aspecto")]
        [Tooltip("En vuelo, en bucle (fly_volar_1…)")]
        [SerializeField] private Sprite[] flyFrames = new Sprite[0];
        [SerializeField] private float flyFps = 12f;
        [Tooltip("Posada, en bucle (fly_posada_1…). El primero es también el icono de la presa en el Festín")]
        [SerializeField] private Sprite[] landedFrames = new Sprite[0];
        [SerializeField] private float landedFps = 6f;
        [Tooltip("Una vez por cada huevo que deja (fly_poner_1…)")]
        [SerializeField] private Sprite[] layFrames = new Sprite[0];
        [SerializeField] private float layFps = 10f;
        [Tooltip("Al morir: revienta y, al acabar, desaparece (fly_muerte_1…)")]
        [SerializeField] private Sprite[] deathFrames = new Sprite[0];
        [SerializeField] private float deathFps = 12f;
        [SerializeField] private int sortingOrder = 65;

        /// <summary>Moscas vivas en la escena.</summary>
        public static readonly List<Fly> All = new List<Fly>();

        /// <summary>(mosca, quién la mató — puede ser null). Se lanza antes de destruirla.</summary>
        public event Action<Fly, GameObject> Killed;
        /// <summary>Ha salido por el pozo.</summary>
        public event Action<Fly> Escaped;
        /// <summary>(mosca, sala) · se acaba de posar.</summary>
        public event Action<Fly, Room> TouchedDown;
        /// <summary>(mosca, sala) · acaba de dejar un huevo falso.</summary>
        public event Action<Fly, Room> EggLaid;
        /// <summary>(mosca, sala) · se come un huevo o una larva de las hormigas: FlyEvent elige cuál.</summary>
        public event Action<Fly, Room> Fed;
        /// <summary>Residente que ha acabado su ronda: quien escucha le da otra con NewRound.</summary>
        public event Action<Fly> RoundFinished;

        private Health health;
        private SpriteRenderer sr;
        private AudioSource buzz;
        private readonly List<Stop> stops = new List<Stop>();
        private readonly List<Vector3> path = new List<Vector3>();
        private int pathIndex;
        private Vector3 pathGoal;
        private bool hasPath;
        private Vector3 basePos;          // dónde estaría si fuera por el suelo; lo que se ve sale de aquí (Displace)
        private Vector3 skyPoint, mouthPoint;
        private int stopIndex;
        private bool leavingUp;           // ya está en la boca del pozo y sube hasta salir de cámara
        private float hoverNow;
        private float wobblePhase;
        private float restTimer;
        private int eggsToLay, eggsLaid;
        private int eatsToDo, eatsDone;
        private float idleTimer;          // residente sin ronda: espera para volver a pedirla
        private Sprite[] clip;
        private float clipFps, clipTime;
        private bool clipLoop;

        public FlyState State { get; private set; } = FlyState.Entering;
        /// <summary>Está herida: ha recibido un golpe y huye.</summary>
        public bool Hurt { get; private set; }
        /// <summary>El jugador la ha tocado estando posada: las defensoras cercanas la atacan.</summary>
        public bool Marked { get; private set; }
        public bool IsAirborne => State != FlyState.Landed;
        /// <summary>Nació en la Guardería: se queda en el hormiguero (comiendo y poniendo) en vez de irse.</summary>
        public bool Resident { get; private set; }
        public int StopIndex => stopIndex;
        public int StopsCount => stops.Count;
        public Room CurrentRoom => State == FlyState.Landed && stopIndex < stops.Count ? stops[stopIndex].Room : null;
        public Sprite CurrentSprite => sr != null ? sr.sprite : null;
        /// <summary>Icono de la presa en el Festín: el primer fotograma de posada.</summary>
        public Sprite Icon => landedFrames.Length > 0 ? landedFrames[0] : null;
        /// <summary>Se está viendo la animación de la muerte (ya no está viva).</summary>
        public bool Dying { get; private set; }
        public float TapRadius => tapRadius;
        private Vector2 TapCenter => transform.position + Vector3.up * bodyHeight;
        public Vector3 BasePosition => basePos;

        // ---------- ICombatant ----------
        public float Strength => 0f;
        public float FirstHitMult => 1f;
        public Health Health => health;
        public bool IsAlive => health != null && !health.IsDead && State != FlyState.Gone;
        public CombatSide Side => CombatSide.Invader;

        // ---------- IFixedAcidDamage ----------
        public float AcidDamage => acidDamage;

        // ---------- IConditionalFoe ----------
        public bool CanBeBrawled => !IsAirborne;

        public bool IsFoeFor(ICombatant who)
        {
            if (!IsAlive) return false;
            if (IsAirborne) return Foes.HasAcid(who);          // volando: solo la que la puede escupir
            return Marked && Foes.IsDefender(who);              // posada: solo si la han marcado, y las defensoras
        }

        // ================= CICLO =================

        private void Awake()
        {
            health = GetComponent<Health>();
            health.Configure(maxHealth);
            health.Died += OnDied;
            health.Damaged += OnDamaged;
            SetupVisual();
        }

        private void OnEnable()
        {
            Combatants.Register(this);
            if (!All.Contains(this)) All.Add(this);
            CameraController.Tapped += OnTap;
        }

        private void OnDisable()
        {
            CameraController.Tapped -= OnTap;
            Combatants.Unregister(this);
            Brawl.Forget(this);
            All.Remove(this);
        }

        private void Update() => Tick(Time.deltaTime);

        /// <summary>
        /// La pone en marcha desde el cielo: baja a la boca del pozo ('mouth') y recorre las paradas ('itinerary') en orden.
        /// Sin paradas, entra y se va.
        /// </summary>
        public void Begin(Vector3 sky, Vector3 mouth, IList<Stop> itinerary)
        {
            skyPoint = sky;
            mouthPoint = mouth;
            stops.Clear();
            if (itinerary != null) stops.AddRange(itinerary);
            stopIndex = 0;
            basePos = sky;
            transform.position = sky;
            State = FlyState.Entering;
            hasPath = false;
            leavingUp = false;
        }

        /// <summary>
        /// Nace de un huevo falso y se queda: empieza en 'position' (dentro) y recorre la ronda 'round'. Al acabarla pide
        /// otra (RoundFinished). 'sky' y 'mouth' solo los usa si la hieren y huye.
        /// </summary>
        public void BeginResident(Vector3 position, Vector3 sky, Vector3 mouth, IList<Stop> round)
        {
            skyPoint = sky;
            mouthPoint = mouth;
            Resident = true;
            Hurt = false;
            stops.Clear();
            if (round != null) stops.AddRange(round);
            stopIndex = 0;
            basePos = position;
            transform.position = position;
            hoverNow = 0f;
            idleTimer = 0f;
            State = FlyState.Visiting;
            hasPath = false;
            leavingUp = false;
        }

        /// <summary>Residente: la siguiente ronda (sustituye a las paradas anteriores).</summary>
        public void NewRound(IList<Stop> round)
        {
            stops.Clear();
            if (round != null) stops.AddRange(round);
            stopIndex = 0;
            hasPath = false;
        }

        /// <summary>Sale de la Guardería (nace de un huevo falso): ya dentro, va a la boca del pozo y se va.</summary>
        public void BeginLeavingFrom(Vector3 position, Vector3 sky, Vector3 mouth)
        {
            skyPoint = sky;
            mouthPoint = mouth;
            stops.Clear();
            stopIndex = 0;
            basePos = position;
            transform.position = position;
            hoverNow = 0f;
            State = FlyState.Leaving;
            hasPath = false;
            leavingUp = false;
        }

        /// <summary>Avanza la mosca dt segundos (Update la llama cada frame; los tests, a mano).</summary>
        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            if (State == FlyState.Gone)
            {
                if (Dying) TickDeath(dt);
                return;
            }

            switch (State)
            {
                case FlyState.Entering: TickEntering(dt); break;
                case FlyState.Visiting: TickVisiting(dt); break;
                case FlyState.Landed: TickLanded(dt); break;
                case FlyState.Leaving: TickLeaving(dt); break;
            }
            if (State == FlyState.Gone) return;

            UpdateHover(dt);
            ApplyPosition();
            Animate(dt);
            if (buzz != null) buzz.mute = Time.timeScale <= 0f;
        }

        // ================= ESTADOS =================

        private void TickEntering(float dt)
        {
            if (MoveStraight(mouthPoint, speed, dt)) NextStop(first: true);
        }

        private void TickVisiting(float dt)
        {
            if (stopIndex >= stops.Count)
            {
                if (Resident && !Hurt)
                {
                    idleTimer -= dt;                      // sin ronda (no hay salas): vuelve a pedirla de vez en cuando
                    if (idleTimer <= 0f) EndOfStops();
                    return;
                }
                Leave(false);
                return;
            }
            var stop = stops[stopIndex];
            if (FollowPathTo(stop.Position, speed, dt)) Land(stop);
        }

        private void Land(Stop stop)
        {
            State = FlyState.Landed;
            restTimer = 0f;
            eggsToLay = Mathf.Max(0, stop.Eggs);
            eggsLaid = 0;
            eatsToDo = Mathf.Max(0, stop.Eats);
            eatsDone = 0;
            TouchedDown?.Invoke(this, stop.Room);
        }

        private void TickLanded(float dt)
        {
            if (stopIndex >= stops.Count) { EndOfStops(); return; }
            var stop = stops[stopIndex];
            restTimer += dt;

            // Primero come y luego pone, todo repartido a lo largo de la estancia.
            float slots = eatsToDo + eggsToLay + 1f;
            while (eatsDone < eatsToDo && restTimer >= stop.Seconds * (eatsDone + 1f) / slots)
            {
                eatsDone++;
                Fed?.Invoke(this, stop.Room);
            }
            while (eggsLaid < eggsToLay && restTimer >= stop.Seconds * (eatsToDo + eggsLaid + 1f) / slots)
            {
                eggsLaid++;
                Play(layFrames, layFps, false);
                EggLaid?.Invoke(this, stop.Room);
            }
            if (restTimer >= stop.Seconds) NextStop(first: false);
        }

        private void NextStop(bool first)
        {
            if (!first) stopIndex++;
            Marked = false;
            RefreshTint();
            hasPath = false;
            if (stopIndex >= stops.Count) EndOfStops();
            else State = FlyState.Visiting;
        }

        // Se acabaron las paradas: la visitante (y la residente herida) se va; la residente pide otra ronda.
        private void EndOfStops()
        {
            if (!Resident || Hurt) { Leave(false); return; }
            State = FlyState.Visiting;
            Marked = false;
            RefreshTint();
            hasPath = false;
            RoundFinished?.Invoke(this);
            if (stopIndex >= stops.Count) idleTimer = 2f;
        }

        private void TickLeaving(float dt)
        {
            float spd = speed * (Hurt ? fleeSpeedMultiplier : 1f);
            if (!leavingUp)
            {
                if (FollowPathTo(mouthPoint, spd, dt)) leavingUp = true;
                return;
            }
            if (MoveStraight(skyPoint, spd, dt)) Escape();
        }

        /// <summary>Se va por el pozo (también la usa FlyEvent si hay que echarla). 'hurt': herida, más deprisa.</summary>
        public void Leave(bool hurt)
        {
            if (State == FlyState.Gone || State == FlyState.Leaving) return;
            Hurt = hurt;
            State = FlyState.Leaving;
            Marked = false;
            RefreshTint();
            hasPath = false;
            leavingUp = false;
        }

        private void Escape()
        {
            State = FlyState.Gone;
            Brawl.Forget(this);
            Escaped?.Invoke(this);
            Remove();
        }

        // ================= COMBATE =================

        /// <summary>Marca la mosca como objetivo (solo posada). Las defensoras cercanas la atacan.</summary>
        public bool Mark()
        {
            if (!IsAlive || State != FlyState.Landed) return false;
            Marked = true;
            RefreshTint();
            return true;
        }

        private void OnTap(Vector2 world)
        {
            if (State != FlyState.Landed || !IsAlive) return;
            if ((TapCenter - world).sqrMagnitude <= tapRadius * tapRadius) Mark();
        }

        /// <summary>¿Hay una mosca posada bajo ese punto? (FakeBroodTap lo mira para no preguntar por una cría debajo de ella.)</summary>
        public static bool LandedAt(Vector2 world)
        {
            foreach (var f in All)
                if (f != null && f.State == FlyState.Landed && f.IsAlive &&
                    (f.TapCenter - world).sqrMagnitude <= f.tapRadius * f.tapRadius) return true;
            return false;
        }

        // Herida de gravedad (menos de 'fleeBelowFraction' de su vida, sin morir): huye y no vuelve a posarse.
        // Un golpe flojo no: sigue con su recorrido y puede volver a recibir.
        private void OnDamaged(Health h, float amount, GameObject source)
        {
            if (h.Current <= 0f || State == FlyState.Gone || State == FlyState.Leaving) return;
            if (h.Current >= h.Max * fleeBelowFraction - 1e-4f) return;
            Leave(true);
        }

        private void OnDied(Health h, GameObject killer)
        {
            Brawl.Forget(this);
            State = FlyState.Gone;
            Marked = false;
            RefreshTint();
            if (buzz != null) buzz.Stop();
            Dying = true;
            Play(deathFrames, deathFps, false);
            Killed?.Invoke(this, killer);
            TickDeath(0f);
        }

        // Revienta (deathFrames) y, al acabar, desaparece. Sin fotogramas, en el acto.
        private void TickDeath(float dt)
        {
            if (!Animate(dt) || ClipDone) { Dying = false; Remove(); }
        }

        private void Remove()
        {
            if (Application.isPlaying) Destroy(gameObject);
        }

        // ================= MOVIMIENTO =================

        private bool MoveStraight(Vector3 goal, float spd, float dt)
        {
            goal.z = basePos.z;
            Vector3 before = basePos;
            basePos = Vector3.MoveTowards(before, goal, spd * dt);
            Face(basePos - before);
            return (basePos - goal).sqrMagnitude <= arriveDistance * arriveDistance;
        }

        /// <summary>Avanza por los túneles hacia 'goal'. True al llegar. Sin navegador o sin camino, en línea recta.</summary>
        private bool FollowPathTo(Vector3 goal, float spd, float dt)
        {
            if (!hasPath || (goal - pathGoal).sqrMagnitude > 0.0001f)
            {
                path.Clear();
                pathIndex = 0;
                pathGoal = goal;
                hasPath = true;
                var nav = Navigation.Current;
                bool found = nav != null && nav.TryGetPath(basePos, goal, path);
                if (!found || path.Count == 0)
                {
                    path.Clear();
                    path.Add(goal);
                }
            }
            if (pathIndex >= path.Count) return true;

            Vector3 next = path[pathIndex];
            next.z = basePos.z;
            Vector3 before = basePos;
            basePos = Vector3.MoveTowards(before, next, spd * dt);
            Face(basePos - before);
            if ((basePos - next).sqrMagnitude <= arriveDistance * arriveDistance) pathIndex++;
            return pathIndex >= path.Count;
        }

        private void UpdateHover(float dt)
        {
            float target = State == FlyState.Landed ? 0f : hoverHeight;
            hoverNow = Mathf.MoveTowards(hoverNow, target, landingSpeed * dt);
            wobblePhase += dt * wobbleHz * 2f * Mathf.PI;
        }

        private void ApplyPosition()
        {
            // El vaivén solo cuenta con la mosca ya en el aire; se apaga al posarse.
            float lift = hoverHeight > 1e-4f ? Mathf.Clamp01(hoverNow / hoverHeight) : 0f;
            float up = hoverNow + wobbleAmplitude * Mathf.Sin(wobblePhase) * lift;
            Vector3 p = Displace(basePos, up, IsOpenPoint);
            p.z = transform.position.z;
            transform.position = p;
        }

        /// <summary>
        /// 'basePos' subido 'up' unidades, pero sin entrar en la tierra: si el punto de arriba no está abierto, sube la mitad,
        /// y así hasta cuatro veces; si ni así, se queda en el suelo. (Fuera de los túneles no hay nada que atravesar.)
        /// </summary>
        public static Vector3 Displace(Vector3 basePos, float up, Func<Vector3, bool> isOpen)
        {
            if (up <= 0f) return basePos;
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = basePos + Vector3.up * up;
                if (isOpen == null || isOpen(p)) return p;
                up *= 0.5f;
            }
            return basePos;
        }

        // Sin rejilla (pruebas) todo está abierto. Con rejilla, la casilla tiene que ser de las que se pueden andar o volar.
        private static bool IsOpenPoint(Vector3 world)
        {
            var grid = NestGrid.Instance;
            return grid == null || NestGrid.IsOpen(grid.Get(grid.WorldToCell(world)));
        }

        private void Face(Vector3 dir)
        {
            if (sr == null || Mathf.Abs(dir.x) < 1e-5f) return;
            sr.flipX = dir.x > 0f;   // el dibujo mira a la izquierda
        }

        // ================= ASPECTO Y SONIDO =================

        private void SetupVisual()
        {
            sr = GetComponent<SpriteRenderer>();
            if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();
            sr.sortingOrder = sortingOrder;
            Play(flyFrames, flyFps, true);
            Animate(0f);
        }

        /// <summary>Fotograma que toca a los 't' segundos de una animación de 'count' fotogramas: en bucle o parada en el último. −1 sin fotogramas.</summary>
        public static int Frame(int count, float fps, float t, bool loop)
        {
            if (count <= 0) return -1;
            int i = Mathf.FloorToInt(Mathf.Max(0f, t) * Mathf.Max(0.01f, fps));
            return loop ? i % count : Mathf.Min(i, count - 1);
        }

        // Cambia de animación. Las de una vez (poner, morir) empiezan siempre desde el principio.
        private void Play(Sprite[] frames, float fps, bool loop)
        {
            if (clip == frames && loop) return;
            clip = frames;
            clipFps = fps;
            clipLoop = loop;
            clipTime = 0f;
        }

        private bool ClipDone => !clipLoop && clipTime * clipFps >= clip.Length;

        // Elige la animación según el estado y pone su fotograma. False si no hay fotogramas que poner.
        private bool Animate(float dt)
        {
            if (!Dying)
            {
                if (State != FlyState.Landed) Play(flyFrames, flyFps, true);
                else if (clip != layFrames || ClipDone) Play(landedFrames, landedFps, true);
            }
            clipTime += dt;
            int i = Frame(clip.Length, clipFps, clipTime, clipLoop);
            if (sr == null || i < 0) return false;
            sr.sprite = clip[i];
            return true;
        }

        private void RefreshTint()
        {
            if (sr != null) sr.color = Marked ? markedColor : Color.white;
        }

        /// <summary>Zumbido mientras está dentro (E24). Sin clip no suena nada.</summary>
        public void SetBuzz(AudioClip clip, float volume)
        {
            if (clip == null) return;
            if (buzz == null) buzz = gameObject.AddComponent<AudioSource>();
            buzz.clip = clip;
            buzz.loop = true;
            buzz.spatialBlend = 0f;
            buzz.volume = Mathf.Clamp01(volume);
            buzz.Play();
        }
    }
}
