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
    /// - Front: solo en las salas de la cueva: marco de la cueva delante de las hormigas, translúcido
    /// - WorkPoint: centro del suelo, a la altura de GroundPoint de la fila de nodos (RoomSpawner lo recoloca exacto)
    /// - DoorLeft / DoorRight: centro de las 3 filas inferiores de la primera y la última columna
    /// Las salas de 21 × 12 usan arte de Naroa (Art/Pixel/Rooms): el Festín, el Jardín de hongos y la Despensa, su dibujo de una
    /// capa (room_feast, room_fungus, room_storage); las demás, la cueva (sala_cueva_fondo y _frente). El dibujo baja
    /// RoomData.artOffsetPx para que su suelo dibujado caiga en el de la huella (floorOffsetPx a 0). Myrmutation → Salas → Poner el arte... lo pone en los
    /// prefabs que ya existen sin rehacerlos (conserva WorkPoint, puertas, Room y lo que se haya añadido a mano).
    /// También en batchmode: -executeMethod Myrmutation.Building.EditorTools.RoomPrefabsMenu.CreatePrefabs (o .ApplyArt)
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

        // Arte de Naroa en las salas de 21 × 12 (no en la Sala Real): cueva en dos capas, salvo las que tienen su propio dibujo.
        private const string CaveBackPath = "Assets/_Project/Art/Pixel/Rooms/sala_cueva_fondo.png";
        private const string CaveFrontPath = "Assets/_Project/Art/Pixel/Rooms/sala_cueva_frente.png";
        private const string FeastArtPath = "Assets/_Project/Art/Pixel/Rooms/room_feast.png";
        private const string FungusArtPath = "Assets/_Project/Art/Pixel/Rooms/room_fungus.png";
        private const string StorageArtPath = "Assets/_Project/Art/Pixel/Rooms/room_storage.png";
        private static readonly Vector2Int NaroaFootprint = new Vector2Int(21, 12);
        // Suelo dibujado de la cueva en la fila 168 de 192, el del Festín y Hongos en la 188 y el de la Despensa en la 164: el dibujo
        // baja para que caiga en la 192, el suelo de la huella (el de los túneles), y las hormigas no suban. Lo que sobresale cae en
        // el anillo de pared, que no se excava.
        private const int CaveArtOffsetPx = 24;
        private const int OwnArtOffsetPx = 4;
        private const int StorageArtOffsetPx = 28;   // sin bajar en el PNG para no cortarle el suelo
        // Delante de hormigas (10–59) y arañas (60); detrás de MutationVisual (100), iconos de sala (150), burbuja (200) y modo Construcción (300).
        private const int FrontOrder = 70;
        private const float FrontOpacity = 0.65f;

        [MenuItem("Myrmutation/Salas/Crear prefabs de salas")]
        public static void CreatePrefabs()
        {
            if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets/_Project/Prefabs", "Rooms");

            foreach (var data in AllRoomData())
            {
                if (UsesNaroaArt(data)) SetArtData(data);
                var root = Build(data);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/{data.name}.prefab");
                Object.DestroyImmediate(root);

                data.prefab = prefab;
                EditorUtility.SetDirty(data);
                Debug.Log($"{Tag} {prefab.name}: {data.footprint.x}×{data.footprint.y} casillas");
            }
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Myrmutation/Salas/Poner el arte en las salas de 21 × 12")]
        public static void ApplyArt()
        {
            foreach (var data in AllRoomData())
            {
                if (!UsesNaroaArt(data) || data.prefab == null) continue;
                SetArtData(data);
                string path = AssetDatabase.GetAssetPath(data.prefab);
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var art = root.transform.Find("Art");
                    if (art == null) art = Stretched(root, "Art", data.sprite, Footprint(data), ArtOrder).transform;
                    else Fit(art.GetComponent<SpriteRenderer>(), data.sprite, Footprint(data));
                    Lower(art, data);
                    var oldFront = root.transform.Find("Front");
                    if (oldFront != null) Object.DestroyImmediate(oldFront.gameObject);
                    if (IsCave(data)) AddFront(root, data);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
                Debug.Log($"{Tag} {data.name}: {data.sprite.name} (bajado {data.artOffsetPx} px{(IsCave(data) ? $", frente al {FrontOpacity:P0}" : "")})");
            }
            AssetDatabase.SaveAssets();
        }

        private static System.Collections.Generic.IEnumerable<RoomData> AllRoomData()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:RoomData", new[] { DataFolder }))
                yield return AssetDatabase.LoadAssetAtPath<RoomData>(AssetDatabase.GUIDToAssetPath(guid));
        }

        private static bool UsesNaroaArt(RoomData data) => data.footprint == NaroaFootprint && data.type != RoomType.Royal;

        // Dibujo propio de una sala en una sola capa y lo que baja, o path null si usa la cueva.
        private static (string path, int offsetPx) OwnArt(RoomData data) => data.type switch
        {
            RoomType.Feast => (FeastArtPath, OwnArtOffsetPx),
            RoomType.FungusGarden => (FungusArtPath, OwnArtOffsetPx),
            RoomType.Storage => (StorageArtPath, StorageArtOffsetPx),
            _ => (null, CaveArtOffsetPx)
        };

        private static bool IsCave(RoomData data) => UsesNaroaArt(data) && OwnArt(data).path == null;

        private static void SetArtData(RoomData data)
        {
            var (own, offsetPx) = OwnArt(data);
            data.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(own ?? CaveBackPath);
            data.artOffsetPx = offsetPx;
            data.floorOffsetPx = 0;   // el suelo lo pone el dibujo, bajado artOffsetPx
            EditorUtility.SetDirty(data);
        }

        private static Vector2 Footprint(RoomData data) => (Vector2)data.footprint * CellSize;

        private static GameObject Build(RoomData data)
        {
            var root = new GameObject(data.name);
            var art = data.sprite != null ? Stretched(root, "Art", data.sprite, Footprint(data), ArtOrder) : null;
            if (art != null) Lower(art.transform, data);
            if (IsCave(data)) AddFront(root, data);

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
            Lower(sr.transform, data);
        }

        private static void Lower(Transform layer, RoomData data) => layer.localPosition += Vector3.down * (data.artOffsetPx / (float)PixelArt.PPU);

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
