using Myrmutation.Colony;
using Myrmutation.Core;
using Myrmutation.Core.Data;
using Myrmutation.Genetics;
using UnityEngine;

namespace Myrmutation.Invaders.Testing
{
    /// <summary>
    /// SOLO PRUEBAS (Scenes/Test/D13.unity). Panel para provocar una invasión sin esperar a su día,
    /// matar a las arañas y crear Mayores (que acuden a pelear). No ponerlo en Game.unity.
    /// </summary>
    public class InvasionTester : MonoBehaviour
    {
        [Header("Crear hormigas (opcional)")]
        [SerializeField] private Ant antPrefab;
        [SerializeField] private CasteData major;
        [SerializeField] private CasteData media;

        [SerializeField] private bool startCollapsed;

        private bool collapsed;
        private int spawned;

        private void Awake() => collapsed = startCollapsed;

        private void OnGUI()
        {
            int lf = GUI.skin.label.fontSize, bf = GUI.skin.button.fontSize;
            GUI.skin.label.fontSize = 14; GUI.skin.button.fontSize = 14;
            try { Draw(); }
            finally { GUI.skin.label.fontSize = lf; GUI.skin.button.fontSize = bf; }
        }

        private void Draw()
        {
            var ev = InvaderEvent.Instance;
            float w = 320f, h = collapsed ? 34f : 300f;
            GUILayout.BeginArea(new Rect(Screen.width * 0.5f - w * 0.5f, 120f, w, h), GUI.skin.box);

            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>D13 · Invasión de arañas</b>", new GUIStyle(GUI.skin.label) { richText = true });
            if (GUILayout.Button(collapsed ? "+" : "–", GUILayout.Width(26))) collapsed = !collapsed;
            GUILayout.EndHorizontal();
            if (collapsed) { GUILayout.EndArea(); return; }

            if (ev == null) { GUILayout.Label("⚠ No hay InvaderEvent en la escena"); GUILayout.EndArea(); return; }

            int day = GameManager.Instance != null ? GameManager.Instance.Day : 0;
            GUILayout.Label($"Día {day} · invasiones los días {string.Join(", ", ev.ScheduledDays)}");
            string state = !ev.InProgress ? "Sin invasión"
                : ev.WarningLeft > 0f ? $"Aviso: entran en {ev.WarningLeft:0} s"
                : $"Arañas dentro: {ev.SpidersInside}";
            GUILayout.Label(state);
            foreach (var s in Spider.All)
                if (s != null) GUILayout.Label($"· {Name(s.State)} · vida {s.Health.Current:0.#}/{s.Health.Max:0} · robadas {s.Stolen}");

            GUI.enabled = !ev.InProgress;
            if (GUILayout.Button("Invasión ya (con aviso de 10 s)")) ev.StartInvasion(true);
            if (GUILayout.Button("Invasión ya (sin aviso)")) ev.StartInvasion(false);
            GUI.enabled = true;
            if (GUILayout.Button("Matar a las arañas")) ev.KillAll();

            GUILayout.BeginHorizontal();
            GUI.enabled = antPrefab != null && major != null;
            if (GUILayout.Button("+ Mayor")) Spawn(major);
            GUI.enabled = antPrefab != null && media != null;
            if (GUILayout.Button("+ Media")) Spawn(media);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            if (GUILayout.Button("+20 comida")) ResourceManager.Instance?.Add(ResourceType.Food, 20);

            GUILayout.EndArea();
        }

        private void Spawn(CasteData caste)
        {
            var royal = Room.FindBuilt(RoomType.Royal);
            Vector3 pos = royal != null ? royal.WorkPosition : transform.position;
            pos += Vector3.right * Random.Range(-0.8f, 0.8f);
            pos.z = 0f;

            var ant = Instantiate(antPrefab, pos, Quaternion.identity);
            ant.Caste = caste;
            ant.Stats = caste.baseStats;
            ant.Name = $"{caste.displayName} {++spawned}";
            if (ant.GetComponent<AntGenome>() == null) ant.gameObject.AddComponent<AntGenome>();
            ant.gameObject.name = $"Ant_{ant.Name}";
            Nursery.ApplyCasteVisual(ant, caste);
        }

        private static string Name(Spider.SpiderState s)
        {
            switch (s)
            {
                case Spider.SpiderState.Entering: return "Entrando";
                case Spider.SpiderState.Stealing: return "Robando";
                case Spider.SpiderState.Leaving: return "Se va";
                default: return "Fuera";
            }
        }
    }
}
