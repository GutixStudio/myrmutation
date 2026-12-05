using System;
using Myrmutation.Core.Data;
using UnityEngine;

namespace Myrmutation.Core
{
    /// <summary>
    /// Vida de cualquier combatiente (hormigas e invasores). Contrato de B11: no cambiar firmas sin avisar.
    /// - En una hormiga, Max y damageTakenMult salen de Ant.Stats (casta + genes), así los genes los tocan.
    /// - En un invasor (sin Ant), salen de los campos del inspector.
    /// TakeDamage recibe el daño BRUTO: aquí se aplica damageTakenMult, así cualquier fuente (forcejeo, veneno…) lo respeta.
    /// Al llegar a 0: lanza Died y, si es una hormiga, Ant.Kill(DeathCause.Combat) (log, cadáver y contador como siempre).
    /// </summary>
    [DisallowMultipleComponent]
    public class Health : MonoBehaviour
    {
        [Tooltip("Vida máxima si NO hay componente Ant (invasores). En hormigas manda Ant.Stats.maxHealth.")]
        [SerializeField] private float maxHealth = 10f;
        [Tooltip("Multiplicador de daño recibido si NO hay componente Ant. En hormigas manda Ant.Stats.damageTakenMult.")]
        [SerializeField] private float damageTakenMult = 1f;

        /// <summary>(quién, daño real ya multiplicado, quién lo causó — puede ser null).</summary>
        public event Action<Health, float, GameObject> Damaged;
        /// <summary>(quién, quién lo mató — puede ser null). Se lanza una sola vez.</summary>
        public event Action<Health, GameObject> Died;

        private Ant ant;
        private float current;
        private bool initialized;

        public float Max
        {
            get
            {
                if (ant != null && ant.Stats.maxHealth > 0f) return ant.Stats.maxHealth;
                return Mathf.Max(0.01f, maxHealth);
            }
        }

        public float Current { get { EnsureInit(); return current; } }
        public float Normalized => Max > 0f ? Current / Max : 0f;
        public bool IsDead { get; private set; }

        public float DamageTakenMult
        {
            get
            {
                if (ant != null && ant.Stats.damageTakenMult > 0f) return ant.Stats.damageTakenMult;
                return damageTakenMult > 0f ? damageTakenMult : 1f;
            }
        }

        private void Awake() => ant = GetComponent<Ant>();

        /// <summary>Fija los valores de un invasor (o de un test) desde código. En hormigas mandan los Stats.</summary>
        public void Configure(float max, float takenMult = 1f)
        {
            maxHealth = Mathf.Max(0.01f, max);
            damageTakenMult = takenMult > 0f ? takenMult : 1f;
            initialized = true;
            IsDead = false;
            current = Max;
        }

        // Start va después de que AntGenome (orden 10) calcule los Stats con los genes: la vida empieza llena con el Max bueno.
        private void Start() => EnsureInit();

        private void EnsureInit()
        {
            if (initialized) return;
            initialized = true;
            current = Max;
        }

        /// <summary>Quita vida. amount es el daño bruto; se multiplica por DamageTakenMult.</summary>
        public void TakeDamage(float amount, GameObject source)
        {
            EnsureInit();
            if (IsDead || amount <= 0f) return;
            float dealt = amount * DamageTakenMult;
            current = Mathf.Max(0f, current - dealt);
            Damaged?.Invoke(this, dealt, source);
            if (current <= 0f) Die(source);
        }

        /// <summary>Cura (sin pasar de Max).</summary>
        public void Heal(float amount)
        {
            EnsureInit();
            if (IsDead || amount <= 0f) return;
            current = Mathf.Min(Max, current + amount);
        }

        /// <summary>Si los genes bajan el Max (p. ej. Frágil), que Current no se quede por encima.</summary>
        private void LateUpdate()
        {
            if (initialized && current > Max) current = Max;
        }

        private void Die(GameObject source)
        {
            if (IsDead) return;
            IsDead = true;
            Died?.Invoke(this, source);
            if (ant != null) ant.Kill(DeathCause.Combat);
        }
    }
}
