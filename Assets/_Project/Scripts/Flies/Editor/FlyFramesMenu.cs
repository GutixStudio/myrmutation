using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Myrmutation.Flies.EditorTools
{
    /// <summary>
    /// D15 · Asigna a Resources/Flies/Fly.prefab los fotogramas de Art/Pixel/Fly (fly_volar_1…, fly_posada_1…, fly_poner_1…
    /// y fly_muerte_1…, en orden).
    /// Batchmode: -executeMethod Myrmutation.Flies.EditorTools.FlyFramesMenu.ApplyFlyFrames
    /// </summary>
    public static class FlyFramesMenu
    {
        public const string FlyPrefab = "Assets/_Project/Resources/Flies/Fly.prefab";
        public const string FlyFolder = "Assets/_Project/Art/Pixel/Fly";

        [MenuItem("Myrmutation/Mosca/Asignar fotogramas de la mosca")]
        public static void ApplyFlyFrames()
        {
            var root = PrefabUtility.LoadPrefabContents(FlyPrefab);
            try
            {
                var fly = new SerializedObject(root.GetComponent<Fly>());
                Assign("flyFrames", "fly_volar");
                Assign("landedFrames", "fly_posada");
                Assign("layFrames", "fly_poner");
                Assign("deathFrames", "fly_muerte");
                fly.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, FlyPrefab);

                void Assign(string field, string prefix)
                {
                    var frames = new List<Sprite>();
                    for (Sprite s; (s = AssetDatabase.LoadAssetAtPath<Sprite>($"{FlyFolder}/{prefix}_{frames.Count + 1}.png")) != null;)
                        frames.Add(s);
                    if (frames.Count == 0) throw new FileNotFoundException($"[Mosca] No hay {prefix}_1.png en {FlyFolder}");
                    var array = fly.FindProperty(field);
                    array.arraySize = frames.Count;
                    for (int i = 0; i < frames.Count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
