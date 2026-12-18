using System.Collections.Generic;
using Myrmutation.Core;
using Myrmutation.Core.Data;
using Myrmutation.Localization;
using UnityEngine;

namespace Myrmutation.Colony
{
    /// <summary>
    /// D2 · La reina pone los huevos. Va en la hormiga reina (Ant con Is Queen marcado), junto a QueenGenome (C2).
    ///
    /// B12 · Ya no pone sola: el jugador elige casta en la Guardería (NurseryUI → OrderEgg) y entonces la reina pone
    /// un huevo de esa casta en la Sala Real, a su lado. Una obrera lo lleva a la Guardería (BroodTransport).
    /// - Al encargarlo se paga todo: eggFoodCost + el coste de criar la casta (CasteData.foodCostToRaise), y se reserva
    ///   su hueco en la Guardería (cuenta para la capacidad aunque aún no haya llegado).
    /// - Los encargos van en cola: pone uno en cuanto puede y luego uno cada layIntervalSeconds.
    /// </summary>
    [RequireComponent(typeof(Ant))]
    public class Queen : MonoBehaviour
    {
        public enum LayBlock { None, Dead, NoNursery, NurseryFull, NoFood, Winter }

        /// <summary>La reina de la partida (la primera que despierta).</summary>
        public static Queen Current { get; private set; }

        [Tooltip("Segundos entre un huevo y el siguiente cuando hay varios encargados")]
        [SerializeField] private float layIntervalSeconds = 15f;
        [Tooltip("Comida que cuesta cada huevo (se suma al coste de criar la casta)")]
        [SerializeField] private int eggFoodCost = 2;
        [Tooltip("Solo pone huevos si hay una Guardería construida")]
        [SerializeField] private bool requireBuiltNursery = true;
        [Tooltip("No pone huevos en invierno")]
        [SerializeField] private bool stopInWinter = false;
        [Tooltip("Vacío: usa Nursery.Instance")]
        [SerializeField] private Nursery nursery;
        [Tooltip("B12 · Distancia (u) a la que deja el huevo, delante de ella")]
        [SerializeField] private float eggOffset = 0.35f;

        private Ant ant;
        private float timer;
        private readonly Queue<CasteData> orders = new Queue<CasteData>();

        public float LayProgress01 => Mathf.Clamp01(timer / Mathf.Max(0.01f, layIntervalSeconds));
        /// <summary>Por qué no se puede encargar un huevo ahora mismo (None = se puede).</summary>
        public LayBlock Blocked { get; private set; }
        public int EggFoodCost => eggFoodCost;
        /// <summary>Huevos encargados que aún no ha puesto.</summary>
        public int PendingOrders => orders.Count;
        /// <summary>Huevos encargados en toda la partida (el tutorial mira si ya se ha elegido casta).</summary>
        public int OrdersPlaced { get; private set; }

        /// <summary>Comida que cuesta encargar un huevo de esa casta: el huevo + criar la casta.</summary>
        public int OrderCost(CasteData caste) => eggFoodCost + (caste != null ? caste.foodCostToRaise : 0);

        private void Awake()
        {
            ant = GetComponent<Ant>();
            if (Current == null) Current = this;
            timer = layIntervalSeconds;   // el primer huevo, en cuanto se encargue
        }

        private void OnDestroy() { if (Current == this) Current = null; }

        private void Start()
        {
            if (!ant.IsQueen)
                Debug.LogWarning("[Queen] Esta hormiga no tiene marcado Is Queen.", this);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Tick(dt);
        }

        private void Tick(float dt)
        {
            timer = Mathf.Min(timer + dt, layIntervalSeconds);
            Blocked = Check(null);
            if (orders.Count == 0 || timer < layIntervalSeconds) return;
            if (ant == null || !ant.IsAlive) return;
            Lay(orders.Dequeue());
            timer = 0f;
        }

        // ================= API (NurseryUI) =================

        /// <summary>¿Se puede encargar ya un huevo de esa casta? (Guardería, hueco, comida, estación).</summary>
        public bool CanOrder(CasteData caste) => caste != null && Check(caste) == LayBlock.None;

        /// <summary>
        /// El jugador elige casta: paga el huevo y la cría, reserva el hueco en la Guardería y lo pone en la cola.
        /// False si no se puede (Blocked dice por qué).
        /// </summary>
        public bool OrderEgg(CasteData caste)
        {
            if (caste == null) return false;
            Blocked = Check(caste);
            if (Blocked != LayBlock.None) return false;
            if (!ResourceManager.Instance.TrySpend(ResourceType.Food, OrderCost(caste))) { Blocked = LayBlock.NoFood; return false; }
            Nest.Reserve();
            orders.Enqueue(caste);
            OrdersPlaced++;
            return true;
        }

        // ================= INTERNO =================

        private Nursery Nest => nursery != null ? nursery : Nursery.Instance;

        private void Lay(CasteData caste)
        {
            Vector3 pos = transform.position + Vector3.right * eggOffset;
            var transport = BroodTransport.Instance;
            Transform focus = transform;
            if (transport != null) focus = transport.Lay(caste, pos);
            else if (Nest != null) Nest.AddEgg(caste, reserved: true);   // sin transporte: directo a la Guardería, como antes
            EventBus.Publish(new LogMessage(LogCategory.Info, Loc.T("log.queen.laidEgg", caste.LocName()), focus));
        }

        private LayBlock Check(CasteData caste)
        {
            if (ant == null || !ant.IsAlive) return LayBlock.Dead;
            if (Nest == null || (requireBuiltNursery && Room.FindBuilt(RoomType.Nursery) == null)) return LayBlock.NoNursery;
            if (!Nest.HasSpace) return LayBlock.NurseryFull;
            if (stopInWinter && GameManager.Instance != null && GameManager.Instance.CurrentSeason == Season.Winter) return LayBlock.Winter;
            int cost = caste != null ? OrderCost(caste) : eggFoodCost;
            if (ResourceManager.Instance == null || !ResourceManager.Instance.Has(ResourceType.Food, cost)) return LayBlock.NoFood;
            return LayBlock.None;
        }
    }
}
