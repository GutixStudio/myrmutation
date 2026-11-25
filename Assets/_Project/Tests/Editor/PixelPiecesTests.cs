using System.Linq;
using System.Reflection;
using Myrmutation.Building;
using Myrmutation.Building.EditorTools;
using Myrmutation.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Myrmutation.Tests
{
    /// <summary>
    /// EditMode. Piezas del túnel en pixel art (A13): las de Nest.prefab (NestRenderer) y las del plano
    /// (Art/Pixel/Tiles/Blueprint, generadas desde ellas y asignadas por el menú del modo Construcción) son 15 por juego, una por máscara,
    /// de 16 × 16 px a PPU 64 con filtro Point, así que cada una ocupa exactamente una casilla (0,25 u).
    /// Medir solo 0,25 u no basta: las piezas antiguas (80 px a PPU 320) también miden eso.
    /// </summary>
    public class PixelPiecesTests
    {
        private const string NestPrefab = "Assets/_Project/Prefabs/Nest.prefab";
        private const string TilesFolder = "Assets/_Project/Art/Pixel/Tiles";
        private const string BlueprintFolder = "Assets/_Project/Art/Pixel/Tiles/Blueprint";
        private const string InteriorFolder = "Assets/_Project/Art/Pixel/Tiles/Interior";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;

        // ================= INTERIOR OSCURO (A17b) =================
        // Hormiguero real (NestGrid por defecto) con su NestRenderer; las casillas se excavan en la roca, lejos del nido inicial.

        private GameObject world;
        private NestGrid grid;
        private NestRenderer nestRenderer;
        private UnityEngine.Tilemaps.Tilemap tilemap;

        [TearDown]
        public void TearDown()
        {
            if (world == null) return;
            Object.DestroyImmediate(world);
            typeof(NestGrid).GetProperty("Instance").SetValue(null, null);
        }

        private void BuildWorld()
        {
            world = new GameObject("Nido (test)");
            grid = world.AddComponent<NestGrid>();
            typeof(NestGrid).GetMethod("Reset", Private).Invoke(grid, null);
            typeof(NestGrid).GetMethod("Awake", Private).Invoke(grid, null);

            var tileGrid = new GameObject("Grid", typeof(Grid));
            tileGrid.transform.SetParent(world.transform);
            tilemap = new GameObject("Tilemap").AddComponent<UnityEngine.Tilemaps.Tilemap>();
            tilemap.transform.SetParent(tileGrid.transform);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NestPrefab).GetComponentInChildren<NestRenderer>(true);
            var so = new SerializedObject(prefab);
            nestRenderer = world.AddComponent<NestRenderer>();
            typeof(NestRenderer).GetField("nest", Private).SetValue(nestRenderer, grid);
            typeof(NestRenderer).GetField("tilemap", Private).SetValue(nestRenderer, tilemap);
            typeof(NestRenderer).GetField("pieces", Private).SetValue(nestRenderer, Sprites(so.FindProperty("pieces")));
            typeof(NestRenderer).GetField("interiorPieces", Private).SetValue(nestRenderer, Sprites(so.FindProperty("interiorPieces")));
            typeof(NestRenderer).GetMethod("Awake", Private).Invoke(nestRenderer, null);
        }

        private static Sprite[] Sprites(SerializedProperty list) =>
            Enumerable.Range(0, list.arraySize).Select(i => list.GetArrayElementAtIndex(i).objectReferenceValue as Sprite).ToArray();

        private void Dig(int x0, int y0, int w, int h)
        {
            foreach (var c in new RectInt(x0, y0, w, h).allPositionsWithin)
            {
                Assert.AreEqual(CellType.Solid, grid.Get(c), $"{c} tenía que ser tierra sin excavar");
                grid.Set(c, CellType.Dug);
            }
        }

        private bool Deep(int x, int y) => (bool)typeof(NestRenderer).GetMethod("IsDeep", Private).Invoke(nestRenderer, new object[] { x, y });

        private string PieceAt(int x, int y) =>
            ((UnityEngine.Tilemaps.Tile)typeof(NestRenderer).GetMethod("TileAt", Private).Invoke(nestRenderer, new object[] { x, y })).sprite.name;

        private static int Variant(int x, int y) => (((x * 73856093) ^ (y * 19349663)) & 0x7fffffff) % 3;

        [Test]
        public void Profunda_BloqueAislado3x3_SoloLaCentral()
        {
            BuildWorld();
            Dig(10, 10, 3, 3);
            foreach (var c in new RectInt(9, 9, 5, 5).allPositionsWithin)
                Assert.AreEqual(c == new Vector2Int(11, 11), Deep(c.x, c.y), $"{c}");
        }

        [Test]
        public void Profunda_TunelDe3_SoloLaFilaCentral()
        {
            BuildWorld();
            Dig(10, 10, 11, 3);   // x 10–20, y 10–12
            for (int x = 11; x <= 19; x++)
            {
                Assert.IsTrue(Deep(x, 11), $"centro ({x}, 11)");
                Assert.IsFalse(Deep(x, 10), $"borde de abajo ({x}, 10)");
                Assert.IsFalse(Deep(x, 12), $"borde de arriba ({x}, 12)");
            }
            Assert.IsFalse(Deep(10, 11), "extremo izquierdo");
            Assert.IsFalse(Deep(20, 11), "extremo derecho");
            Assert.IsFalse(Deep(0, 0), "fuera del mapa o en el borde");
        }

        // Bloque de 5 × 5 (x, y 10–14): profundas las del 3 × 3 de dentro (11–13).
        [TestCase(14, 14, "0001")]   // solo abajo-izq. (13, 13)
        [TestCase(11, 12, "0110")]   // arriba-der. (11, 12) y abajo-der. (11, 11)
        [TestCase(12, 12, "1111")]   // las 4 esquinas en 11–12
        public void Interior_EligeLaMascaraDeProfundidad(int x, int y, string depth)
        {
            BuildWorld();
            Dig(10, 10, 5, 5);
            Dig(20, 10, 2, 2);   // túnel de 2: piezas 1111 sin ninguna casilla profunda
            Assert.AreEqual($"ms_1111_d{depth}_{Variant(x, y)}", PieceAt(x, y));
            Assert.AreEqual("ms_1111", PieceAt(21, 11), "pieza 1111 sin esquinas profundas");
            Assert.AreEqual("ms_1100", PieceAt(12, 10), "el borde no cambia");
        }

        [Test]
        public void Interior_VarianteDeterminista()
        {
            BuildWorld();
            Dig(10, 10, 5, 5);
            Assert.AreEqual(PieceAt(12, 12), PieceAt(12, 12), "misma posición, misma pieza");
            var variants = Enumerable.Range(0, 30)
                .Select(i => (int)typeof(NestRenderer).GetMethod("InteriorVariant", Private).Invoke(null, new object[] { 20 + i * 7, 5 + i * 3 }))
                .ToArray();
            CollectionAssert.AreEqual(variants, Enumerable.Range(0, 30).Select(i => Variant(20 + i * 7, 5 + i * 3)), "fórmula pedida");
            Assert.GreaterOrEqual(variants.Distinct().Count(), 2, "en 30 posiciones, al menos 2 variantes");
        }

        [Test]
        public void Interior_Hay45VariantesDe16x16_YElPrefabLasTiene()
        {
            var sprites = AssetDatabase.FindAssets("t:Sprite", new[] { InteriorFolder })
                .Select(g => AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            var expected = Enumerable.Range(1, 15).SelectMany(m =>
                Enumerable.Range(0, 3).Select(v => $"ms_1111_d{System.Convert.ToString(m, 2).PadLeft(4, '0')}_{v}")).ToArray();
            CollectionAssert.AreEquivalent(expected, sprites.Select(s => s.name));
            foreach (var s in sprites)
            {
                Assert.AreEqual(new Vector2(16f, 16f), s.rect.size, $"{s.name}: 16 × 16 px");
                Assert.AreEqual(PixelArt.PPU, s.pixelsPerUnit, 1e-4f, $"{s.name}: PPU");
                Assert.AreEqual(FilterMode.Point, s.texture.filterMode, $"{s.name}: filtro");
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NestPrefab).GetComponentInChildren<NestRenderer>(true);
            var assigned = Sprites(new SerializedObject(prefab).FindProperty("interiorPieces"));
            CollectionAssert.AllItemsAreNotNull(assigned, "Nest.prefab: interiorPieces sin referencias rotas");
            CollectionAssert.AreEquivalent(expected, assigned.Select(s => s.name), "Nest.prefab: las 45");
        }

        // Al cavar (15, 12), (14, 11) pasa a profunda: la pieza (14, 11), con una esquina a 2 casillas de lo cavado
        // (13, 10), pasa de d1000 a d1100. Antes solo se repintaban las piezas de dy 0–1.
        [Test]
        public void Interior_ExcavarRepintaLaPiezaA2Casillas()
        {
            BuildWorld();
            Dig(10, 10, 5, 5);
            Dig(15, 10, 1, 2);
            Dig(15, 13, 1, 2);
            typeof(NestRenderer).GetMethod("OnEnable", Private).Invoke(nestRenderer, null);
            typeof(NestRenderer).GetMethod("Start", Private).Invoke(nestRenderer, null);
            try
            {
                var piece = new Vector3Int(14, 11, 0);
                Assert.AreEqual($"ms_1111_d1000_{Variant(14, 11)}", tilemap.GetSprite(piece).name, "antes");
                grid.Set(new Vector2Int(15, 12), CellType.Dug);
                Assert.AreEqual($"ms_1111_d1100_{Variant(14, 11)}", tilemap.GetSprite(piece).name, "después");
            }
            finally { typeof(NestRenderer).GetMethod("OnDisable", Private).Invoke(nestRenderer, null); }
        }

        [Test]
        public void NestRenderer_UsaLas15PiezasDelKit()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NestPrefab);
            Assert.IsNotNull(prefab, NestPrefab);
            var renderer = prefab.GetComponentInChildren<NestRenderer>(true);
            var nest = prefab.GetComponentInChildren<NestGrid>(true);
            Assert.IsNotNull(renderer, "NestRenderer en el prefab");
            Assert.IsNotNull(nest, "NestGrid en el prefab");

            var list = new SerializedObject(renderer).FindProperty("pieces");
            var pieces = Enumerable.Range(0, list.arraySize)
                .Select(i => list.GetArrayElementAtIndex(i).objectReferenceValue as Sprite).ToArray();
            CheckSet(pieces, "", nest.CellSize);
            foreach (var s in pieces)
                StringAssert.StartsWith(TilesFolder + "/", AssetDatabase.GetAssetPath(s), $"{s.name} sale del kit");
        }

        [TestCase("_bp")]
        [TestCase("_line")]
        public void Plano_Hay15PiezasPorJuego(string suffix)
        {
            var pieces = AssetDatabase.FindAssets("t:Sprite", new[] { BlueprintFolder })
                .SelectMany(g => AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(g)).OfType<Sprite>())
                .Where(s => s.name.StartsWith("ms_") && s.name.EndsWith(suffix))
                .ToArray();
            CheckSet(pieces, suffix, 0.25f);
        }

        // Si cambia el arte de una pieza y no se vuelve a generar el plano (Myrmutation → Pixel art → Generar piezas del plano).
        [Test]
        public void Plano_CoincideConLaFormaDeCadaPieza()
        {
            var tiles = System.IO.Directory.GetFiles(TilesFolder, "ms_*.png");
            Assert.AreEqual(15, tiles.Length, "piezas del túnel");
            foreach (var path in tiles)
            {
                string name = System.IO.Path.GetFileNameWithoutExtension(path);
                var tile = ReadPixels(path, out int w, out int h);
                BuildModeSetupMenu.BlueprintMasks(tile, w, h, out var fill, out var line);
                CollectionAssert.AreEqual(fill, ReadPixels($"{BlueprintFolder}/{name}_bp.png", out _, out _), $"{name}_bp");
                CollectionAssert.AreEqual(line, ReadPixels($"{BlueprintFolder}/{name}_line.png", out _, out _), $"{name}_line");
            }
        }

        // Contorno: opaco junto a transparente; el borde de la imagen no cuenta.
        [Test]
        public void BlueprintMasks_ContornoSoloJuntoAlHueco()
        {
            var clear = new Color32(0, 0, 0, 0);
            var solid = new Color32(90, 60, 30, 255);
            var white = new Color32(255, 255, 255, 255);
            BuildModeSetupMenu.BlueprintMasks(new[] { solid, solid, clear }, 3, 1, out var fill, out var line);
            CollectionAssert.AreEqual(new[] { white, white, clear }, fill);
            CollectionAssert.AreEqual(new[] { clear, white, clear }, line);
        }

        private static Color32[] ReadPixels(string path, out int width, out int height)
        {
            var texture = new Texture2D(2, 2);
            texture.LoadImage(System.IO.File.ReadAllBytes(path));
            var pixels = texture.GetPixels32();
            width = texture.width;
            height = texture.height;
            Object.DestroyImmediate(texture);
            return pixels;
        }

        // 15 piezas, una por máscara 1–15 (la 0 no se dibuja), cada una de una casilla en pixel art.
        private static void CheckSet(Sprite[] pieces, string suffix, float cellSize)
        {
            Assert.AreEqual(15, pieces.Length, $"piezas ms_XXXX{suffix}");
            CollectionAssert.AllItemsAreNotNull(pieces);
            var masks = pieces.Select(s => s.name).ToArray();
            CollectionAssert.AreEquivalent(
                Enumerable.Range(1, 15).Select(m => "ms_" + System.Convert.ToString(m, 2).PadLeft(4, '0') + suffix), masks,
                "una pieza por máscara, con el nombre exacto (sin trozos _0, _1 de un corte automático)");

            foreach (var s in pieces)
            {
                Assert.AreEqual(new Vector2(16f, 16f), s.rect.size, $"{s.name}: 16 × 16 px");
                Assert.AreEqual(PixelArt.PPU, s.pixelsPerUnit, 1e-4f, $"{s.name}: PPU");
                Assert.AreEqual(FilterMode.Point, s.texture.filterMode, $"{s.name}: filtro");
                Assert.AreEqual(cellSize, s.bounds.size.x, 1e-5f, $"{s.name}: ancho en el mundo");
                Assert.AreEqual(cellSize, s.bounds.size.y, 1e-5f, $"{s.name}: alto en el mundo");
                Assert.AreEqual(Vector3.zero, s.bounds.center, $"{s.name}: centrada (pivote en el centro, como el Tilemap)");
            }
        }
    }
}
