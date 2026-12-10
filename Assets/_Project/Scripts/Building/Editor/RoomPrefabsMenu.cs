#if UNITY_EDITOR
using Myrmutation.Core;
using Myrmutation.Core.Data;
using UnityEditor;
using UnityEngine;

namespace Myrmutation.Building.EditorTools
{
    /// <summary>
    /// Menú Myrmutation → Salas → Crear prefabs de salas (A10). Por cada RoomData de Data/Rooms crea o rehace
    /// Prefabs/Rooms/&lt;nombre&gt;.prefab y lo asigna en RoomData.prefab. Pivote en la esquina inferior izquierda de la huella:
    /// - Art: RoomData.sprite estirado a la huella, detrás de las hormigas
    /// - Front: solo en las salas de la cueva (21 × 12): marco de la cueva delante de las hormigas, translúcido
    /// - WorkPoint: centro del suelo, a la altura de GroundPoint de la fila de nodos (RoomSpawner lo recoloca exacto)
    /// - DoorLeft / DoorRight: centro de las 3 filas inferiores de la primera y la última columna
    /// Las salas de 21 × 12 usan la cueva de Naroa (Art/Pixel/Rooms/sala_cueva_fondo y _frente), bajada CaveArtOffsetPx para que
    /// su suelo dibujado caiga en el de la huella (RoomData.sprite; floorOffsetPx a 0). Myrmutation → Salas → Poner la cueva...
    /// la pone en los prefabs que ya existen sin rehacerlos (conserva WorkPoint, puertas, Room y lo que se haya añadido a mano).
    /// También en batchmode: -executeMethod Myrmutation.Building.EditorTools.RoomPrefabsMenu.CreatePrefabs (o .ApplyCave)
    /// </summary>
    public static class RoomPrefabsMenu
    {
        private const string DataFolder = "Assets/_Project/Data/Rooms";
        private const string PrefabFolder = "Assets/_Project/Prefabs/Rooms";
        private const string Tag = "[A10]";

        // Valores por defecto de NestGrid.cellSize y GridNavigator.lowerAmount: solo para colocar el WorkPoint del prefab.
        private const float CellSize = 0.25f;
        private const float LowerAmount = 0.2f;
        // Por debajo de las hormigas (10+) y por encima del Tilemap del hormiguero (−10).
        private const int ArtOrder = 3;

        // Cueva de Naroa, común a las salas de 21 × 12 (no a la Sala Real).
        private const string CaveBackPath = "Assets/_Project/Art/Pixel/Rooms/sala_cueva_fondo.png";
        private const string CaveFrontPath = "Assets/_Project/Art/Pixel/Rooms/sala_cueva_frente.png";
        private static readonly Vector2Int CaveFootprint = new Vector2Int(21, 12);
        // El suelo dibujado acaba en la fila 168 de 192: el dibujo baja 24 px para que caiga en el suelo de la huella (el de los
        // túneles) y las hormigas no suban. Sobresale por debajo dentro del anillo de pared (NestGrid.RoomWallThickness), que no se excava.
        private const int CaveArtOffsetPx = 24;
        // Delante de hormigas (10–59) y arañas (60); detrás de MutationVisual (100), iconos de sala (150), burbuja (200) y modo Construcción (300).
        private const int FrontOrder = 70;
        private const float FrontOpacity = 0.65f;

        [MenuItem("Myrmutation/Salas/Crear prefabs de salas")]
        public static void CreatePrefabs()
        {
            if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets/_Project/Prefabs", "Rooms");

            foreach (var data in AllRoomData())
            {
                if (IsCave(data)) SetCaveData(data);
                var root = Build(data);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/{data.name}.prefab");
                Object.DestroyImmediate(root);

                data.prefab = prefab;
                EditorUtility.SetDirty(data);
                Debug.Log($"{Tag} {prefab.name}: {data.footprint.x}×{data.footprint.y} casillas");
            }
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Myrmutation/Salas/Poner la cueva en las salas de 21 × 12")]
        public static void ApplyCave()
        {
            foreach (var data in AllRoomData())
            {
                if (!IsCave(data) || data.prefab == null) continue;
                SetCaveData(data);
                string path = AssetDatabase.GetAssetPath(data.prefab);
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var art = root.transform.Find("Art");
                    if (art == null) art = Stretched(root, "Art", data.sprite, Footprint(data), ArtOrder).transform;
                    else Fit(art.GetComponent<SpriteRenderer>(), data.sprite, Footprint(data));
                    LowerCave(art);
                    var oldFront = root.transform.Find("Front");
                    if (oldFront != null) Object.DestroyImmediate(oldFront.gameObject);
                    AddFront(root, data);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
                Debug.Log($"{Tag} {data.name}: cueva puesta (bajada {CaveArtOffsetPx} px, frente al {FrontOpacity:P0})");
            }
            AssetDatabase.SaveAssets();
        }

        private static System.Collections.Generic.IEnumerable<RoomData> AllRoomData()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:RoomData", new[] { DataFolder }))
                yield return AssetDatabase.LoadAssetAtPath<RoomData>(AssetDatabase.GUIDToAssetPath(guid));
        }

        private static bool IsCave(RoomData data) => data.footprint == CaveFootprint && data.type != RoomType.Royal;

        private static void SetCaveData(RoomData data)
        {
            data.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(CaveBackPath);
            data.floorOffsetPx = 0;   // el suelo lo pone el dibujo, bajado CaveArtOffsetPx
            EditorUtility.SetDirty(data);
        }

        private static Vector2 Footprint(RoomData data) => (Vector2)data.footprint * CellSize;

        private static GameObject Build(RoomData data)
        {
            var root = new GameObject(data.name);
            var art = data.sprite != null ? Stretched(root, "Art", data.sprite, Footprint(data), ArtOrder) : null;
            if (IsCave(data))
            {
                if (art != null) LowerCave(art.transform);
                AddFront(root, data);
            }

            var work = Marker(root, "WorkPoint", new Vector2((data.footprint.x / 2 + 0.5f) * CellSize, 1.5f * CellSize - LowerAmount));
            Marker(root, "DoorLeft", new Vector2(0.5f, 1.5f) * CellSize);
            Marker(root, "DoorRight", new Vector2(data.footprint.x - 0.5f, 1.5f) * CellSize);

            var room = root.AddComponent<Room>();
            var so = new SerializedObject(room);
            so.FindProperty("data").objectReferenceValue = data;
            so.FindProperty("workPoint").objectReferenceValue = work;
            so.ApplyModifiedPropertiesWithoutUndo();
            return root;
        }

        // Sin collider ni nada que reciba toques: la selección de hormigas y salas es por posición (AntSelection, RoomSpawner.RoomAt).
        private static void AddFront(GameObject root, RoomData data)
        {
            var sr = Stretched(root, "Front", AssetDatabase.LoadAssetAtPath<Sprite>(CaveFrontPath), Footprint(data), FrontOrder);
            sr.color = new Color(1f, 1f, 1f, FrontOpacity);
            LowerCave(sr.transform);
        }

        private static void LowerCave(Transform layer) => layer.localPosition += Vector3.down * (CaveArtOffsetPx / (float)PixelArt.PPU);

        // Sprite con su esquina inferior izquierda en el pivote del prefab y escalado a 'size' unidades.
        private static SpriteRenderer Stretched(GameObject root, string name, Sprite sprite, Vector2 size, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = order;
            Fit(sr, sprite, size);
            return sr;
        }

        private static void Fit(SpriteRenderer sr, Sprite sprite, Vector2 size)
        {
            sr.sprite = sprite;
            Bounds b = sprite.bounds;
            var scale = new Vector3(size.x / b.size.x, size.y / b.size.y, 1f);
            sr.transform.localScale = scale;
            sr.transform.localPosition = new Vector3(-b.min.x * scale.x, -b.min.y * scale.y, 0f);
        }

        private static Transform Marker(GameObject root, string name, Vector2 local)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root.transform, false);
            t.localPosition = local;
            return t;
        }
    }
}
#endif
