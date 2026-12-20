using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Myrmutation.Ants.EditorTools
{
    /// <summary>
    /// Convierte un &lt;nombre&gt;_rig.json (exportado del arte de Naroa) en un AntRig en Data/Ants/&lt;Nombre&gt;Rig.asset.
    /// Lee: canvas, mira, orden de dibujo, y por fotograma las patas, las patas de fondo y el desplazamiento (dx, dy hacia
    /// abajo) de cada capa. Las piezas son los PNG con esos nombres junto al json. El casco (&lt;nombre&gt;_casco.png), si
    /// existe, se añade detrás de las antenas con los desplazamientos de la cabeza. Si el asset ya existe se actualiza
    /// (mismo GUID) y conserva playBackwards.
    /// </summary>
    public static class AntRigImporter
    {
        private const string MenuPath = "Myrmutation/Hormiga/Crear rig desde JSON";
        private const string OutFolder = "Assets/_Project/Data/Ants";
        private const string AntPrefab = "Assets/_Project/Prefabs/Ants/Ant.prefab";
        private const string QueenFolder = "Assets/_Project/Art/Pixel/Ant/Queen";

        [MenuItem(MenuPath, true)]
        private static bool CanImport() => SelectedJson() != null;

        [MenuItem(MenuPath)]
        private static void ImportSelected()
        {
            var rig = Import(SelectedJson());
            if (rig != null) { Selection.activeObject = rig; EditorGUIUtility.PingObject(rig); }
        }

        private static string SelectedJson()
        {
            var path = Selection.activeObject != null ? AssetDatabase.GetAssetPath(Selection.activeObject) : null;
            return path != null && path.EndsWith("_rig.json") ? path : null;
        }

        /// <summary>Crea o actualiza el rig del json (ruta de Assets). Devuelve null y avisa si falta algo.</summary>
        public static AntRig Import(string jsonPath)
        {
            string json = File.ReadAllText(jsonPath);
            string folder = Path.GetDirectoryName(jsonPath).Replace('\\', '/');
            string prefix = Path.GetFileNameWithoutExtension(jsonPath).Replace("_rig", "");   // "obrera"

            var canvas = Regex.Match(json, "\"canvas\"\\s*:\\s*\\[\\s*(\\d+)\\s*,\\s*(\\d+)\\s*\\]");
            var order = Regex.Match(json, "\"orden_de_dibujo_de_atras_adelante\"\\s*:\\s*\\[(.*?)\\]", RegexOptions.Singleline);
            if (!canvas.Success || !order.Success) { Debug.LogError($"[AntRig] {jsonPath}: falta canvas u orden de dibujo"); return null; }

            var drawOrder = new List<AntLayer>();
            foreach (Match m in Regex.Matches(order.Groups[1].Value, "\"(\\w+)\"")) drawOrder.Add(LayerOf(m.Groups[1].Value));

            var helmet = LoadSprite($"{folder}/{prefix}_casco.png");
            if (helmet != null && !drawOrder.Contains(AntLayer.Helmet))
                drawOrder.Insert(drawOrder.IndexOf(AntLayer.Antenna) + 1, AntLayer.Helmet);

            // Cada fotograma va de su "fotograma": hasta el siguiente.
            var starts = Regex.Matches(json, "\\{\\s*\"fotograma\"");
            var frames = new List<AntRig.Frame>();
            var singles = new Dictionary<AntLayer, string>();
            for (int i = 0; i < starts.Count; i++)
            {
                int end = i + 1 < starts.Count ? starts[i + 1].Index : json.Length;
                string block = json.Substring(starts[i].Index, end - starts[i].Index);
                var frame = new AntRig.Frame
                {
                    // El primer "patas" del bloque es la pieza; el de "origen_naroa" va después.
                    legs = LoadSprite($"{folder}/{Regex.Match(block, "\"patas\"\\s*:\\s*\"(\\w+)\"").Groups[1].Value}.png"),
                    legsBack = LoadSprite($"{folder}/{Regex.Match(block, "\"patas_fondo\"\\s*:\\s*\"(\\w+)\"").Groups[1].Value}.png"),
                };
                foreach (Match m in Regex.Matches(block, "\"(\\w+)\"\\s*:\\s*\\[\\s*(-?\\d+)\\s*,\\s*(-?\\d+)\\s*\\]"))
                {
                    var layer = LayerOf(m.Groups[1].Value);
                    singles[layer] = m.Groups[1].Value;
                    frame.offsets[(int)layer] = new Vector2Int(int.Parse(m.Groups[2].Value), -int.Parse(m.Groups[3].Value));
                }
                frame.offsets[(int)AntLayer.Helmet] = frame.offsets[(int)AntLayer.Head];
                if (frame.legs == null || frame.legsBack == null) { Debug.LogError($"[AntRig] {jsonPath}: fotograma {i + 1} sin patas"); return null; }
                frames.Add(frame);
            }
            if (frames.Count == 0) { Debug.LogError($"[AntRig] {jsonPath}: sin fotogramas"); return null; }

            string outPath = $"{OutFolder}/{char.ToUpper(prefix[0])}{prefix.Substring(1)}Rig.asset";
            var rig = AssetDatabase.LoadAssetAtPath<AntRig>(outPath);
            bool isNew = rig == null;
            if (isNew)
            {
                if (!AssetDatabase.IsValidFolder(OutFolder)) AssetDatabase.CreateFolder("Assets/_Project/Data", "Ants");
                rig = ScriptableObject.CreateInstance<AntRig>();
            }

            rig.canvas = new Vector2Int(int.Parse(canvas.Groups[1].Value), int.Parse(canvas.Groups[2].Value));
            rig.facesLeft = Regex.IsMatch(json, "\"mira\"\\s*:\\s*\"izquierda\"");
            rig.drawOrder = drawOrder.ToArray();
            rig.frames = frames.ToArray();
            rig.abdomen = Single(folder, singles, AntLayer.Abdomen);
            rig.thorax = Single(folder, singles, AntLayer.Thorax);
            rig.thorax2 = Single(folder, singles, AntLayer.Thorax2);
            rig.head = Single(folder, singles, AntLayer.Head);
            rig.mandible = Single(folder, singles, AntLayer.Mandible);
            rig.antenna = Single(folder, singles, AntLayer.Antenna);
            rig.helmet = helmet;

            if (isNew) AssetDatabase.CreateAsset(rig, outPath);
            else EditorUtility.SetDirty(rig);
            AssetDatabase.SaveAssets();
            return rig;
        }

        /// <summary>Para batchmode: Unity.exe -batchmode -quit -executeMethod Myrmutation.Ants.EditorTools.AntRigImporter.ImportObrera</summary>
        public static void ImportObrera() => Import("Assets/_Project/Art/Pixel/Ant/Obrera/obrera_rig.json");

        /// <summary>
        /// Asigna a Ant.prefab los fotogramas de la reina de Art/Pixel/Ant/Queen (queen_idle_1… y queen_walk_1…, en orden).
        /// Batchmode: -executeMethod Myrmutation.Ants.EditorTools.AntRigImporter.ApplyQueenFrames
        /// </summary>
        [MenuItem("Myrmutation/Hormiga/Asignar fotogramas de la reina")]
        public static void ApplyQueenFrames()
        {
            var root = PrefabUtility.LoadPrefabContents(AntPrefab);
            try
            {
                var visual = new SerializedObject(root.GetComponent<AntVisual>());
                Assign("queenIdle", "queen_idle");
                Assign("queenWalk", "queen_walk");
                visual.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, AntPrefab);

                void Assign(string field, string prefix)
                {
                    var frames = new List<Sprite>();
                    for (Sprite s; (s = LoadSprite($"{QueenFolder}/{prefix}_{frames.Count + 1}.png")) != null;) frames.Add(s);
                    if (frames.Count == 0) throw new FileNotFoundException($"[AntVisual] No hay {prefix}_1.png en {QueenFolder}");
                    var array = visual.FindProperty(field);
                    array.arraySize = frames.Count;
                    for (int i = 0; i < frames.Count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static Sprite Single(string folder, Dictionary<AntLayer, string> names, AntLayer layer) =>
            names.TryGetValue(layer, out var n) ? LoadSprite($"{folder}/{n}.png") : null;

        private static Sprite LoadSprite(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

        /// <summary>Capa a partir del nombre de la pieza en el json (obrera_torax_2 → Thorax2…).</summary>
        public static AntLayer LayerOf(string name)
        {
            if (name.Contains("patas_fondo")) return AntLayer.LegsBack;
            if (name.Contains("patas")) return AntLayer.Legs;
            if (name.Contains("abdomen")) return AntLayer.Abdomen;
            if (name.Contains("torax_2")) return AntLayer.Thorax2;
            if (name.Contains("torax")) return AntLayer.Thorax;
            if (name.Contains("cabeza")) return AntLayer.Head;
            if (name.Contains("mandibula")) return AntLayer.Mandible;
            if (name.Contains("antena")) return AntLayer.Antenna;
            if (name.Contains("casco")) return AntLayer.Helmet;
            throw new System.ArgumentException($"[AntRig] Capa desconocida: {name}");
        }
    }
}
