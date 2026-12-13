using System.Collections;
using System.Collections.Generic;
using Myrmutation.Ants;
using Myrmutation.Building;
using Myrmutation.Core;
using Myrmutation.Genetics;
using UnityEngine;
using Myrmutation.Localization;

namespace Myrmutation.Infection
{
    /// <summary>
    /// D14 · Estado Infectada (Ophiocordyceps, el parásito zombi: en el juego se llama siempre «parásito» o «infección», no «hongo», para no confundirlo con el Jardín de hongos). Se añade a la hormiga al infectarse (Infect).
    ///  · Lleva el tallo del parásito en la cabeza (overlay; placeholder hasta el arte de F21) y la burbuja de estado "Infectada".
    ///  · Cada 'contagionInterval' s puede contagiar a UNA hormiga de su misma sala (AssignedRoom) con 'contagionChance'.
    ///    El gen Higienista (behaviorTag "Higienista") reduce esa probabilidad un 'hygienistReduction' (70 %).
    ///  · A los 'lethalSeconds' s abandona el nido por la entrada y muere fuera (DeathCause.Infection).
    ///  · El jugador puede expulsarla antes desde su panel (sale y no vuelve) o llevarla al Festín (InfectionEvent).
    /// Los valores vienen de InfectionEvent (hoja de balance de D12).
    /// </summary>
    [DisallowMultipleComponent]
    public class AntInfection : MonoBehaviour
    {
        public const string HygienistTag = "Higienista";

        /// <summary>Valores de la infección (los pone InfectionEvent; por defecto, los de la tarjeta).</summary>
        [System.Serializable]
        public class Settings
        {
            [Tooltip("Segundos entre intentos de contagio")]
            public float contagionInterval = 10f;
            [Tooltip("Probabilidad de contagiar en cada intento (0-1)")]
            [Range(0f, 1f)] public float contagionChance = 0.2f;
            [Tooltip("Cuánto reduce el gen Higienista la probabilidad de contagiarse (0,7 = −70 %)")]
            [Range(0f, 1f)] public float hygienistReduction = 0.7f;
            [Tooltip("Segundos hasta que abandona el nido y muere fuera")]
            public float lethalSeconds = 60f;
        }

        private Settings settings = new Settings();
        private Ant ant;
        private float age;
        private float leavingTime;
        private const float LeaveTimeout = 45f;   // si no llega a la salida (atascada, otra orden…), muere igual
        private float contagionTimer;
        private GameObject overlay;

        public bool IsLeaving { get; private set; }
        private bool onTree;   // subiendo al árbol: ya no cuenta el LeaveTimeout
        private const float ClimbSpeedFactor = 0.6f;   // sube más despacio de lo que anda
        private const float MaxClimbSeconds = 30f;     // por si la cámara la sigue: muere igual
        private const float VisualMargin = 0.4f;       // medio cuerpo girado: que no asome la cola
        public float SecondsLeft => Mathf.Max(0f, settings.lethalSeconds - age);

        /// <summary>¿Está infectada? (Festín, burbuja, panel…)</summary>
        public static bool IsInfected(Ant a) => a != null && a.TryGetComponent<AntInfection>(out _);

        /// <summary>Probabilidad real de contagiar a 'target' (con el gen Higienista, menos).</summary>
        public static float ChanceFor(Ant target, Settings s) => ChanceFor(GeneQuery.HasTag(target, HygienistTag), s);

        public static float ChanceFor(bool hygienist, Settings s) =>
            Mathf.Clamp01(s.contagionChance * (hygienist ? 1f - s.hygienistReduction : 1f));

        /// <summary>Infecta a la hormiga (si no lo estaba). Devuelve el componente o null si no se puede.</summary>
        public static AntInfection Infect(Ant target, Settings s, string reasonKey, string where = null)   // E23: reasonKey = clave con {0} = nombre, {1} = dónde
        {
            if (target == null || !target.IsAlive || target.IsQueen || IsInfected(target)) return null;
            var inf = target.gameObject.AddComponent<AntInfection>();
            inf.settings = s ?? new Settings();
            Log(LogCategory.Aviso, Loc.T(reasonKey, target.Name, where), target.transform);
            return inf;
        }

        private void Awake() => ant = GetComponent<Ant>();

        private void Start()
        {
            contagionTimer = settings.contagionInterval;
            overlay = FungusOverlay.Attach(ant);
        }

        private void OnDestroy()
        {
            if (overlay != null) Destroy(overlay);
        }

        private void Update()
        {
            if (ant == null || !ant.IsAlive) return;
            float dt = Time.deltaTime;
            if (IsLeaving)
            {
                if (!onTree) leavingTime += dt;
                if (leavingTime >= LeaveTimeout) Die();
                return;
            }
            age += dt;

            if (age >= settings.lethalSeconds)
            {
                Leave("log.infection.leaves");
                return;
            }

            contagionTimer -= dt;
            if (contagionTimer <= 0f)
            {
                contagionTimer += settings.contagionInterval;
                TrySpread();
            }
        }

        // ================= CONTAGIO =================

        private readonly List<Ant> roommates = new List<Ant>();

        private void TrySpread()
        {
            var room = ant.AssignedRoom;
            if (room == null || IsAway(ant)) return;

            roommates.Clear();
            foreach (var other in Ant.All)
                if (other != null && other != ant && other.IsAlive && !other.IsQueen && other.AssignedRoom == room
                    && !IsInfected(other) && !IsAway(other))
                    roommates.Add(other);
            if (roommates.Count == 0) return;

            var target = roommates[Random.Range(0, roommates.Count)];
            if (Random.value >= ChanceFor(target, settings)) return;
            Infect(target, settings, "log.infection.caught", RoomName(room));
        }

        private static bool IsAway(Ant a) => a.TryGetComponent<IAntBrain>(out var b) && b.IsSuspended;

        // ================= SALIDA =================

        /// <summary>Expulsarla desde el panel: sale por la entrada y no vuelve.</summary>
        public void Expel() => Leave("log.infection.expelled", expelled: true);

        private void Leave(string leavingText, bool expelled = false)
        {
            if (IsLeaving) return;
            IsLeaving = true;
            Log(expelled ? LogCategory.Info : LogCategory.Aviso, Loc.T(leavingText, ant.Name), ant.transform);

            // Fuera de expedición: anda hasta la salida más cercana y muere al llegar. Si ya está fuera o no hay camino, muere ya.
            var entrance = NestEntrance.Instance;
            if (IsAway(ant) || entrance == null) { Die(); return; }

            if (ant.TryGetComponent<IAntBrain>(out var brain)) brain.Suspend();

            // Su tiempo se ha cumplido (no expulsada): sube por el árbol de la superficie hasta salir de cámara y muere.
            if (!expelled && InfectionEvent.Instance != null && InfectionEvent.Instance.TryGetTreeFoot(out var foot)
                && ClimbTree(foot))
                return;

            var side = ant.transform.position.x <= entrance.Position.x ? NestEntrance.Side.Left : NestEntrance.Side.Right;
            if (!entrance.LeaveVia(ant, side, Die)) Die();
        }

        // ================= ÁRBOL =================

        private bool ClimbTree(Vector3 foot)
        {
            if (!ant.TryGetComponent<AntActuator>(out var actuator) || !actuator.MoveTo(foot)) return false;
            StartCoroutine(Climb(actuator));
            return true;
        }

        // La hormiga (su raíz) se queda en el pie del tronco, que es un nodo del navegador: si subiera la raíz, GridNavigator
        // la vería fuera de los túneles, la bajaría al suelo y le cambiaría la ruta. Lo que sube es su hijo Visual (con el
        // parásito encima), girado 90° para que vaya pegada al tronco, hasta salir de cámara; entonces muere.
        private IEnumerator Climb(AntActuator actuator)
        {
            // 1) Andando hasta el pie del tronco.
            Vector3 dest = actuator.Destination;
            while (ant != null && ant.IsAlive && actuator.Current == AntAction.Moving && actuator.Destination == dest) yield return null;
            if (ant == null || !ant.IsAlive) yield break;
            if (!Near(dest)) { Die(); yield break; }   // la han mandado a otro sitio: muere igual

            // 2) Sube por el tronco (actuador apagado: no la endereza ni le toca el Visual) hasta que sale por arriba de la cámara.
            onTree = true;
            bool facingRight = actuator.FacingRight;
            actuator.enabled = false;
            var visual = ant.transform.Find("Visual");
            if (visual != null)
            {
                visual.localRotation = Quaternion.Euler(0f, 0f, facingRight ? 90f : -90f);
                float speed = Mathf.Max(0.1f, actuator.Speed * ClimbSpeedFactor);
                for (float t = 0f; t < MaxClimbSeconds && !AboveCamera(visual); t += Time.deltaTime)
                {
                    if (ant == null || !ant.IsAlive) yield break;
                    visual.position += Vector3.up * (speed * Time.deltaTime);
                    yield return null;
                }
            }

            // 3) Fuera de cámara: muere (sale en el registro).
            Die();
        }

        /// <summary>¿Ya no se ve? Su punto más bajo está por encima del borde de arriba de la cámara.</summary>
        private static bool AboveCamera(Transform visual)
        {
            var cam = Camera.main;
            if (cam == null) return false;
            float top = cam.ViewportToWorldPoint(new Vector3(0.5f, 1f, 0f)).y;
            return visual.position.y - VisualMargin > top;
        }

        private bool Near(Vector3 p)
        {
            float near = NestGrid.Instance != null ? NestGrid.Instance.CellSize : 0.25f;
            Vector3 d = ant.transform.position - p;
            d.z = 0f;
            return d.sqrMagnitude <= near * near;
        }

        private void Die()
        {
            if (ant != null && ant.IsAlive) ant.Kill(DeathCause.Infection);
        }

        private static string RoomName(Room room)
        {
            var data = room.Data;
            return data != null && !string.IsNullOrEmpty(data.displayName) ? Loc.T("log.infection.theRoom", data.LocName()) : Loc.T("ui.ant.herRoom");
        }

        private static void Log(LogCategory c, string text, Transform focus) =>
            EventBus.Publish(new LogMessage(c, text, focus));
    }
}
