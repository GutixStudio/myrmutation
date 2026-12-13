using Myrmutation.Ants;
using Myrmutation.Building;
using Myrmutation.Core;
using Myrmutation.Core.Data;
using Myrmutation.Genetics;
using UnityEngine;

namespace Myrmutation.Invaders.Testing
{
    /// <summary>
    /// SOLO PRUEBAS (A17). Panel para probar el gen Cabeza-tapón: se lo da a la hormiga seleccionada y enseña qué
    /// hacen las portadoras y cuántos tapones hay puestos. Se añade en Play a cualquier objeto (junto a InvasionTester)
    /// y desaparece al salir: no guardarlo en Game.unity.
    /// </summary>
    public class PlugTester : MonoBehaviour
    {
        [Tooltip("Gene_CabezaTapon. Vacío: en el editor se carga solo")]
        [SerializeField] private GeneData plugGene;

        private const string GenePath = "Assets/_Project/Data/Genes/Gene_CabezaTapon.asset";
        private string message = "";

        private void Awake()
        {
#if UNITY_EDITOR
            if (plugGene == null) plugGene = UnityEditor.AssetDatabase.LoadAssetAtPath<GeneData>(GenePath);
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
            GUILayout.BeginArea(new Rect(10f, 120f, 340f, 320f), GUI.skin.box);
            GUILayout.Label("<b>A17 · Cabeza-tapón</b>", new GUIStyle(GUI.skin.label) { richText = true });

            if (plugGene == null) { GUILayout.Label("⚠ Falta asignar Gene_CabezaTapon"); GUILayout.EndArea(); return; }

            var sel = AntSelection.Current;
            GUI.enabled = sel != null && sel.IsAlive && !sel.IsQueen;
            if (GUILayout.Button(sel != null ? $"Dar Cabeza-tapón a {sel.Name}" : "Selecciona una hormiga")) Give(sel);
            GUI.enabled = true;
            if (!string.IsNullOrEmpty(message)) GUILayout.Label(message);

            bool active = TunnelPlugs.InvasionActive;
            var grid = Navigation.Current as GridNavigator;
            GUILayout.Label($"Invasión: {(active ? "sí" : "no")} · tapones puestos: {TunnelPlugs.HoldingCount}" +
                            (grid != null ? $" · versión {grid.InvaderBlockVersion}" : ""));

            foreach (var a in Ant.All)
            {
                if (a == null || !TunnelPlugs.HasGene(a)) continue;
                var brain = a.GetComponent<AntBrain>();
                var hp = a.GetComponent<Health>();
                string state = brain != null ? brain.StateName : "?";
                string life = hp != null ? $" · vida {hp.Current:0.#}/{hp.Max:0}" : "";
                GUILayout.Label($"· {a.Name}: {state}{(TunnelPlugs.IsHolding(a) ? " · TAPONANDO" : "")}{life}");
            }
            GUILayout.EndArea();
        }

        private void Give(Ant ant)
        {
            if (ant == null) return;
            var genome = ant.GetComponent<AntGenome>();
            if (genome == null) genome = ant.gameObject.AddComponent<AntGenome>();
            message = genome.AddGene(plugGene) ? $"{ant.Name} ya tiene Cabeza-tapón" : $"{ant.Name} ya lo tenía";
        }
    }
}
