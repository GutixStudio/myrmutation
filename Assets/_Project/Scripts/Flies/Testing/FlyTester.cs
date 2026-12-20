using Myrmutation.Ants;
using Myrmutation.Colony;
using Myrmutation.Combat;
using Myrmutation.Core;
using Myrmutation.Core.Data;
using Myrmutation.Genetics;
using Myrmutation.Invaders;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Myrmutation.Flies.Testing
{
    /// <summary>
    /// SOLO PRUEBAS (D15, Scenes/Test/D15.unity). Panel para probar la mosca parásita sin esperar a su día: suelta una mosca,
    /// pone huevos falsos, da la Glándula ácida a la hormiga seleccionada y enseña el estado de las moscas y de las crías
    /// (con la marca de FALSO, que en el juego no se ve). En D15.unity se instala solo al empezar; en otra escena de prueba
    /// con Guardería, se añade en Play a cualquier objeto. No guardarlo en ninguna escena.
    ///
    /// El menú del componente FlyEvent (en el objeto de la Guardería) también tiene «Soltar una mosca (pruebas)».
    /// </summary>
    public class FlyTester : MonoBehaviour
    {
        [Tooltip("Gene_GlandulaAcida. Vacío: en el editor se carga solo")]
        [SerializeField] private GeneData acidGene;

        private const string GenePath = "Assets/_Project/Data/Genes/Gene_GlandulaAcida.asset";
        private string message = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInstall()
        {
            if (SceneManager.GetActiveScene().name != "D15" || FindFirstObjectByType<FlyTester>() != null) return;
            new GameObject("[FlyTester]").AddComponent<FlyTester>();
        }

        private void Awake()
        {
#if UNITY_EDITOR
            if (acidGene == null) acidGene = UnityEditor.AssetDatabase.LoadAssetAtPath<GeneData>(GenePath);
#endif
        }

        private void OnGUI()
        {
            int lf = GUI.skin.label.fontSize, bf = GUI.skin.button.fontSize;
            GUI.skin.label.fontSize = 14; GUI.skin.button.fontSize = 14;
            try { Draw(); }
            finally { GUI.skin.label.fontSize = lf; GUI.skin.button.fontSize = bf; }
        }

        private void Draw()
        {
            float w = 420f;
            GUILayout.BeginArea(new Rect(10f, 120f, w, 520f), GUI.skin.box);
            GUILayout.Label("<b>D15 · Mosca parásita</b>", new GUIStyle(GUI.skin.label) { richText = true });

            var ev = FlyEvent.Instance;
            var nursery = Nursery.Instance;
            if (ev == null || nursery == null)
            {
                GUILayout.Label("⚠ Falta la Guardería (FlyEvent la añade ella)");
                GUILayout.EndArea();
                return;
            }

            int day = GameManager.Instance != null ? GameManager.Instance.Day : 0;
            GUILayout.Label($"Día {day} · moscas los días {string.Join(", ", ev.ScheduledDays)}" + (ev.Armed ? " · esperando entrar" : ""));

            GUI.enabled = !ev.InProgress;
            if (GUILayout.Button("Soltar una mosca")) { ev.StartFly(); message = ""; }
            GUI.enabled = true;
            if (GUILayout.Button("Soltar una mosca residente (como si naciera)")) { ev.SpawnResident(); message = ""; }
            if (GUILayout.Button("Matar a las moscas")) ev.KillAll();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+ huevo falso")) message = nursery.AddFakeEgg(nursery.RandomCaste()) != null ? "" : "Guardería llena";
            if (GUILayout.Button("+20 comida")) ResourceManager.Instance?.Add(ResourceType.Food, 20);
            if (GUILayout.Button("+ huevo de hormiga")) message = nursery.AddEgg(nursery.RandomCaste()) != null ? "" : "Guardería llena";
            GUILayout.EndHorizontal();

            var sel = AntSelection.Current;
            GUI.enabled = acidGene != null && sel != null && sel.IsAlive && !sel.IsQueen;
            if (GUILayout.Button(sel != null ? $"Dar Glándula ácida a {sel.Name}" : "Selecciona una obrera (toca una hormiga)")) Give(sel);
            GUI.enabled = true;
            if (!string.IsNullOrEmpty(message)) GUILayout.Label(message);

            if (InvaderEvent.Instance != null && GUILayout.Button("Invasión de arañas ya (sin aviso)")) InvaderEvent.Instance.StartInvasion(false);

            GUILayout.Label($"Ácidas {AcidQuota.AcidCount()}/{AcidQuota.Allowed(AcidQuota.Workers())} ({AcidQuota.Workers()} hormigas sin reina)");
            GUILayout.Label($"Comida {ResourceManager.Instance?.Get(ResourceType.Food)} · Biomasa {ResourceManager.Instance?.Get(ResourceType.Biomass)}");

            GUILayout.Label("<b>Moscas</b>", new GUIStyle(GUI.skin.label) { richText = true });
            if (Fly.All.Count == 0) GUILayout.Label("· ninguna");
            foreach (var f in Fly.All)
                if (f != null)
                    GUILayout.Label($"· {(f.Resident ? "RESIDENTE " : "")}{f.State}{(f.Marked ? " · MARCADA" : "")}{(f.Hurt ? " · herida" : "")} · vida {f.Health.Current:0.#}/{f.Health.Max:0} · parada {f.StopIndex + 1}/{f.StopsCount}");

            GUILayout.Label($"<b>Crías ({nursery.AllBrood.Count}/{nursery.Capacity})</b>", new GUIStyle(GUI.skin.label) { richText = true });
            foreach (var b in nursery.AllBrood)
                GUILayout.Label($"· #{b.Id} {b.Stage} {b.Progress01 * 100f:0}%" + (b.Fake ? " · FALSO" : "") + (b.Caste != null ? $" · {b.Caste.caste}" : ""));
            GUILayout.Label("Toca una cría para tirarla (pregunta antes).");
            GUILayout.EndArea();
        }

        private void Give(Ant ant)
        {
            if (ant == null || acidGene == null) return;
            var genome = ant.GetComponent<AntGenome>();
            if (genome == null) genome = ant.gameObject.AddComponent<AntGenome>();
            message = genome.AddGene(acidGene) ? $"{ant.Name} ya tiene la Glándula ácida"
                : genome.HasGene(acidGene) ? $"{ant.Name} ya la tenía"
                : $"Tope de ácidas: {AcidQuota.AcidCount()}/{AcidQuota.Allowed(AcidQuota.Workers())} ({AcidQuota.Workers()} hormigas sin reina)";
        }
    }
}
