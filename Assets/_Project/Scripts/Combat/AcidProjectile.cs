using System;
using System.Collections.Generic;
using Myrmutation.Core;
using UnityEngine;

namespace Myrmutation.Combat
{
    /// <summary>
    /// C14 · Gota de ácido que escupe la Glándula ácida (AcidGland). Vuela en línea recta, a velocidad constante, hacia el
    /// punto al que apuntó la hormiga (la posición prevista del rival). Por el camino:
    ///  · si toca tierra (una casilla cerrada del NestGrid): salpica y desaparece;
    ///  · si pasa a menos de impactRadius de un enemigo vivo: le hace el daño (Health.TakeDamage: respeta su vida y su
    ///    armadura) y salpica; no atraviesa a nadie;
    ///  · si recorre todo su alcance sin dar a nada: se acaba donde cae.
    /// Puede fallar: el rival puede girar, cambiar de velocidad o quedar detrás de una esquina.
    /// Avanza con Time.deltaTime, así que respeta la pausa y la velocidad ×2/×3. No ataca a su propio bando.
    /// Evento Landed (proyectil, enemigo al que ha dado o null): para los sonidos de impacto de E24.
    /// </summary>
    [AddComponentMenu("")]
    public class AcidProjectile : MonoBehaviour
    {
        public enum Result { Flying, HitEnemy, HitGround, Expired }

        /// <summary>Lanzamientos en vuelo (para los tests).</summary>
        public static readonly List<AcidProjectile> Active = new List<AcidProjectile>();

        /// <summary>(proyectil, enemigo golpeado o null si ha chocado con la tierra o se ha agotado). Para sonidos (E24).</summary>
        public static event Action<AcidProjectile, ICombatant> Landed;

        private Vector3 direction;
        private float speed;
        private float damage;
        private float radius;
        private float maxTravel;
        private GameObject source;
        private CombatSide side;
        private float travelled;

        public Result Outcome { get; private set; } = Result.Flying;
        public bool IsFlying => Outcome == Result.Flying;
        public float Damage => damage;
        public Vector3 Direction => direction;
        public GameObject Source => source;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Active.Clear(); Landed = null; }

        /// <summary>
        /// Crea y lanza una gota. direction = hacia dónde vuela (se normaliza); speed en u/s; damage = daño bruto;
        /// radius = radio de impacto (u); maxTravel = distancia máxima (u); source = quien dispara; side = su bando.
        /// </summary>
        public static AcidProjectile Launch(Vector3 from, Vector3 direction, float speed, float damage, float radius,
                                            float maxTravel, GameObject source, CombatSide side)
        {
            var go = new GameObject("AcidProjectile");
            go.transform.position = from;
            var p = go.AddComponent<AcidProjectile>();

            direction.z = 0f;
            p.direction = direction.sqrMagnitude > 1e-8f ? direction.normalized : Vector3.right;
            p.speed = Mathf.Max(0.01f, speed);
            p.damage = damage;
            p.radius = Mathf.Max(0f, radius);
            p.maxTravel = Mathf.Max(0.01f, maxTravel);
            p.source = source;
            p.side = side;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = AcidArt.Drop;
            sr.sortingOrder = 70;
            return p;
        }

        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);

        private void Update() => Step(Time.deltaTime);

        /// <summary>Avanza la gota dt segundos. Devuelve true si ha terminado (Update la borra; los tests la leen en Outcome).</summary>
        public bool Step(float dt)
        {
            if (!IsFlying) return true;

            float dist = Mathf.Min(speed * dt, maxTravel - travelled);
            Vector3 from = transform.position;
            Vector3 to = from + direction * dist;

            // ¿Qué toca primero: la tierra o un enemigo?
            bool blocked = AcidSight.FirstBlocked(from, to, out float tBlocked, out Vector3 blockedAt);
            ICombatant enemy = FirstEnemyOnSegment(from, to, out float tEnemy);

            if (enemy != null && (!blocked || tEnemy <= tBlocked))
            {
                Vector3 at = Vector3.Lerp(from, to, tEnemy);
                transform.position = at;
                // D15: la mosca parásita recibe siempre el mismo daño del ácido (IFixedAcidDamage).
                float dealt = enemy is IFixedAcidDamage fixedDamage ? fixedDamage.AcidDamage : damage;
                enemy.Health.TakeDamage(dealt, source);
                Finish(Result.HitEnemy, at, enemy);
                return true;
            }
            if (blocked)
            {
                transform.position = blockedAt;
                Finish(Result.HitGround, blockedAt, null);
                return true;
            }

            transform.position = to;
            travelled += dist;
            if (travelled >= maxTravel - 1e-5f)
            {
                Finish(Result.Expired, to, null);
                return true;
            }
            return false;
        }

        /// <summary>El enemigo vivo más temprano a menos de 'radius' del segmento (t = fracción del segmento).</summary>
        private ICombatant FirstEnemyOnSegment(Vector3 from, Vector3 to, out float bestT)
        {
            ICombatant best = null;
            bestT = float.MaxValue;
            Vector2 a = from, ab = (Vector2)(to - from);
            float len2 = ab.sqrMagnitude;
            float r2 = radius * radius;

            foreach (var c in Combatants.All)
            {
                if (c == null || c.Side == side || !Brawl.IsAlive(c)) continue;
                Vector2 p = c.transform.position;
                float t = len2 > 1e-10f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2) : 0f;
                Vector2 closest = a + ab * t;
                if ((closest - p).sqrMagnitude > r2 || t >= bestT) continue;
                bestT = t;
                best = c;
            }
            return best;
        }

        private void Finish(Result result, Vector3 at, ICombatant hit)
        {
            Outcome = result;
            Landed?.Invoke(this, hit);
            // La salpicadura solo existe jugando (fuera de Play, en los tests, no hay nada que dibujar).
            if (Application.isPlaying)
            {
                AcidSplash.Spawn(at);
                Destroy(gameObject);
            }
        }
    }
}
