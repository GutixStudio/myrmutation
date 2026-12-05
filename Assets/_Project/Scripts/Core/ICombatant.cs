using System.Collections.Generic;
using UnityEngine;

namespace Myrmutation.Core
{
    /// <summary>
    /// Algo que puede forcejear: hormigas (AntCombatant) e invasores (arañas de D13). Contrato de B11.
    /// El forcejeo: cada segundo, cada uno hace al rival rival.Health.TakeDamage(Strength, gameObject)
    /// (el primer golpe x FirstHitMult). Sin proyectiles ni físicas.
    /// </summary>
    public interface ICombatant
    {
        /// <summary>Daño por segundo que hace en el forcejeo.</summary>
        float Strength { get; }
        /// <summary>Multiplicador del primer golpe de cada forcejeo (1 = normal; Glándula ácida = 3).</summary>
        float FirstHitMult { get; }
        Health Health { get; }
        bool IsAlive { get; }
        /// <summary>Bando: solo se pelea contra el bando contrario.</summary>
        CombatSide Side { get; }
        // Lo cumplen todos los MonoBehaviour: sirve para saber dónde está.
        Transform transform { get; }
        GameObject gameObject { get; }
    }

    /// <summary>Registro de combatientes vivos. Cada implementación se apunta en OnEnable y se borra en OnDisable.</summary>
    public static class Combatants
    {
        public static readonly List<ICombatant> All = new List<ICombatant>();

        public static void Register(ICombatant c) { if (c != null && !All.Contains(c)) All.Add(c); }
        public static void Unregister(ICombatant c) => All.Remove(c);

        /// <summary>El enemigo vivo más cercano a 'from' dentro de 'radius' (o null).</summary>
        public static ICombatant NearestEnemy(ICombatant from, float radius)
        {
            ICombatant best = null;
            float bestSq = radius * radius;
            Vector3 p = from.transform.position;
            foreach (var c in All)
            {
                if (c == null || c == from || c.Side == from.Side || !c.IsAlive) continue;
                float d = (c.transform.position - p).sqrMagnitude;
                if (d <= bestSq) { bestSq = d; best = c; }
            }
            return best;
        }
    }
}
