using System.Collections.Generic;
using Myrmutation.Building;
using Myrmutation.Combat;
using Myrmutation.Core;
using UnityEngine;

namespace Myrmutation.Ants.Testing
{
    /// <summary>
    /// SOLO PRUEBAS (B11): invasor mínimo para probar el combate antes de que lleguen las arañas de D13.
    /// Un rectángulo rojo que va por los túneles hacia la hormiga más cercana y forcejea con ella.
    /// Sirve también de ejemplo de cómo implementar ICombatant en un invasor.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class TestInvader : MonoBehaviour, ICombatant
    {
        [SerializeField] private float strength = 1f;
        [SerializeField] private float speed = 1.2f;
        [Tooltip("Segundos entre recálculos de ruta (la presa se mueve)")]
        [SerializeField] private float repathInterval = 0.5f;

        private Health health;
        private readonly List<Vector3> path = new List<Vector3>();
        private int pathIndex;
        private float repathTimer;

        public float Strength => strength;
        public float FirstHitMult => 1f;
        public Health Health => health;
        public bool IsAlive => health != null && !health.IsDead;
        public CombatSide Side => CombatSide.Invader;

        /// <summary>Crea un invasor de prueba en 'position'.</summary>
        public static TestInvader Spawn(Vector3 position, float maxHealth = 15f, float strength = 1f)
        {
            var go = new GameObject("Invasor de prueba");
            go.transform.position = position;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Square();
            sr.color = new Color(0.8f, 0.1f, 0.1f);
            sr.sortingOrder = 60;
            go.transform.localScale = new Vector3(0.45f, 0.25f, 1f);

            go.AddComponent<Health>().Configure(maxHealth);
            var invader = go.AddComponent<TestInvader>();
            invader.strength = strength;
            return invader;
        }

        private void Awake()
        {
            health = GetComponent<Health>();
            health.Died += (h, killer) =>
            {
                EventBus.Publish(new LogMessage(LogCategory.Aviso, "El invasor de prueba ha muerto", null));
                Destroy(gameObject);
            };
        }

        private void OnEnable() => Combatants.Register(this);

        private void OnDisable()
        {
            Combatants.Unregister(this);
            Brawl.Forget(this);
        }

        private void Update()
        {
            if (!IsAlive) return;
            var prey = Combatants.NearestEnemy(this, 100f);
            if (prey == null) { Brawl.Disengage(this); return; }

            if (Brawl.InReach(this, prey)) { Brawl.Engage(this, prey); return; }   // quieto mientras forcejea

            repathTimer -= Time.deltaTime;
            if (repathTimer <= 0f || pathIndex >= path.Count)
            {
                repathTimer = repathInterval;
                path.Clear();
                pathIndex = 0;
                var nav = Navigation.Current;
                if (nav == null || !nav.TryGetPath(transform.position, prey.transform.position, path))
                {
                    path.Clear();
                    path.Add(prey.transform.position);   // sin navegación: en línea recta
                }
            }
            if (pathIndex >= path.Count) return;

            Vector3 next = path[pathIndex];
            transform.position = Vector3.MoveTowards(transform.position, next, speed * Time.deltaTime);
            if ((transform.position - next).sqrMagnitude < 0.0025f) pathIndex++;
        }

        private static Sprite square;
        private static Sprite Square()
        {
            if (square != null) return square;
            var tex = new Texture2D(1, 1) { filterMode = FilterMode.Point };
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            square = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            return square;
        }
    }
}
