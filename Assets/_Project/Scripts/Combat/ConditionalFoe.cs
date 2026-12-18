using Myrmutation.Ants;
using Myrmutation.Core;
using Myrmutation.Genetics;
using UnityEngine;

namespace Myrmutation.Combat
{
    /// <summary>
    /// D15 · Un enemigo que no siempre es una amenaza (la mosca parásita). Una araña es siempre enemiga: todas las hormigas
    /// huyen de ella o acuden a pelear. La mosca no: volando solo la molesta la Glándula ácida, y posada solo la atacan las
    /// defensoras cuando el jugador la marca. Un enemigo que implemente esto decide, para cada hormiga, si cuenta como enemigo
    /// (IsFoeFor) y si se le puede forcejear (CanBeBrawled: volando no se la alcanza).
    /// </summary>
    public interface IConditionalFoe
    {
        /// <summary>¿'who' tiene que tratarlo como enemigo (acudir, huir, atacarlo)?</summary>
        bool IsFoeFor(ICombatant who);
        /// <summary>¿Se le puede quitar vida en el forcejeo (Brawl)? El ácido da igual: su gota vuela.</summary>
        bool CanBeBrawled { get; }
    }

    /// <summary>
    /// D15 · Un enemigo al que la gota de ácido (AcidProjectile) le hace siempre el mismo daño, sea quien sea quien dispare
    /// (la mosca parásita: 2). Sin esto, la gota hace fuerza × 3.
    /// </summary>
    public interface IFixedAcidDamage
    {
        float AcidDamage { get; }
    }

    /// <summary>Consultas de combate que respetan IConditionalFoe. AntSensor y Brawl las usan.</summary>
    public static class Foes
    {
        /// <summary>¿'who' tiene que contar a 'other' como enemigo? Lo normal (cualquier combatiente) es que sí.</summary>
        public static bool IsFoe(ICombatant who, ICombatant other)
        {
            if (other == null) return false;
            if (other is IConditionalFoe conditional) return conditional.IsFoeFor(who);
            return true;
        }

        /// <summary>¿Se puede forcejear con él? Lo normal es que sí.</summary>
        public static bool CanBrawl(ICombatant target) => !(target is IConditionalFoe conditional) || conditional.CanBeBrawled;

        /// <summary>
        /// Como Combatants.NearestEnemy (el enemigo vivo más cercano dentro de 'radius'), pero saltándose a los que 'from'
        /// no tiene que tratar como enemigos.
        /// </summary>
        public static ICombatant NearestEnemy(ICombatant from, float radius)
        {
            ICombatant best = null;
            float bestSq = radius * radius;
            Vector3 p = from.transform.position;
            foreach (var c in Combatants.All)
            {
                if (c == null || c == from || c.Side == from.Side || !c.IsAlive) continue;
                float d = (c.transform.position - p).sqrMagnitude;
                if (d > bestSq || !IsFoe(from, c)) continue;
                bestSq = d;
                best = c;
            }
            return best;
        }

        /// <summary>La hormiga tiene el gen Glándula ácida.</summary>
        public static bool HasAcid(ICombatant who)
        {
            var ant = who != null ? who.gameObject.GetComponent<Ant>() : null;
            return ant != null && GeneQuery.HasTag(ant, AcidGland.Tag);
        }

        /// <summary>La hormiga acude sola a pelear (Mayor o con gen de combate).</summary>
        public static bool IsDefender(ICombatant who)
        {
            var combatant = who != null ? who.gameObject.GetComponent<AntCombatant>() : null;
            return combatant != null && combatant.IsDefender;
        }
    }
}
