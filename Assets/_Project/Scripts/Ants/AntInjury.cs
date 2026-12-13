using Myrmutation.Core;
using UnityEngine;
using Myrmutation.Localization;

namespace Myrmutation.Ants
{
    /// <summary>
    /// B11 · Heridas de la hormiga.
    ///  · Herida: vida por debajo de 'woundedThreshold' (50 %) y fuera de combate (ni peleando ni huyendo).
    ///    Va un 30 % más lenta (AntActuator.SpeedMultiplier) y NeedsRecovery se enciende: el cerebro la manda a
    ///    descansar y no la deja volver al trabajo hasta que se cure del todo.
    ///  · Descansando (cualquier hormiga, herida o no) recupera 'healPerSecond' de su vida máxima por segundo.
    ///  · Al herirse lo cuenta en el log: "X está herida".
    /// Tick(dt) es público para los tests de editor (fuera de Play no hay Update).
    /// </summary>
    [RequireComponent(typeof(Ant), typeof(Health))]
    public class AntInjury : MonoBehaviour
    {
        [Tooltip("Por debajo de esta vida (0-1) está herida")]
        [Range(0f, 1f)] [SerializeField] private float woundedThreshold = 0.5f;
        [Tooltip("Fracción de la vida máxima que recupera por segundo mientras descansa (0,05 = de la mitad a llena en 10 s)")]
        [SerializeField] private float healPerSecond = 0.05f;
        [Tooltip("Velocidad mientras está herida (× la normal)")]
        [Range(0.1f, 1f)] [SerializeField] private float woundedSpeed = 0.7f;
        [SerializeField] private bool logWounds = true;

        private Ant ant;
        private Health health;
        private IAntNeeds needs;
        private AntActuator actuator;
        private AntBrain brain;

        public float WoundedThreshold => woundedThreshold;

        /// <summary>Vida por debajo del umbral (esté o no en combate).</summary>
        public bool IsWounded => H != null && !H.IsDead && H.Normalized < woundedThreshold;

        /// <summary>Se hirió fuera de combate y aún no se ha curado del todo: tiene que descansar.</summary>
        public bool NeedsRecovery { get; private set; }

        // Se buscan al usarlos: en los tests de editor no se llama a Awake.
        private Ant A => ant != null ? ant : (ant = GetComponent<Ant>());
        private Health H => health != null ? health : (health = GetComponent<Health>());
        private IAntNeeds Needs
        {
            get
            {
                if (needs == null || (needs is Object o && o == null)) needs = GetComponent<IAntNeeds>();
                return needs;
            }
        }
        private AntActuator Act => actuator != null ? actuator : (actuator = GetComponent<AntActuator>());
        private AntBrain Brain => brain != null ? brain : (brain = GetComponent<AntBrain>());

        /// <summary>Peleando, huyendo o taponando (A17): no cuenta como herida (ni va más lenta).</summary>
        public bool InCombat
        {
            get
            {
                var b = Brain;
                return b != null && !b.IsSuspended && (b.Goal == BrainGoal.Fight || b.Goal == BrainGoal.Flee || b.Goal == BrainGoal.Plug);
            }
        }

        private void Update() => Tick(Time.deltaTime);

        public void Tick(float dt)
        {
            var h = H;
            if (h == null || h.IsDead || A == null || !A.IsAlive) return;
            bool inCombat = InCombat;

            if (!NeedsRecovery && IsWounded && !inCombat)
            {
                NeedsRecovery = true;
                if (logWounds) EventBus.Publish(new LogMessage(LogCategory.Aviso, Loc.T("log.ant.wounded", A.Name), transform));
            }

            var n = Needs;
            if (n != null && n.IsResting && h.Current < h.Max) h.Heal(healPerSecond * h.Max * dt);

            if (NeedsRecovery && h.Current >= h.Max - 0.001f) NeedsRecovery = false;

            var act = Act;
            if (act != null) act.SpeedMultiplier = IsWounded && !inCombat ? woundedSpeed : 1f;
        }
    }
}
