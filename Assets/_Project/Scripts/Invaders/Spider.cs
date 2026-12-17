using System;
using System.Collections.Generic;
using Myrmutation.Building;
using Myrmutation.Combat;
using Myrmutation.Core;
using UnityEngine;

namespace Myrmutation.Invaders
{
    /// <summary>
    /// D13 · Araña invasora. Entra por la superficie, baja por la entrada del nido y va por los túneles
    /// (GridNavigator) hasta la Despensa. Allí roba comida cada 'stealInterval' segundos; con 'maxStolen' robadas
    /// vuelve por donde vino y se va con lo robado.
    ///
    /// Es un ICombatant (B11): vida 15, fuerza 1,5 y velocidad de una Media. No busca pelea: si una hormiga la
    /// ataca, se para y le devuelve los golpes (Brawl) mientras la tenga al alcance; después sigue a lo suyo.
    /// Quién acude a pelear y quién huye lo decide el cerebro de las hormigas (AntBrain, objetivo Fight / Flee).
    ///
    /// A17 · Tapones (Cabeza-tapón): pide sus rutas con GridNavigator.TryGetInvaderPath, que rodea los túneles
    /// taponados, y la recalcula cada vez que se tapona o se suelta uno (InvaderBlockVersion). Si los tapones le cortan
    /// todo camino, va por la ruta normal hasta el tapón y forcejea con la portadora; si muere, sigue.
    ///
    /// La crea y la sigue InvaderEvent (log, cadáver para el Festín y sonidos). Sin sprite asignado se dibuja
    /// una araña provisional por código, hasta que llegue el arte.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class Spider : MonoBehaviour, ICombatant
    {
        public enum SpiderState { Entering, Stealing, Leaving, Gone }

        [Header("Combate (B11)")]
        [SerializeField] private float maxHealth = 15f;
        [SerializeField] private float strength = 1.5f;

        [Header("Movimiento")]
        [Tooltip("Unidades por segundo. 1,5 = la velocidad de una Media (Caste_Media → baseStats.speed)")]
        [SerializeField] private float speed = 1.5f;
        [Tooltip("Distancia a la que da por alcanzado un punto de la ruta")]
        [SerializeField] private float arriveDistance = 0.05f;
        [Tooltip("Si una hormiga la ataca y está a menos de esto (u), se da la vuelta y va a por ella en vez de seguir. " +
                 "Sin esto una Mayor (1,1) nunca alcanza a una araña (1,5) que se va")]
        [SerializeField] private float counterattackRange = 1.5f;
        [Tooltip("C14 · Si le disparan desde más lejos que counterattackRange (ácido), va a por quien disparó durante estos " +
                 "segundos, esté a la distancia que esté")]
        [SerializeField] private float retaliateSeconds = 4f;

        [Header("Robo en la Despensa")]
        [SerializeField] private float stealInterval = 3f;
        [SerializeField] private int stealAmount = 1;
        [Tooltip("Con estas unidades robadas se va por donde vino")]
        [SerializeField] private int maxStolen = 5;
        [Tooltip("Si en la Despensa no queda comida, se va tras estos segundos sin poder robar")]
        [SerializeField] private float giveUpSeconds = 15f;

        [Header("Aspecto (provisional hasta que llegue el arte)")]
        [Tooltip("Sprite de la araña mirando a la derecha. Vacío: se dibuja una por código")]
        [SerializeField] private Sprite sprite;
        [Tooltip("Largo de la araña en unidades")]
        [SerializeField] private float size = 0.6f;
        [SerializeField] private int sortingOrder = 60;

        /// <summary>Arañas vivas en la escena.</summary>
        public static readonly List<Spider> All = new List<Spider>();

        /// <summary>(araña, quién la mató — puede ser null). Se lanza antes de destruirla.</summary>
        public event Action<Spider, GameObject> Killed;
        /// <summary>Ha salido del mapa con lo robado.</summary>
        public event Action<Spider> Escaped;
        /// <summary>Ha robado (cantidad de esta vez).</summary>
        public event Action<Spider, int> Stole;

        private Health health;
        private SpriteRenderer sr;
        private readonly List<Vector3> path = new List<Vector3>();
        private int pathIndex;
        private Vector3 pathGoal;
        private bool hasPath;
        private Vector3 exitPoint;
        private Vector3 storeSpot;
        private float stealTimer;
        private float noFoodTimer;
        private int seenBlockVersion = -1;   // InvaderBlockVersion con la que se calculó la ruta (A17)
        private bool routeThroughPlug;       // no hay camino sin pasar por un tapón: va hacia él a pelear (A17)
        private ICombatant shooter;          // C14: quien le ha disparado desde lejos
        private float shooterUntil;          // C14: hasta cuándo va a por él (Time.time)

        public SpiderState State { get; private set; } = SpiderState.Entering;
        public int Stolen { get; private set; }
        public Sprite CurrentSprite => sr != null ? sr.sprite : null;

        // ---------- ICombatant ----------
        public float Strength => strength;
        public float FirstHitMult => 1f;
        public Health Health => health;
        public bool IsAlive => health != null && !health.IsDead && State != SpiderState.Gone;
        public CombatSide Side => CombatSide.Invader;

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
        }

        private void OnDisable()
        {
            Combatants.Unregister(this);
            Brawl.Forget(this);
            All.Remove(this);
        }

        /// <summary>
        /// La pone en marcha: 'exit' es el punto de la superficie por el que ha entrado (y por el que se irá).
        /// Va hacia la Despensa construida; si no hay, hacia la entrada del nido, y allí se rinde y se va.
        /// </summary>
        public void Begin(Vector3 exit)
        {
            exitPoint = exit;
            transform.position = exit;
            var storage = Room.FindBuilt(RoomType.Storage);
            if (storage != null)
                storeSpot = storage.WorkPosition + Vector3.right * UnityEngine.Random.Range(-0.6f, 0.6f);
            else
                storeSpot = NestEntrance.Instance != null ? NestEntrance.Instance.Position : exit;
            storeSpot.z = transform.position.z;
            State = SpiderState.Entering;
            ClearPath();
        }

        private void Update()
        {
            if (!IsAlive) return;

            // Defenderse: si alguien la ataca, le devuelve los golpes. Al alcance se queda quieta forcejeando;
            // si está cerca pero no la toca, va a por ella (si no, una hormiga más lenta nunca la alcanzaría).
            var attacker = Brawl.NearestAttacker(this);
            // C14 · Le han disparado desde lejos: va a por quien disparó, esté donde esté, hasta que se acabe el plazo.
            bool chasingShooter = false;
            if (attacker == null && shooter != null && Time.time < shooterUntil && Brawl.IsAlive(shooter))
            {
                attacker = shooter;
                chasingShooter = true;
            }
            if (attacker != null)
            {
                Brawl.Engage(this, attacker);
                Vector3 d = attacker.transform.position - transform.position;
                d.z = 0f;
                if (Brawl.InReach(this, attacker))
                {
                    Face(d);
                    hasPath = false;   // al acabar, ruta nueva desde donde esté
                    return;
                }
                if (chasingShooter || d.sqrMagnitude <= counterattackRange * counterattackRange)
                {
                    transform.position = Vector3.MoveTowards(transform.position, transform.position + d, speed * Time.deltaTime);
                    Face(d);
                    hasPath = false;
                    return;
                }
            }
            else Brawl.Disengage(this);

            // A17 · Sin camino por culpa de un tapón: al llegar a él, forcejea con la portadora hasta abrirse paso.
            if (routeThroughPlug && State != SpiderState.Stealing)
            {
                var plug = TunnelPlugs.HolderInReach(transform.position);
                if (plug != null)
                {
                    Brawl.Engage(this, plug);
                    Face(plug.transform.position - transform.position);
                    return;
                }
            }

            switch (State)
            {
                case SpiderState.Entering:
                    if (FollowPathTo(storeSpot)) StartStealing();
                    break;
                case SpiderState.Stealing:
                    TickStealing();
                    break;
                case SpiderState.Leaving:
                    if (FollowPathTo(exitPoint)) Escape();
                    break;
            }
        }

        // ================= ROBAR =================

        private void StartStealing()
        {
            State = SpiderState.Stealing;
            stealTimer = 0f;
            noFoodTimer = 0f;
        }

        private void TickStealing()
        {
            stealTimer += Time.deltaTime;
            if (stealTimer < stealInterval) return;
            stealTimer -= stealInterval;

            var res = ResourceManager.Instance;
            bool hasStorage = Room.FindBuilt(RoomType.Storage) != null;
            if (hasStorage && res != null && res.TrySpend(ResourceType.Food, stealAmount))
            {
                Stolen += stealAmount;
                noFoodTimer = 0f;
                Stole?.Invoke(this, stealAmount);
            }
            else noFoodTimer += stealInterval;

            if (Stolen >= maxStolen || noFoodTimer >= giveUpSeconds) Leave();
        }

        /// <summary>Se va por donde vino (también la usa InvaderEvent si hay que echarla).</summary>
        public void Leave()
        {
            if (State == SpiderState.Gone) return;
            State = SpiderState.Leaving;
            ClearPath();
        }

        private void Escape()
        {
            State = SpiderState.Gone;
            Brawl.Forget(this);
            Escaped?.Invoke(this);
            Destroy(gameObject);
        }

        /// <summary>C14 · Un golpe desde más lejos que counterattackRange (ácido): se acuerda de quién fue.</summary>
        private void OnDamaged(Health h, float amount, GameObject source)
        {
            if (source == null || !source.TryGetComponent<ICombatant>(out var from) || from.Side == Side) return;
            Vector3 d = from.transform.position - transform.position;
            d.z = 0f;
            if (d.sqrMagnitude <= counterattackRange * counterattackRange) return;   // cerca: ya la ataca Brawl
            shooter = from;
            shooterUntil = Time.time + retaliateSeconds;
        }

        private void OnDied(Health h, GameObject killer)
        {
            Brawl.Forget(this);
            State = SpiderState.Gone;
            Killed?.Invoke(this, killer);
            Destroy(gameObject);
        }

        // ================= MOVIMIENTO =================

        private void ClearPath()
        {
            path.Clear();
            pathIndex = 0;
            hasPath = false;
        }

        /// <summary>Avanza por los túneles hacia 'goal'. True al llegar.</summary>
        private bool FollowPathTo(Vector3 goal)
        {
            var nav = Navigation.Current;
            var grid = nav as GridNavigator;
            // A17: se ha taponado o soltado un túnel: la ruta que llevaba puede no valer.
            bool blocksChanged = grid != null && grid.InvaderBlockVersion != seenBlockVersion;
            if (!hasPath || blocksChanged || (goal - pathGoal).sqrMagnitude > 0.0001f)
            {
                path.Clear();
                pathIndex = 0;
                pathGoal = goal;
                hasPath = true;
                routeThroughPlug = false;
                bool found;
                if (grid != null)
                {
                    seenBlockVersion = grid.InvaderBlockVersion;
                    found = grid.TryGetInvaderPath(transform.position, goal, path);
                    // Los tapones le cortan el paso: por la ruta normal, hasta el tapón (y allí, a pelear).
                    if (!found) found = routeThroughPlug = grid.TryGetPath(transform.position, goal, path);
                }
                else found = nav != null && nav.TryGetPath(transform.position, goal, path);
                if (!found || path.Count == 0)
                {
                    path.Clear();
                    path.Add(goal);   // sin navegación (o sin camino): en línea recta
                }
            }

            if (pathIndex >= path.Count) return true;

            Vector3 next = path[pathIndex];
            next.z = transform.position.z;
            Vector3 before = transform.position;
            transform.position = Vector3.MoveTowards(before, next, speed * Time.deltaTime);
            Face(transform.position - before);

            if ((transform.position - next).sqrMagnitude <= arriveDistance * arriveDistance) pathIndex++;
            return pathIndex >= path.Count;
        }

        /// <summary>Gira la araña hacia donde va, sin que quede boca abajo al ir a la izquierda.</summary>
        private void Face(Vector3 dir)
        {
            if (sr == null || dir.sqrMagnitude < 0.000001f) return;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
            sr.flipY = dir.x < 0f;
        }

        // ================= ASPECTO =================

        private void SetupVisual()
        {
            sr = GetComponent<SpriteRenderer>();
            if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();
            if (sprite != null) sr.sprite = sprite;
            if (sr.sprite == null) sr.sprite = PlaceholderSprite;
            sr.sortingOrder = sortingOrder;

            Vector2 s = sr.sprite.bounds.size;
            float longest = Mathf.Max(0.0001f, Mathf.Max(s.x, s.y));
            transform.localScale = Vector3.one * (size / longest);
        }

        private static Sprite placeholder;

        /// <summary>Araña dibujada por código (mirando a la derecha): abdomen, cabeza, ocho patas y mancha roja.</summary>
        public static Sprite PlaceholderSprite
        {
            get
            {
                if (placeholder != null) return placeholder;
                const int w = 64, h = 48;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[w * h];
                var body = new Color32(38, 26, 20, 255);
                var leg = new Color32(28, 20, 16, 255);
                var mark = new Color32(190, 40, 30, 255);

                // Patas: cuatro por lado, del cefalotórax hacia fuera, con una rodilla.
                var hip = new Vector2(40f, 24f);
                for (int i = 0; i < 4; i++)
                {
                    float x0 = hip.x - 6f + i * 4f;
                    foreach (int side in new[] { 1, -1 })
                    {
                        var a = new Vector2(x0, hip.y);
                        var knee = new Vector2(x0 - 8f + i * 6f, hip.y + side * 14f);
                        var foot = new Vector2(x0 - 14f + i * 11f, hip.y + side * 23f);
                        Line(px, w, h, a, knee, 1.6f, leg);
                        Line(px, w, h, knee, foot, 1.3f, leg);
                    }
                }
                Ellipse(px, w, h, new Vector2(20f, 24f), 14f, 11f, body);   // abdomen
                Ellipse(px, w, h, new Vector2(41f, 24f), 9f, 7.5f, body);   // cefalotórax
                Ellipse(px, w, h, new Vector2(18f, 24f), 4.5f, 3f, mark);   // mancha
                Ellipse(px, w, h, new Vector2(48f, 27f), 1.4f, 1.4f, mark); // ojos
                Ellipse(px, w, h, new Vector2(48f, 21f), 1.4f, 1.4f, mark);

                tex.SetPixels32(px);
                tex.Apply();
                placeholder = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
                placeholder.name = "AranaProvisional";
                return placeholder;
            }
        }

        private static void Ellipse(Color32[] px, int w, int h, Vector2 c, float rx, float ry, Color32 col)
        {
            for (int y = Mathf.Max(0, (int)(c.y - ry - 1)); y <= Mathf.Min(h - 1, (int)(c.y + ry + 1)); y++)
            for (int x = Mathf.Max(0, (int)(c.x - rx - 1)); x <= Mathf.Min(w - 1, (int)(c.x + rx + 1)); x++)
            {
                float dx = (x + 0.5f - c.x) / rx, dy = (y + 0.5f - c.y) / ry;
                if (dx * dx + dy * dy <= 1f) px[y * w + x] = col;
            }
        }

        private static void Line(Color32[] px, int w, int h, Vector2 a, Vector2 b, float thick, Color32 col)
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(a, b) * 2f) + 1;
            for (int i = 0; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, i / (float)steps);
                Ellipse(px, w, h, p, thick, thick, col);
            }
        }
    }
}
