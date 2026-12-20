using System;
using System.Collections.Generic;
using Myrmutation.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Myrmutation.Combat
{
    /// <summary>
    /// B11 · Forcejeo automático. Sin proyectiles ni físicas: quien ataca a alguien que tiene al alcance
    /// (Reach) le quita su Strength cada HitInterval segundos. El primer golpe de cada forcejeo va por FirstHitMult
    /// (Glándula ácida). El daño recibido lo multiplica Health (damageTakenMult: Coraza).
    ///
    /// Cada ataque va en un sentido: si A ataca a B, B solo devuelve los golpes si también llama a Engage(B, A).
    /// Las hormigas lo hacen solas (AntBrain, objetivo Fight). Los invasores (D13) llaman a Engage al llegar.
    ///
    /// Uso:  Brawl.Engage(yo, rival) · Brawl.Disengage(yo) · Brawl.TargetOf(yo) · Brawl.AttackersOf(alguien)
    /// Evento Hit (atacante, víctima, daño bruto): para el veneno del Aguijón (C12), sonidos, partículas…
    /// Avanza con Time.deltaTime (respeta la pausa y x1/x2/x3) gracias a un BrawlRunner que se crea solo.
    /// </summary>
    public static class Brawl
    {
        /// <summary>Distancia máxima (unidades) para golpear.</summary>
        public static float Reach = 0.45f;
        /// <summary>Segundos entre golpes ("cada segundo").</summary>
        public static float HitInterval = 1f;

        /// <summary>(atacante, víctima, daño bruto antes de damageTakenMult).</summary>
        public static event Action<ICombatant, ICombatant, float> Hit;

        private class Engagement
        {
            public ICombatant Attacker;
            public ICombatant Target;
            public float Timer;          // golpea cuando llega a 0 (el primero, nada más tocarse)
            public bool FirstHitDone;
        }

        private static readonly List<Engagement> engagements = new List<Engagement>();
        private static readonly List<Engagement> snapshot = new List<Engagement>();

        public static int Count => engagements.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { engagements.Clear(); Hit = null; }

        // ================= API =================

        /// <summary>'attacker' empieza (o sigue) a atacar a 'target'. Si atacaba a otro, lo cambia.</summary>
        public static void Engage(ICombatant attacker, ICombatant target)
        {
            if (!IsAlive(attacker) || !IsAlive(target) || attacker == target) return;
            if (!Foes.CanBrawl(target)) return;   // D15: a la mosca que vuela no se la alcanza (solo el ácido)
            var e = Find(attacker);
            if (e != null)
            {
                if (e.Target == target) return;
                engagements.Remove(e);
            }
            engagements.Add(new Engagement { Attacker = attacker, Target = target });
            if (Application.isPlaying) BrawlRunner.Ensure();
        }

        /// <summary>Deja de atacar (no afecta a quien le ataque a él). Llamarla de más es seguro.</summary>
        public static void Disengage(ICombatant attacker)
        {
            var e = Find(attacker);
            if (e != null) engagements.Remove(e);
        }

        /// <summary>Quita todo lo que tenga que ver con 'c' (al morir o desaparecer).</summary>
        public static void Forget(ICombatant c) => engagements.RemoveAll(e => e.Attacker == c || e.Target == c);

        public static ICombatant TargetOf(ICombatant attacker) => Find(attacker)?.Target;

        public static int AttackersOf(ICombatant target)
        {
            int n = 0;
            foreach (var e in engagements) if (e.Target == target && IsAlive(e.Attacker)) n++;
            return n;
        }

        /// <summary>El que le ataca más cerca (o null).</summary>
        public static ICombatant NearestAttacker(ICombatant target)
        {
            ICombatant best = null;
            float bestSq = float.MaxValue;
            Vector3 p = target.transform.position;
            foreach (var e in engagements)
            {
                if (e.Target != target || !IsAlive(e.Attacker)) continue;
                float d = (e.Attacker.transform.position - p).sqrMagnitude;
                if (d < bestSq) { bestSq = d; best = e.Attacker; }
            }
            return best;
        }

        /// <summary>Ataca o le atacan.</summary>
        public static bool IsInBrawl(ICombatant c) => TargetOf(c) != null || AttackersOf(c) > 0;

        /// <summary>Vivo y sin destruir (también sirve con objetos de Unity ya destruidos).</summary>
        public static bool IsAlive(ICombatant c)
        {
            if (c == null || (c is Object o && o == null)) return false;
            var h = c.Health;
            return c.IsAlive && h != null && !h.IsDead;
        }

        public static bool InReach(ICombatant a, ICombatant b) =>
            ((Vector2)(a.transform.position - b.transform.position)).sqrMagnitude <= Reach * Reach;

        /// <summary>Avanza el forcejeo. La llama BrawlRunner cada frame; los tests, a mano.</summary>
        public static void Tick(float dt)
        {
            // Copia: un golpe puede matar y quien escuche la muerte puede llamar a Engage/Disengage.
            snapshot.Clear();
            snapshot.AddRange(engagements);
            foreach (var e in snapshot)
            {
                if (!engagements.Contains(e)) continue;
                if (!IsAlive(e.Attacker) || !IsAlive(e.Target)) { engagements.Remove(e); continue; }
                if (!Foes.CanBrawl(e.Target)) { engagements.Remove(e); continue; }   // D15: despegó mientras la atacaban

                if (e.Timer > 0f) e.Timer -= dt;
                if (e.Timer > 0f) continue;
                if (!InReach(e.Attacker, e.Target)) { e.Timer = 0f; continue; }   // en cuanto se toquen, golpe

                float mult = e.FirstHitDone ? 1f : Mathf.Max(0f, e.Attacker.FirstHitMult);
                float damage = Mathf.Max(0f, e.Attacker.Strength) * mult;
                e.FirstHitDone = true;
                e.Timer += HitInterval;

                e.Target.Health.TakeDamage(damage, e.Attacker.gameObject);
                Hit?.Invoke(e.Attacker, e.Target, damage);
            }
            engagements.RemoveAll(e => !IsAlive(e.Attacker) || !IsAlive(e.Target));
        }

        /// <summary>Borra todos los forcejeos (tests).</summary>
        public static void Clear() => engagements.Clear();

        private static Engagement Find(ICombatant attacker)
        {
            foreach (var e in engagements) if (e.Attacker == attacker) return e;
            return null;
        }
    }
}
