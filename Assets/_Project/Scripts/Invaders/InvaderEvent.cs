using System.Collections;
using System.Collections.Generic;
using Myrmutation.Building;
using Myrmutation.Core;
using Myrmutation.Core.Data;
using Myrmutation.Economy;
using Myrmutation.Expedition;
using Myrmutation.Genetics;
using UnityEngine;

namespace Myrmutation.Invaders
{
    /// <summary>
    /// D13 · Evento de invasores: arañas que entran por la entrada del nido y hay que echar.
    ///
    /// - 'invasionsPerGame' invasiones por partida, en días al azar entre 'firstDay' y 'lastDay' (nunca en los 3
    ///   primeros días ni en invierno), separadas al menos 'minDaysBetween' días.
    /// - Al empezar el día que toca: aviso en el log y, a los 'warningSeconds' segundos de juego, entran de 2 a 3 arañas
    ///   por un extremo de la superficie (NestEntrance) y bajan por la entrada hacia la Despensa (Spider).
    /// - Las Mayores (y las de gen de combate) acuden solas y las demás huyen: lo decide AntBrain (B11).
    /// - Araña muerta: deja un cadáver que las obreras llevan al Festín como presa (ExpeditionSystem.AddPrey):
    ///   al devorarla da 5 de biomasa y, según los dados del Festín, un gen de combate al azar de 'combatGenes' (C12)
    ///   o una tara.
    /// - Todo sale en el registro; las entradas de la invasión llevan foco, así que su botón centra la cámara en ella.
    /// - Sonidos opcionales (E24): si no hay clip asignado, no suena nada.
    ///
    /// Va en la escena Game, en el objeto de los sistemas (uno solo). Usa tiempo de juego: se pausa y acelera.
    /// </summary>
    public class InvaderEvent : MonoBehaviour
    {
        public static InvaderEvent Instance { get; private set; }

        [Header("Cuándo")]
        [SerializeField] private int invasionsPerGame = 2;
        [Tooltip("Primer día posible (los 3 primeros días no hay invasiones)")]
        [SerializeField] private int firstDay = 4;
        [Tooltip("Último día posible. Con 5 días por estación el invierno empieza el día 16")]
        [SerializeField] private int lastDay = 15;
        [SerializeField] private int minDaysBetween = 3;
        [Tooltip("Segundos de juego entre el aviso y la entrada de las arañas")]
        [SerializeField] private float warningSeconds = 10f;
        [Tooltip("Segundos extra de aviso si la colonia tiene una hormiga con el gen Antenas-radar (C12)")]
        [SerializeField] private float radarBonusSeconds = 10f;

        [Header("Cuántas")]
        [SerializeField] private int minSpiders = 2;
        [SerializeField] private int maxSpiders = 3;
        [Tooltip("Segundos entre una araña y la siguiente")]
        [SerializeField] private float spawnSpacing = 1.5f;

        [Header("Araña")]
        [Tooltip("Prefab con el componente Spider. Vacío: se crea por código con los valores por defecto")]
        [SerializeField] private Spider spiderPrefab;

        [Header("Cadáver → Festín")]
        [Tooltip("Genes de combate de C12 (Coraza, Aguijón, Glándula ácida, Radar…). La presa da uno al azar")]
        [SerializeField] private List<GeneData> combatGenes = new List<GeneData>();
        [SerializeField] private string preyName = "Araña";
        [Tooltip("Segundos que se ve el cadáver antes de llevarlo al Festín")]
        [SerializeField] private float corpseSeconds = 2.5f;

        [Header("Sonido (E24, opcional)")]
        [SerializeField] private AudioClip warningSound;
        [SerializeField] private AudioClip spiderDeathSound;
        [SerializeField] private AudioClip invasionEndSound;
        [Range(0f, 1f)] [SerializeField] private float volume = 0.8f;

        [Header("Debug")]
        [SerializeField] private bool logSchedule = true;

        private readonly List<int> scheduledDays = new List<int>();
        private readonly List<Spider> spiders = new List<Spider>();
        private Transform focus;          // sigue a la invasión: el botón del log centra la cámara aquí
        private float warningTimer = -1f;
        private int toSpawn;
        private float spawnTimer;
        private NestEntrance.Side side;
        private int killed, escaped, foodStolen;

        public IReadOnlyList<int> ScheduledDays => scheduledDays;
        /// <summary>Hay una invasión en marcha (avisada, entrando o con arañas dentro).</summary>
        public bool InProgress { get; private set; }
        public float WarningLeft => warningTimer > 0f ? warningTimer : 0f;
        public int SpidersInside => spiders.Count;

        // ================= CICLO =================

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            focus = new GameObject("[Invasión]").transform;
            focus.SetParent(transform, false);
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void OnEnable() => EventBus.Subscribe<DayPassed>(OnDayPassed);
        private void OnDisable() => EventBus.Unsubscribe<DayPassed>(OnDayPassed);

        private void Start() => Schedule();

        /// <summary>Elige los días de las invasiones (al azar, separados y fuera del invierno).</summary>
        public void Schedule()
        {
            scheduledDays.Clear();
            var candidates = new List<int>();
            for (int d = Mathf.Max(1, firstDay); d <= lastDay; d++) candidates.Add(d);

            for (int i = 0; i < invasionsPerGame && candidates.Count > 0; i++)
            {
                int day = candidates[Random.Range(0, candidates.Count)];
                scheduledDays.Add(day);
                candidates.RemoveAll(d => Mathf.Abs(d - day) < minDaysBetween);
            }
            scheduledDays.Sort();
            if (logSchedule) Debug.Log($"[Invasión] Días de invasión: {string.Join(", ", scheduledDays)}", this);
        }

        private void OnDayPassed(DayPassed e)
        {
            if (!scheduledDays.Contains(e.Day)) return;
            if (SeasonRules.IsWinter) return;   // por si cambian los días por estación: nunca en invierno
            StartInvasion();
        }

        private void Update()
        {
            if (!InProgress) return;
            float dt = Time.deltaTime;

            if (warningTimer > 0f)
            {
                warningTimer -= dt;
                if (warningTimer <= 0f) BeginSpawning();
            }
            else if (toSpawn > 0)
            {
                spawnTimer -= dt;
                if (spawnTimer <= 0f) { SpawnOne(); spawnTimer = spawnSpacing; }
            }

            spiders.RemoveAll(s => s == null);
            UpdateFocus();

            if (warningTimer <= 0f && toSpawn == 0 && spiders.Count == 0) EndInvasion();
        }

        // ================= INVASIÓN =================

        /// <summary>Aviso ahora y arañas a los 'warningSeconds' segundos (o al momento con withWarning = false).</summary>
        public void StartInvasion(bool withWarning = true)
        {
            if (InProgress) return;
            if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing
                && GameManager.Instance.State != GameState.Paused) return;

            InProgress = true;
            killed = escaped = foodStolen = 0;
            side = Random.value < 0.5f ? NestEntrance.Side.Left : NestEntrance.Side.Right;
            toSpawn = Random.Range(Mathf.Max(1, minSpiders), Mathf.Max(minSpiders, maxSpiders) + 1);
            focus.position = EntryPoint();

            // Antenas-radar (C12): si alguna hormiga de la colonia lo tiene, el aviso llega antes.
            float warning = warningSeconds + (GeneQuery.ColonyHasTag(GeneQuery.RadarTag) ? radarBonusSeconds : 0f);
            if (withWarning && warning > 0f)
            {
                warningTimer = warning;
                Log(LogCategory.Aviso, $"¡Arañas en la superficie! Entran en el nido en {warning:0} s", focus);
                Play(warningSound);
            }
            else
            {
                warningTimer = -1f;
                BeginSpawning();
            }
        }

        private void BeginSpawning()
        {
            warningTimer = -1f;
            spawnTimer = 0f;
            string who = toSpawn == 1 ? "Entra 1 araña" : $"Entran {toSpawn} arañas";
            Log(LogCategory.Aviso, $"{who} por la entrada: van a por la Despensa", focus);
        }

        private void SpawnOne()
        {
            toSpawn--;
            Vector3 p = EntryPoint();

            Spider s;
            if (spiderPrefab != null) s = Instantiate(spiderPrefab, p, Quaternion.identity);
            else s = new GameObject("Araña").AddComponent<Spider>();
            s.gameObject.name = "Araña";
            s.Begin(p);
            s.Killed += OnSpiderKilled;
            s.Escaped += OnSpiderEscaped;
            s.Stole += OnSpiderStole;
            spiders.Add(s);
        }

        private void EndInvasion()
        {
            InProgress = false;
            string text = killed > 0 && escaped == 0 ? $"Invasión rechazada: {Dead(killed)}"
                : escaped > 0 && killed == 0 ? $"Las arañas se han ido con {foodStolen} de comida"
                : killed == 0 && escaped == 0 ? "Fin de la invasión"
                : $"Fin de la invasión: {Dead(killed)} y {(escaped == 1 ? "1 huida" : $"{escaped} huidas")} con {foodStolen} de comida";
            Log(LogCategory.Aviso, text);
            Play(invasionEndSound);
        }

        /// <summary>Mata a todas las arañas (pruebas).</summary>
        public void KillAll()
        {
            foreach (var s in new List<Spider>(spiders))
                if (s != null && s.Health != null) s.Health.TakeDamage(9999f, null);
        }

        // ================= ARAÑAS =================

        private void OnSpiderStole(Spider s, int amount)
        {
            foodStolen += amount;
            if (s.Stolen == amount) Log(LogCategory.Aviso, "Una araña está robando comida de la Despensa", s.transform);
        }

        private void OnSpiderEscaped(Spider s)
        {
            escaped++;
            spiders.Remove(s);
            Log(LogCategory.Aviso, s.Stolen > 0 ? $"Una araña se va con {s.Stolen} de comida" : "Una araña se va sin nada");
        }

        private void OnSpiderKilled(Spider s, GameObject killer)
        {
            killed++;
            spiders.Remove(s);
            var ant = killer != null ? killer.GetComponent<Ant>() : null;
            string text = ant != null ? $"{ant.Name} ha matado a una araña" : "Ha muerto una araña";
            Play(spiderDeathSound);

            var corpse = MakeCorpse(s);
            Log(LogCategory.Muerte, text, corpse != null ? corpse.transform : null);
            StartCoroutine(CarryToFeast(corpse, s.CurrentSprite));
        }

        /// <summary>Cadáver: la misma araña, gris y boca arriba, que se ve unos segundos antes de llevarla al Festín.</summary>
        private GameObject MakeCorpse(Spider s)
        {
            var src = s.GetComponent<SpriteRenderer>();
            if (src == null) return null;
            var go = new GameObject("Cadáver de araña");
            go.transform.SetPositionAndRotation(s.transform.position, Quaternion.identity);
            go.transform.localScale = s.transform.localScale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = src.sprite;
            sr.sortingLayerID = src.sortingLayerID;
            sr.sortingOrder = src.sortingOrder - 1;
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
                Debug.LogWarning("[Invasión] No hay ExpeditionSystem: el cadáver de la araña no llega al Festín.", this);
                yield break;
            }
            var prey = new Prey { displayName = preyName, gene = RandomCombatGene(), sprite = sprite };
            exp.AddPrey(prey);
            Log(LogCategory.Info, "Las obreras llevan el cadáver de la araña al Festín: nueva presa");
        }

        private GeneData RandomCombatGene()
        {
            var pool = combatGenes.FindAll(g => g != null);
            return pool.Count > 0 ? pool[Random.Range(0, pool.Count)] : null;
        }

        // ================= AUXILIARES =================

        private Vector3 EntryPoint()
        {
            var e = NestEntrance.Instance;
            if (e == null) return transform.position;
            return e.Exit(side);
        }

        /// <summary>El foco del log sigue a la primera araña viva (o se queda en la entrada).</summary>
        private void UpdateFocus()
        {
            foreach (var s in spiders)
                if (s != null) { focus.position = s.transform.position; return; }
        }

        private void Play(AudioClip clip)
        {
            if (clip == null) return;
            var cam = Camera.main;
            AudioSource.PlayClipAtPoint(clip, cam != null ? cam.transform.position : Vector3.zero, volume);
        }

        private static string Dead(int n) => n == 1 ? "1 araña muerta" : $"{n} arañas muertas";

        private static void Log(LogCategory c, string text, Transform f = null) =>
            EventBus.Publish(new LogMessage(c, text, f));
    }
}
