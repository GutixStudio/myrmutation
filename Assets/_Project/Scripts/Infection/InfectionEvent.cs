using System.Collections.Generic;
using Myrmutation.Ants;
using Myrmutation.Core;
using Myrmutation.Economy;
using Myrmutation.Expedition;
using Myrmutation.Genetics;
using UnityEngine;

namespace Myrmutation.Infection
{
    /// <summary>
    /// D14 · Evento Ophiocordyceps (el parásito zombi; al jugador se le dice «parásito» o «infección», nunca «hongo»). Segundo evento con estado propio, sin combate.
    ///
    /// - Una vez por partida: a partir del día 'firstDay' (6) y nunca en invierno, la primera expedición que vuelve
    ///   (con probabilidad 'chancePerReturn' cada vuelta) trae a una de sus hormigas Infectada (AntInfection).
    /// - Infectada: contagia a las de su sala (20 % cada 10 s; −70 % con el gen Higienista) y a los 60 s abandona el
    ///   nido y muere fuera.
    /// - Panel de la infectada (AntPanelAction):
    ///     · "Expulsar": sale por la entrada y no vuelve.
    ///     · "Al Festín": luego se toca la hormiga que se la come → biomasa y tara segura para ella (FeastSystem).
    ///       La reina no se la puede comer.
    /// - El gen Higienista viene de la presa Acromyrmex (se limpia con antibiótico), en el Prey Pool de las expediciones.
    /// - Todo sale en el registro.
    ///
    /// Va en la escena Game, en el objeto de los sistemas (uno solo). Usa tiempo de juego.
    /// </summary>
    public class InfectionEvent : MonoBehaviour
    {
        public static InfectionEvent Instance { get; private set; }

        public const string ExpelLabel = "Expulsar";
        public const string FeastLabel = "Al Festín";

        [Header("Cuándo")]
        [Tooltip("Primer día en que puede pasar")]
        [SerializeField] private int firstDay = 6;
        [Tooltip("Probabilidad de que una expedición que vuelve (desde firstDay, fuera del invierno) traiga el parásito")]
        [Range(0f, 1f)] [SerializeField] private float chancePerReturn = 0.5f;

        [Header("Infección")]
        [SerializeField] private AntInfection.Settings settings = new AntInfection.Settings();

        [Header("Arte (F21, opcional)")]
        [Tooltip("Tallo del parásito en la cabeza. Vacío: placeholder dibujado por código")]
        [SerializeField] private Sprite overlaySprite;

        [Header("Debug")]
        [SerializeField] private bool logDebug = false;

        private Ant feastVictim;          // esperando a que se toque la hormiga que se la come
        private Ant pendingEater, pendingVictim;

        /// <summary>Ya ha pasado esta partida.</summary>
        public bool Happened { get; private set; }
        public AntInfection.Settings Settings => settings;
        public bool IsChoosingEater => feastVictim != null;

        // ================= CICLO =================

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            if (overlaySprite != null) FungusOverlay.OverrideSprite = overlaySprite;
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void OnEnable()
        {
            EventBus.Subscribe<ExpeditionReturned>(OnExpeditionReturned);
            EventBus.Subscribe<AntSelected>(OnAntSelected);
            EventBus.Subscribe<AntDied>(OnAntDied);
            AntPanelAction.Register(ExpelLabel, CanAct, Expel);
            AntPanelAction.Register(FeastLabel, CanFeast, StartFeast);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<ExpeditionReturned>(OnExpeditionReturned);
            EventBus.Unsubscribe<AntSelected>(OnAntSelected);
            EventBus.Unsubscribe<AntDied>(OnAntDied);
            AntPanelAction.Unregister(ExpelLabel);
            AntPanelAction.Unregister(FeastLabel);
            feastVictim = pendingEater = pendingVictim = null;
        }

        // ================= EL EVENTO =================

        private void OnExpeditionReturned(ExpeditionReturned e)
        {
            if (Happened || e.Ants == null || e.Ants.Count == 0) return;
            var gm = GameManager.Instance;
            if (gm != null && gm.Day < firstDay) return;
            if (SeasonRules.IsWinter) return;
            if (Random.value >= chancePerReturn) return;

            var candidates = new List<Ant>();
            foreach (var a in e.Ants) if (a != null && a.IsAlive && !a.IsQueen) candidates.Add(a);
            if (candidates.Count == 0) return;
            InfectNow(candidates[Random.Range(0, candidates.Count)]);
        }

        /// <summary>Infecta a esta hormiga como si volviera de expedición (también para pruebas).</summary>
        public bool InfectNow(Ant ant)
        {
            var inf = AntInfection.Infect(ant, settings,
                "vuelve de la expedición infectada por un parásito (Ophiocordyceps): expúlsala o llévala al Festín antes de que contagie a su sala");
            if (inf == null) return false;
            Happened = true;
            return true;
        }

        [ContextMenu("Infectar a una hormiga al azar (pruebas)")]
        private void InfectRandom()
        {
            var pool = new List<Ant>();
            foreach (var a in Ant.All) if (a != null && a.IsAlive && !a.IsQueen && !AntInfection.IsInfected(a)) pool.Add(a);
            if (pool.Count > 0) InfectNow(pool[Random.Range(0, pool.Count)]);
        }

        // ================= PANEL: EXPULSAR =================

        private static bool CanAct(Ant ant) =>
            ant != null && ant.IsAlive && ant.TryGetComponent<AntInfection>(out var inf) && !inf.IsLeaving;

        private void Expel(Ant ant)
        {
            if (!ant.TryGetComponent<AntInfection>(out var inf)) return;
            if (feastVictim == ant) feastVictim = null;
            inf.Expel();
        }

        // ================= PANEL: AL FESTÍN =================

        private bool CanFeast(Ant ant)
        {
            var feast = FeastSystem.Instance;
            return CanAct(ant) && feast != null && feast.FeastAvailable;
        }

        private void StartFeast(Ant ant)
        {
            if (feastVictim == ant) { feastVictim = null; Log(LogCategory.Info, "Festín cancelado"); return; }
            feastVictim = ant;
            Log(LogCategory.Info, $"Toca la hormiga que se va a comer a {ant.Name} (la reina no puede). Tocar en vacío cancela.", ant.transform);
        }

        private void OnAntSelected(AntSelected e)
        {
            if (feastVictim == null) return;
            if (e.Ant == null) { feastVictim = null; Log(LogCategory.Info, "Festín cancelado"); return; }
            if (e.Ant == feastVictim) return;

            var victim = feastVictim;
            feastVictim = null;
            var feast = FeastSystem.Instance;
            if (feast == null || !feast.CanDevour(e.Ant, victim))
            {
                Log(LogCategory.Info, e.Ant.IsQueen ? "La reina no se come a una hormiga infectada" : $"{e.Ant.Name} no puede comérsela");
                return;
            }
            // Se come en LateUpdate: así no se mata a nadie en mitad de la selección (igual que FeastSystem).
            pendingEater = e.Ant;
            pendingVictim = victim;
        }

        private void LateUpdate()
        {
            if (pendingVictim == null) return;
            var eater = pendingEater;
            var victim = pendingVictim;
            pendingEater = pendingVictim = null;

            var feast = FeastSystem.Instance;
            if (feast != null && feast.TryDevour(eater, victim) && eater != null && eater.IsAlive && AntSelection.Instance != null)
                AntSelection.Instance.Select(eater);
        }

        private void OnAntDied(AntDied e)
        {
            if (e.Ant == feastVictim) feastVictim = null;
        }

        private void Log(LogCategory c, string text, Transform focus = null)
        {
            if (logDebug) Debug.Log($"[Infección] {text}", this);
            EventBus.Publish(new LogMessage(c, text, focus));
        }
    }
}
