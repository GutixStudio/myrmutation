using System.Collections.Generic;
using Myrmutation.Ants;
using Myrmutation.Core;
using Myrmutation.Core.Data;
using Myrmutation.Economy;
using Myrmutation.Genetics;
using UnityEngine;
using Myrmutation.Localization;

namespace Myrmutation.Colony
{
    public enum BroodStage { Egg, Larva, Pupa }

    /// <summary>Una cría en la Guardería (huevo, larva o pupa).</summary>
    public class Brood
    {
        public int Id;
        public BroodStage Stage;
        public float Timer;          // segundos acumulados en la fase actual
        public float Duration;       // segundos que dura la fase actual (0 = esperando comida)
        public CasteData Caste;      // se fija al alimentar la larva
        public float WaitingFood;    // segundos que la larva lleva sin alimentar

        public bool IsFed => Caste != null;
        public bool NeedsFood => Stage == BroodStage.Larva && !IsFed;
        public float Progress01 => Duration > 0f ? Mathf.Clamp01(Timer / Duration) : 0f;
    }

    /// <summary>
    /// D2 · Guardería: huevo → larva → pupa → adulta, con temporizadores.
    ///
    /// - B12 · El huevo llega ya con su casta (el jugador la elige al encargarlo a la reina, que lo pone en la Sala Real y una
    ///   obrera lo trae: BroodTransport): AddEgg(casta, reserved). El hueco se reserva al encargarlo (Reserve), así que la
    ///   capacidad cuenta también los huevos encargados y los que vienen de camino (Incoming). Con casta, la larva no
    ///   espera comida: crece sola (ya se pagó al encargarlo).
    /// - Sin casta (AddEgg() a secas, BroodTester): como antes, la larva espera a que se la alimente con Feed(larva, casta).
    /// - Al terminar la pupa nace una hormiga del prefab con esa casta. AntGenome (C2) le copia
    ///   en su Start los genes que la reina tenga para esa casta, así que nace con el genoma de su casta.
    /// - Aplica el visual de la casta: escala (bodyScale/headScale) y tinte.
    /// - Las obreras asignadas a la Guardería aceleran la cría (workRate × afinidad).
    /// - D11 · Biomasa: con BiomassBoost activado la cría crece biomassSpeedMultiplier veces más rápido y gasta
    ///   1 de biomasa por cada biomassSecondsPerUnit segundos de crecimiento de cada cría que crece (las larvas que
    ///   esperan comida no gastan). Sin biomasa se desactiva sola.
    ///
    /// Va en un GameObject de la escena (uno solo). No modifica nada de Core.
    /// </summary>
    public class Nursery : MonoBehaviour
    {
        public static Nursery Instance { get; private set; }

        [Header("Prefab y castas")]
        [SerializeField] private Ant antPrefab;
        [Tooltip("Castas que se pueden elegir al alimentar una larva (Menor, Media, Mayor)")]
        [SerializeField] private List<CasteData> castes = new List<CasteData>();

        [Header("Capacidad")]
        [Tooltip("Huevos + larvas + pupas a la vez")]
        [SerializeField] private int capacity = 6;

        [Header("Tiempos (segundos, a velocidad x1 y sin obreras)")]
        [SerializeField] private float eggSeconds = 10f;
        [SerializeField] private float larvaSeconds = 10f;
        [SerializeField] private float pupaSeconds = 10f;

        [Header("Obreras de la Guardería")]
        [Tooltip("Velocidad = 1 + este valor × suma de eficiencias de las obreras asignadas a la Guardería")]
        [SerializeField] private float speedBonusPerWorker = 0.25f;

        [Header("Biomasa (D11)")]
        [Tooltip("Con la aceleración activada, la cría crece este multiplicador más rápido")]
        [SerializeField] private float biomassSpeedMultiplier = 2f;
        [Tooltip("Segundos de crecimiento acelerado que paga 1 de biomasa, por cada cría que crece")]
        [SerializeField] private float biomassSecondsPerUnit = 5f;

        [Header("Alimentación automática (opcional)")]
        [Tooltip("Si una larva lleva este tiempo sin alimentar, se alimenta sola con la casta por defecto. 0 = nunca")]
        [SerializeField] private float autoFeedAfterSeconds = 0f;
        [SerializeField] private CasteData autoFeedCaste;

        [Header("Nacimiento")]
        [Tooltip("Dónde nacen. Vacío: en la Guardería construida, o en este objeto si no hay")]
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private float spawnSpread = 0.5f;
        [Tooltip("Si el prefab no lleva AntGenome (C2), se le añade al nacer para que herede los genes de su casta")]
        [SerializeField] private bool addGenomeIfMissing = true;
        [Tooltip("Lista de nombres. Vacío: la de Resources/AntNames. Ningún nombre se repite en la partida.")]
        [SerializeField] private AntNameList nameList;

        [Header("Debug")]
        [SerializeField] private bool logEvents = false;

        private readonly List<Brood> brood = new List<Brood>();
        private int nextId = 1;
        private float biomassOwed;   // fracción de biomasa gastada que aún no se ha cobrado

        public IReadOnlyList<Brood> AllBrood => brood;
        public IReadOnlyList<CasteData> Castes => castes;
        public int Capacity => capacity;
        public bool HasSpace => brood.Count + Incoming < capacity;
        /// <summary>B12 · Huevos encargados a la reina o de camino a la Guardería (ya tienen su hueco reservado).</summary>
        public int Incoming { get; private set; }
        public float SpeedMultiplier { get; private set; } = 1f;
        public float EggSeconds => eggSeconds;

        // ---------- Biomasa (D11) ----------
        /// <summary>El jugador quiere acelerar la cría con biomasa (botón del panel de la Guardería).</summary>
        public bool BiomassBoost { get; private set; }
        /// <summary>Acelerando ahora: activado, con biomasa y con alguna cría creciendo.</summary>
        public bool IsBoosting { get; private set; }
        public float BiomassSpeedMultiplier => biomassSpeedMultiplier;
        public float BiomassSecondsPerUnit => biomassSecondsPerUnit;
        /// <summary>Crías que crecen ahora (no cuentan las larvas que esperan comida).</summary>
        public int GrowingCount
        {
            get
            {
                int n = 0;
                foreach (var b in brood) if (!b.NeedsFood) n++;
                return n;
            }
        }
        /// <summary>Biomasa por minuto que gasta ahora mismo la aceleración.</summary>
        public float BiomassPerMinute => IsBoosting ? GrowingCount * 60f / Mathf.Max(0.01f, biomassSecondsPerUnit) : 0f;
        /// <summary>Hay biomasa para empezar a acelerar.</summary>
        public static bool HasBiomass => ResourceManager.Instance != null && ResourceManager.Instance.Has(ResourceType.Biomass, 1);

        /// <summary>Activa o desactiva la aceleración con biomasa. No se activa sin biomasa.</summary>
        public void SetBiomassBoost(bool on)
        {
            if (on && !HasBiomass) on = false;
            if (BiomassBoost == on) return;
            BiomassBoost = on;
            if (!on) IsBoosting = false;
            EventBus.Publish(new LogMessage(LogCategory.Info,
                on ? Loc.T("log.nursery.boostOn", biomassSpeedMultiplier.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture).Replace('.', Loc.DecimalSeparator))
                   : Loc.T("log.nursery.boostOff"), transform));
        }

        // ---------- Ciclo de vida ----------
        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            // B12: los huevos los lleva una obrera; así no hay que añadir nada a la escena.
            if (GetComponent<BroodTransport>() == null) gameObject.AddComponent<BroodTransport>();
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (brood.Count == 0) IsBoosting = false;
            if (dt <= 0f || brood.Count == 0) return;

            SpeedMultiplier = 1f + speedBonusPerWorker * WorkerPower();
            if (TickBiomass(dt)) SpeedMultiplier *= biomassSpeedMultiplier;
            float step = dt * SpeedMultiplier;

            for (int i = brood.Count - 1; i >= 0; i--)
            {
                var b = brood[i];

                if (b.NeedsFood)
                {
                    b.WaitingFood += dt;
                    if (autoFeedAfterSeconds > 0f && b.WaitingFood >= autoFeedAfterSeconds && autoFeedCaste != null)
                        Feed(b, autoFeedCaste);
                    continue;
                }

                b.Timer += step;
                if (b.Timer < b.Duration) continue;

                switch (b.Stage)
                {
                    case BroodStage.Egg:   SetStage(b, BroodStage.Larva, b.IsFed ? larvaSeconds : 0f); break; // B12: sin casta, espera comida
                    case BroodStage.Larva: SetStage(b, BroodStage.Pupa, pupaSeconds); break;
                    case BroodStage.Pupa:  brood.RemoveAt(i); Hatch(b); break;
                }
            }
        }

        /// <summary>
        /// D11: cobra la biomasa de la aceleración (1 cada biomassSecondsPerUnit segundos por cría que crece).
        /// True si este frame la cría va acelerada. Sin biomasa, la aceleración se apaga y lo dice en el registro.
        /// </summary>
        private bool TickBiomass(float dt)
        {
            IsBoosting = false;
            if (!BiomassBoost) return false;
            int growing = GrowingCount;
            if (growing == 0) return false;   // solo larvas esperando comida: no gasta

            var rm = ResourceManager.Instance;
            if (rm == null || !rm.Has(ResourceType.Biomass, 1))
            {
                BiomassBoost = false;
                biomassOwed = 0f;
                EventBus.Publish(new LogMessage(LogCategory.Aviso, Loc.T("log.nursery.noBiomass"), transform));
                return false;
            }

            biomassOwed += dt * growing / Mathf.Max(0.01f, biomassSecondsPerUnit);
            while (biomassOwed >= 1f && rm.TrySpend(ResourceType.Biomass, 1)) biomassOwed -= 1f;
            IsBoosting = true;
            return true;
        }

        // ---------- API ----------
        /// <summary>B12 · Reserva el hueco de un huevo encargado a la reina (cuenta para la capacidad hasta que llega).</summary>
        public void Reserve() => Incoming++;

        /// <summary>
        /// Entra un huevo en la Guardería. Con casta (B12), la larva crecerá sin esperar comida. 'reserved': ya tenía su
        /// hueco (Reserve), que pasa a ser suyo. Devuelve null si la Guardería está llena (sin hueco reservado).
        /// </summary>
        public Brood AddEgg(CasteData caste = null, bool reserved = false)
        {
            if (reserved && Incoming > 0) Incoming--;
            else if (!HasSpace) return null;
            var b = new Brood { Id = nextId++, Stage = BroodStage.Egg, Duration = eggSeconds, Caste = caste };
            brood.Add(b);
            if (logEvents) Debug.Log($"[Nursery] Huevo #{b.Id}" + (caste != null ? $" ({caste.caste})" : ""), this);
            return b;
        }

        /// <summary>
        /// Alimenta una larva y fija su casta. Gasta foodCostToRaise de comida.
        /// Devuelve false si no es una larva sin alimentar o si no hay comida suficiente.
        /// </summary>
        public bool Feed(Brood larva, CasteData caste)
        {
            if (larva == null || caste == null || !larva.NeedsFood) return false;
            var rm = ResourceManager.Instance;
            if (rm == null || !rm.TrySpend(ResourceType.Food, caste.foodCostToRaise)) return false;

            larva.Caste = caste;
            larva.Timer = 0f;
            larva.Duration = larvaSeconds;
            if (logEvents) Debug.Log($"[Nursery] Larva #{larva.Id} alimentada como {caste.caste} (-{caste.foodCostToRaise} comida)", this);
            return true;
        }

        public bool CanAfford(CasteData caste) =>
            caste != null && ResourceManager.Instance != null &&
            ResourceManager.Instance.Has(ResourceType.Food, caste.foodCostToRaise);

        public CasteData GetCaste(CasteType type)
        {
            foreach (var c in castes) if (c != null && c.caste == type) return c;
            return null;
        }

        /// <summary>Aplica el visual de la casta: escala del cuerpo, de la cabeza y tinte.</summary>
        public static void ApplyCasteVisual(Ant ant, CasteData caste)
        {
            if (ant == null || caste == null) return;

            // B9: la hormiga por capas cambia de casta con su cabeza y su mandíbula, sin escalar ni teñir el cuerpo.
            var layered = ant.GetComponent<AntVisual>();
            if (layered != null) { layered.SetCaste(caste); return; }

            var visual = FindChild(ant.transform, "Visual");
            var body = visual != null ? visual : ant.transform;
            body.localScale = Vector3.Scale(body.localScale, Vector3.one * caste.bodyScale);

            var head = FindChild(ant.transform, "Head");
            if (head != null) head.localScale = Vector3.Scale(head.localScale, Vector3.one * caste.headScale);

            foreach (var sr in ant.GetComponentsInChildren<SpriteRenderer>(true))
                sr.color *= caste.tint;
        }

        // ---------- Interno ----------
        private void SetStage(Brood b, BroodStage stage, float duration)
        {
            b.Stage = stage;
            b.Timer = 0f;
            b.Duration = duration;
            b.WaitingFood = 0f;
            if (logEvents) Debug.Log($"[Nursery] #{b.Id} → {stage}", this);
        }

        private void Hatch(Brood b)
        {
            if (antPrefab == null)
            {
                Debug.LogWarning("[Nursery] Falta el prefab de hormiga: la cría se pierde.", this);
                return;
            }

            Vector3 pos = SpawnPosition() + (Vector3)(UnityEngine.Random.insideUnitCircle * spawnSpread);
            pos.z = 0f;
            var ant = Instantiate(antPrefab, pos, Quaternion.identity);

            // Antes de su Start: AntGenome.Start copiará los genes de la reina para esta casta.
            ant.Caste = b.Caste;
            ant.Stats = b.Caste.baseStats;
            ant.Name = NextName();
            if (addGenomeIfMissing && ant.GetComponent<AntGenome>() == null)
                ant.gameObject.AddComponent<AntGenome>(); // su Start copia los genes de la reina para esta casta
            ant.gameObject.name = $"Ant_{ant.Name}";
            ApplyCasteVisual(ant, b.Caste);

            if (logEvents) Debug.Log($"[Nursery] Nace {ant.Name} ({b.Caste.caste})", ant);
        }

        private Vector3 SpawnPosition()
        {
            if (spawnPoint != null) return spawnPoint.position;
            var room = Room.FindBuilt(RoomType.Nursery);
            return room != null ? room.WorkPosition : transform.position;
        }

        // Un nombre no usado en la partida (ni por vivas ni por muertas); agotados, con número romano (Milica II).
        private string NextName()
        {
            var list = nameList != null ? nameList : AntNameList.Default;
            return AntNames.Next(list != null ? LocNames.AntNamePool(list.Names) : null);   // E23: nombres en el idioma actual
        }

        // Misma regla de obreras que el resto de salas (ColonyProduction.onlyCountWorkingAnts incluida).
        private float WorkerPower()
        {
            var room = Room.FindBuilt(RoomType.Nursery);
            var production = ColonyProduction.Instance;
            return room != null && production != null ? production.ComputeWorkPower(room, out _) : 0f;
        }

        private static Transform FindChild(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t != root && t.name == name) return t;
            return null;
        }
    }
}
