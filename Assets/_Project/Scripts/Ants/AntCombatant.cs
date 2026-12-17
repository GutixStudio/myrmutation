using Myrmutation.Combat;
using Myrmutation.Core;
using UnityEngine;

namespace Myrmutation.Ants
{
    /// <summary>
    /// La hormiga como combatiente (B11). Fuerza y primer golpe salen de Ant.Stats (casta + genes).
    /// IsDefender: acude sola a pelear (Mayor, o con un gen de combate). Las demás huyen de los invasores.
    /// Quien decide pelear o huir es AntBrain; el forcejeo lo hace Brawl.
    /// </summary>
    [RequireComponent(typeof(Ant), typeof(Health))]
    public class AntCombatant : MonoBehaviour, ICombatant
    {
        [Tooltip("behaviorTag de los genes que hacen que una Menor o una Media también acuda a pelear (C12). " +
                 "Si C12 usa otros nombres, cambiadlos aquí. El de la Glándula ácida (\"Acido\", C14) cuenta siempre, esté o no en esta lista.")]
        [SerializeField] private string[] defenderGeneTags = { "Coraza", "Aguijon", "Acido", "GlandulaAcida", "Radar" };

        private Ant ant;
        private Health health;

        public float Strength => ant.Stats.strength > 0f ? ant.Stats.strength : 1f;
        public float FirstHitMult => ant.Stats.firstHitMult > 0f ? ant.Stats.firstHitMult : 1f;
        public Health Health => health;
        public bool IsAlive => ant != null && ant.IsAlive && health != null && !health.IsDead;
        public CombatSide Side => CombatSide.Colony;

        /// <summary>Acude sola a pelear: Mayor o con gen de combate. La reina nunca.</summary>
        public bool IsDefender
        {
            get
            {
                if (ant == null || ant.IsQueen) return false;
                if (ant.Caste != null && ant.Caste.caste == CasteType.Major) return true;
                foreach (var g in ant.Genes)
                {
                    if (g == null || string.IsNullOrEmpty(g.behaviorTag)) continue;
                    // C14: la lista de arriba está guardada en el prefab (no se actualiza sola al cambiar el código).
                    if (string.Equals(g.behaviorTag, AcidGland.Tag, System.StringComparison.OrdinalIgnoreCase)) return true;
                    foreach (var tag in defenderGeneTags)
                        if (string.Equals(g.behaviorTag, tag, System.StringComparison.OrdinalIgnoreCase)) return true;
                }
                return false;
            }
        }

        private void Awake()
        {
            ant = GetComponent<Ant>();
            health = GetComponent<Health>();
        }

        private void OnEnable() => Combatants.Register(this);

        private void OnDisable()
        {
            Combatants.Unregister(this);
            Brawl.Forget(this);
        }
    }
}
