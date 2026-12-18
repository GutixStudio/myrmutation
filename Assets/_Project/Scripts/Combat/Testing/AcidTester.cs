using Myrmutation.Ants;
using Myrmutation.Core;
using Myrmutation.Core.Data;
using Myrmutation.Genetics;
using Myrmutation.Invaders;
using UnityEngine;

namespace Myrmutation.Combat.Testing
{
    /// <summary>
    /// SOLO PRUEBAS (C14). Panel para probar la Glándula ácida en Scenes/Test/D13.unity (la de las invasiones): da el gen a la
    /// hormiga seleccionada y enseña, de cada portadora, qué hace, cuánto le falta para recargar y por qué puede o no escupir a
    /// la araña más cercana. Se añade en Play a cualquier objeto (junto a InvasionTester, que provoca la invasión) y desaparece
    /// al salir: no guardarlo en ninguna escena.
    /// </summary>
    public class AcidTester : MonoBehaviour
    {
        [Tooltip("Gene_GlandulaAcida. Vacío: en el editor se carga solo")]
        [SerializeField] private GeneData acidGene;

        private const string GenePath = "Assets/_Project/Data/Genes/Gene_GlandulaAcida.asset";
        private string message = "";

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
            float w = 400f;
            GUILayout.BeginArea(new Rect(Screen.width - w - 10f, 120f, w, 360f), GUI.skin.box);
            GUILayout.Label("<b>C14 · Glándula ácida</b>", new GUIStyle(GUI.skin.label) { richText = true });

            if (acidGene == null) { GUILayout.Label("⚠ Falta asignar Gene_GlandulaAcida"); GUILayout.EndArea(); return; }

            var sel = AntSelection.Current;
            GUI.enabled = sel != null && sel.IsAlive && !sel.IsQueen;
            if (GUILayout.Button(sel != null ? $"Dar Glándula ácida a {sel.Name}" : "Selecciona una obrera (toca una hormiga)")) Give(sel);
            GUI.enabled = true;
            if (!string.IsNullOrEmpty(message)) GUILayout.Label(message);

            Spider spider = NearestSpider();
            GUILayout.Label(spider != null ? $"Arañas vivas: {Spider.All.Count} · vida de la 1ª {spider.Health.Current:0.#}/{spider.Health.Max:0}"
                                           : "Sin arañas (usa 'Invasión ya (sin aviso)')");
            GUILayout.Label($"Gotas en el aire: {AcidProjectile.Active.Count}");

            foreach (var a in Ant.All)
            {
                if (a == null || !GeneQuery.HasTag(a, AcidGland.Tag)) continue;
                var brain = a.GetComponent<AntBrain>();
                var gland = a.GetComponent<AcidGland>();
                string state = brain != null ? brain.StateName : "?";
                string reload = gland == null ? "aún sin combatir" : gland.CooldownLeft > 0f ? $"recarga {gland.CooldownLeft:0.0} s" : "lista";
                string why = "";
                if (gland != null && spider != null) why = $" · {gland.CanFireAt(spider)}";
                GUILayout.Label($"· {a.Name}: {state} · {reload}{why}");
            }
            GUILayout.EndArea();
        }

        private static Spider NearestSpider()
        {
            Spider best = null;
            foreach (var s in Spider.All) if (s != null && best == null) best = s;
            return best;
        }

        private void Give(Ant ant)
        {
            if (ant == null) return;
            var genome = ant.GetComponent<AntGenome>();
            if (genome == null) genome = ant.gameObject.AddComponent<AntGenome>();
            message = genome.AddGene(acidGene) ? $"{ant.Name} ya tiene la Glándula ácida"
                : genome.HasGene(acidGene) ? $"{ant.Name} ya la tenía"
                : $"Tope de ácidas: {AcidQuota.AcidCount()}/{AcidQuota.Allowed(AcidQuota.Workers())} ({AcidQuota.Workers()} hormigas sin reina)";
        }
    }
}
