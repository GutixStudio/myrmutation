using System.Collections.Generic;
using Myrmutation.Combat;
using Myrmutation.Core;
using UnityEngine;

namespace Myrmutation.Genetics
{
    /// <summary>
    /// Veneno del gen Aguijón venenoso (C12). Después de cada golpe de un forcejeo, el rival pierde
    /// DamagePerSecond de vida por segundo durante Duration segundos, AUNQUE ELLA HUYA (el veneno no
    /// depende de que sigan peleando). Un golpe nuevo reinicia la cuenta; no se acumula.
    ///
    /// No hace falta colocar nada en ninguna escena: escucha Brawl.Hit (B11) desde el arranque y usa un
    /// objeto oculto (VenomRunner) para contar el tiempo. Usa Time.deltaTime: respeta la pausa y la
    /// velocidad del juego. El daño pasa por Health.TakeDamage, así que respeta la Coraza del rival.
    /// </summary>
    public static class Venom
    {
        /// <summary>behaviorTag del gen (el de la lista de defensoras de B11).</summary>
        public const string Tag = "Aguijon";
        /// <summary>También vale este nombre (el que decía la issue).</summary>
        public const string AltTag = "Veneno";

        /// <summary>Vida que pierde el rival cada segundo.</summary>
        public static float DamagePerSecond = 1f;
        /// <summary>Segundos que dura el veneno tras cada golpe.</summary>
        public static float Duration = 5f;

        private const float TickInterval = 1f;

        private class Poison
        {
            public Health Target;
            public GameObject Source;
            public float NextTick;
            public int TicksLeft;
        }

        private static readonly Dictionary<Health, Poison> Active = new Dictionary<Health, Poison>();
        private static readonly List<Health> Done = new List<Health>();
        private static VenomRunner runner;

        public static int ActiveCount => Active.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Active.Clear();
            if (runner != null) Object.DestroyImmediate(runner.gameObject);
            runner = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            Brawl.Hit -= OnHit;   // por si ya estaba suscrito (Play sin recargar el dominio)
            Brawl.Hit += OnHit;
        }

        private static void OnHit(ICombatant attacker, ICombatant target, float damage)
        {
            if (attacker == null || target == null || target.Health == null) return;
            if (!attacker.IsAlive || attacker.Side == target.Side || target.Health.IsDead) return;
            if (!attacker.gameObject.TryGetComponent<Ant>(out var ant)) return;
            if (!GeneQuery.HasTag(ant, Tag) && !GeneQuery.HasTag(ant, AltTag)) return;
            Apply(target.Health, attacker.gameObject);
        }

        /// <summary>Envenena a un rival (o reinicia su cuenta si ya lo estaba).</summary>
        public static void Apply(Health target, GameObject source)
        {
            if (target == null || target.IsDead) return;
            int ticks = Mathf.Max(1, Mathf.RoundToInt(Duration / TickInterval));

            if (Active.TryGetValue(target, out var p))
            {
                p.TicksLeft = ticks;
                p.Source = source;
                return;
            }

            Active[target] = new Poison { Target = target, Source = source, NextTick = TickInterval, TicksLeft = ticks };
            EnsureRunner();
        }

        /// <summary>Lo llama VenomRunner cada frame.</summary>
        internal static void Tick(float dt)
        {
            if (Active.Count == 0) return;
            Done.Clear();

            foreach (var kv in Active)
            {
                var p = kv.Value;
                if (p.Target == null || p.Target.IsDead) { Done.Add(kv.Key); continue; }

                p.NextTick -= dt;
                if (p.NextTick > 0f) continue;

                p.NextTick += TickInterval;
                p.Target.TakeDamage(DamagePerSecond, p.Source != null ? p.Source : null);
                p.TicksLeft--;
                if (p.TicksLeft <= 0 || p.Target.IsDead) Done.Add(kv.Key);
            }

            foreach (var h in Done) Active.Remove(h);
        }

        private static void EnsureRunner()
        {
            if (runner != null) return;
            var go = new GameObject("[VenomRunner]") { hideFlags = HideFlags.HideAndDontSave };
            runner = go.AddComponent<VenomRunner>();
        }
    }
}
