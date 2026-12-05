using Myrmutation.Core;
using UnityEngine;

namespace Myrmutation.Ants
{
    /// <summary>
    /// La hormiga como combatiente (B11). Fuerza y primer golpe salen de Ant.Stats (casta + genes).
    /// El forcejeo y los estados (Combatiendo / Huyendo / Herida) van en la segunda PR de B11.
    /// </summary>
    [RequireComponent(typeof(Ant), typeof(Health))]
    public class AntCombatant : MonoBehaviour, ICombatant
    {
        private Ant ant;
        private Health health;

        public float Strength => ant.Stats.strength > 0f ? ant.Stats.strength : 1f;
        public float FirstHitMult => ant.Stats.firstHitMult > 0f ? ant.Stats.firstHitMult : 1f;
        public Health Health => health;
        public bool IsAlive => ant != null && ant.IsAlive && !health.IsDead;
        public CombatSide Side => CombatSide.Colony;

        private void Awake()
        {
            ant = GetComponent<Ant>();
            health = GetComponent<Health>();
        }

        private void OnEnable() => Combatants.Register(this);
        private void OnDisable() => Combatants.Unregister(this);
    }
}
