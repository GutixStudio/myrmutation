using System;
using System.Collections.Generic;
using Myrmutation.Ants;
using Myrmutation.Building;
using Myrmutation.Core;
using Myrmutation.Genetics;
using UnityEngine;

namespace Myrmutation.Combat
{
    /// <summary>
    /// C14 · Glándula ácida: la hormiga escupe ácido de verdad. Está activa si la hormiga tiene un gen con behaviorTag
    /// "Acido". La crea AntBrain al llegar a combatir con ese gen (no hace falta tocar escenas ni prefabs).
    ///
    /// Dispara (TryFire) cuando AntBrain, en su objetivo Combate, lo pide y se cumple TODO:
    ///  · el rival está entre minRangeCells y maxRangeCells casillas (más cerca, forcejea; más lejos, se acerca);
    ///  · no está recargando (reloadSeconds);
    ///  · hay línea de visión libre: el segmento hasta el rival solo cruza casillas abiertas (AcidSight).
    /// Apunta a la POSICIÓN PREVISTA del rival (dónde estará cuando llegue la gota, según su velocidad), así que contra una
    /// araña que camina acierta, y puede fallar si ella cambia de rumbo. La gota (AcidProjectile) vuela en línea recta a
    /// projectileSpeed u/s y hace strength × damageMultiplier al dar a menos de impactRadius.
    ///
    /// La recarga cuenta con Time.deltaTime: respeta la pausa y ×2/×3.
    /// Eventos para el sonido de E24: Spat (al escupir) y AcidProjectile.Landed (al impactar).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Ant))]
    public class AcidGland : MonoBehaviour
    {
        /// <summary>behaviorTag del gen Glándula ácida.</summary>
        public const string Tag = "Acido";

        public enum Check { Ok, NoGene, Recharging, TooClose, TooFar, NoLineOfSight }

        [Header("Alcance (casillas)")]
        [Tooltip("Más cerca que esto no escupe (forcejea)")]
        [SerializeField] private float minRangeCells = 2f;
        [Tooltip("Más lejos que esto no escupe (se acerca)")]
        [SerializeField] private float maxRangeCells = 6f;

        [Header("Disparo")]
        [Tooltip("Segundos de recarga entre dos escupitajos")]
        [SerializeField] private float reloadSeconds = 5f;
        [Tooltip("Daño = fuerza de la hormiga × esto")]
        [SerializeField] private float damageMultiplier = 3f;
        [Tooltip("Velocidad de la gota (u/s)")]
        [SerializeField] private float projectileSpeed = 5f;
        [Tooltip("Radio de impacto (u): la gota da al enemigo si pasa a menos de esto de su centro")]
        [SerializeField] private float impactRadius = 0.15f;

        /// <summary>(glándula, gota) · acaba de escupir. Para el sonido de escupir (E24).</summary>
        public static event Action<AcidGland, AcidProjectile> Spat;

        private Ant ant;
        private AntCombatant combatant;
        private float cooldownLeft;

        public float MinRangeCells => minRangeCells;
        public float MaxRangeCells => maxRangeCells;
        public float ReloadSeconds => reloadSeconds;
        public float DamageMultiplier => damageMultiplier;
        public float ProjectileSpeed => projectileSpeed;
        public float ImpactRadius => impactRadius;
        public float CooldownLeft => cooldownLeft;

        private Ant Owner => ant != null ? ant : ant = GetComponent<Ant>();
        private AntCombatant Combatant => combatant != null ? combatant : combatant = GetComponent<AntCombatant>();

        /// <summary>¿Tiene el gen que la activa?</summary>
        public bool HasGene => GeneQuery.HasTag(Owner, Tag);

        /// <summary>Tiene el gen y no está recargando.</summary>
        public bool IsReady => HasGene && cooldownLeft <= 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Spat = null;

        // ================= CICLO =================

        private void Update()
        {
            Tick(Time.deltaTime);

            // Mientras pueda disparar, va anotando cómo se mueven los rivales cercanos: así, al disparar, ya sabe su velocidad.
            if (cooldownLeft <= 0f && HasGene && Combatant != null)
            {
                var near = Combatants.NearestEnemy(Combatant, MaxRangeUnits * 1.5f);
                if (near != null) TargetMotion.VelocityOf(near);
            }
        }

        /// <summary>Avanza la recarga dt segundos (Update la llama cada frame; los tests, a mano).</summary>
        public void Tick(float dt)
        {
            if (cooldownLeft > 0f) cooldownLeft = Mathf.Max(0f, cooldownLeft - dt);
        }

        // ================= DISPARO =================

        private static float CellSize => NestGrid.Instance != null ? NestGrid.Instance.CellSize : 0.25f;
        public float MinRangeUnits => minRangeCells * CellSize;
        public float MaxRangeUnits => maxRangeCells * CellSize;

        /// <summary>Por qué sí o por qué no puede escupir al rival ahora mismo (sin disparar).</summary>
        public Check CanFireAt(ICombatant target)
        {
            if (target == null || !Brawl.IsAlive(target)) return Check.TooFar;
            Vector3 from = transform.position, to = target.transform.position;
            float distance = Vector2.Distance(from, to);
            // La línea de visión es lo más caro: solo se mira si lo demás ya cuadra.
            bool line = distance >= MinRangeUnits && distance <= MaxRangeUnits && AcidSight.IsClear(from, to);
            return Evaluate(HasGene, cooldownLeft, distance, MinRangeUnits, MaxRangeUnits, line);
        }

        /// <summary>Reglas del disparo, sin tocar nada de Unity (los tests las prueban así).</summary>
        public static Check Evaluate(bool hasGene, float cooldownLeft, float distance, float minRange, float maxRange, bool lineClear)
        {
            if (!hasGene) return Check.NoGene;
            if (cooldownLeft > 0f) return Check.Recharging;
            if (distance < minRange) return Check.TooClose;
            if (distance > maxRange) return Check.TooFar;
            if (!lineClear) return Check.NoLineOfSight;
            return Check.Ok;
        }

        /// <summary>Escupe al rival si puede (ver arriba). true = ha disparado, y empieza la recarga.</summary>
        public bool TryFire(ICombatant target) => TryFire(target, out _);

        public bool TryFire(ICombatant target, out AcidProjectile projectile)
        {
            projectile = null;
            if (CanFireAt(target) != Check.Ok || Combatant == null) return false;

            Vector3 from = transform.position;
            Vector3 aim = PredictAim(from, target.transform.position, TargetMotion.VelocityOf(target), projectileSpeed);
            Vector3 dir = aim - from;
            dir.z = 0f;
            if (dir.sqrMagnitude < 1e-6f) return false;

            float damage = Combatant.Strength * damageMultiplier;
            float maxTravel = MaxRangeUnits + CellSize;   // un poco más que su alcance: si falla, sigue un poco y se acaba
            projectile = AcidProjectile.Launch(from, dir, projectileSpeed, damage, impactRadius, maxTravel, gameObject, Combatant.Side);

            cooldownLeft = reloadSeconds;
            Spat?.Invoke(this, projectile);
            return true;
        }

        /// <summary>
        /// Punto al que hay que apuntar para que una gota que sale de 'shooter' a 'speed' coincida con un rival que está en
        /// 'target' y se mueve a 'velocity' (sin cambiar de rumbo). Si no hay forma de alcanzarlo, apunta a donde está ahora.
        /// </summary>
        public static Vector3 PredictAim(Vector3 shooter, Vector3 target, Vector3 velocity, float speed)
        {
            const float MaxLeadSeconds = 1.5f;
            Vector2 rel = target - shooter;
            Vector2 v = velocity;
            float a = Vector2.Dot(v, v) - speed * speed;
            float b = 2f * Vector2.Dot(rel, v);
            float c = Vector2.Dot(rel, rel);

            float t = -1f;
            if (Mathf.Abs(a) < 1e-6f)
            {
                if (Mathf.Abs(b) > 1e-6f) t = -c / b;
            }
            else
            {
                float disc = b * b - 4f * a * c;
                if (disc >= 0f)
                {
                    float sq = Mathf.Sqrt(disc);
                    float t1 = (-b - sq) / (2f * a), t2 = (-b + sq) / (2f * a);
                    if (t1 > 0f && t2 > 0f) t = Mathf.Min(t1, t2);
                    else t = Mathf.Max(t1, t2);
                }
            }
            if (t <= 0f) return target;   // sin solución: directo
            t = Mathf.Min(t, MaxLeadSeconds);
            Vector3 aim = target + (Vector3)(v * t);
            aim.z = target.z;
            return aim;
        }

        // ================= VELOCIDAD DE LOS RIVALES =================

        /// <summary>
        /// Velocidad de los rivales, medida con su posición entre un frame y otro (los invasores se mueven por transform,
        /// no exponen su velocidad). Con Time.time: en pausa no cambia.
        /// </summary>
        internal static class TargetMotion
        {
            private struct Sample { public Vector3 pos; public float time; public Vector3 vel; }

            private const float MinInterval = 0.05f;
            private const float StaleAfter = 1f;
            private static readonly Dictionary<ICombatant, Sample> samples = new Dictionary<ICombatant, Sample>();
            private static readonly List<ICombatant> dead = new List<ICombatant>();

            [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
            private static void ResetStatics() => samples.Clear();

            public static Vector3 VelocityOf(ICombatant c)
            {
                if (c == null) return Vector3.zero;
                Vector3 p = c.transform.position;
                float now = Time.time;

                if (!samples.TryGetValue(c, out var s) || now - s.time > StaleAfter)
                {
                    Prune();
                    samples[c] = new Sample { pos = p, time = now, vel = Vector3.zero };
                    return Vector3.zero;
                }

                float dt = now - s.time;
                if (dt >= MinInterval)
                {
                    s.vel = (p - s.pos) / dt;
                    s.vel.z = 0f;
                    s.pos = p;
                    s.time = now;
                    samples[c] = s;
                }
                return s.vel;
            }

            public static void Clear() => samples.Clear();

            private static void Prune()
            {
                if (samples.Count < 32) return;
                dead.Clear();
                foreach (var k in samples.Keys) if (!Brawl.IsAlive(k)) dead.Add(k);
                foreach (var k in dead) samples.Remove(k);
            }
        }
    }
}
