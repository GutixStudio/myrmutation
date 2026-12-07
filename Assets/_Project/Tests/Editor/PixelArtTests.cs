using System.Reflection;
using Myrmutation.Ants;
using Myrmutation.Building;
using Myrmutation.Core;
using Myrmutation.Core.EditorTools;
using Myrmutation.Genetics;
using Myrmutation.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Myrmutation.Tests
{
    /// <summary>
    /// EditMode. Base técnica de pixel art (A13): tamaño ortográfico y ajuste a la rejilla de la cámara con zoom entero,
    /// niveles de zoom 1–4, cercanía de las burbujas de estado, escala de la UI, importación del arte de la hormiga y
    /// reparto de las hormigas en las salas.
    /// </summary>
    public class PixelArtTests
    {
        private static readonly Vector2Int[] Resolutions = { new Vector2Int(1920, 1080), new Vector2Int(2400, 1080), new Vector2Int(1280, 720) };

        [Test]
        public void TamanoOrtografico_CadaPixelDeArteMideZPixelesDePantalla()
        {
            foreach (var r in Resolutions)
                for (int z = CameraController.MinZoomLevel; z <= CameraController.MaxZoomLevel; z++)
                {
                    float size = CameraController.OrthoSize(r.y, z);
                    Assert.AreEqual(PixelArt.PPU * z, r.y / (2f * size), 1e-3f, $"{r.x}×{r.y}, z = {z}");
                    Assert.AreEqual(z, CameraController.ZoomLevelOf(size, r.y), $"{r.x}×{r.y}, z = {z}: nivel de vuelta");
                }
            Assert.AreEqual(8.4375f, CameraController.OrthoSize(1080, 1), 1e-5f);
            Assert.AreEqual(5.625f, CameraController.OrthoSize(720, 1), 1e-5f);
        }

        [Test]
        public void AjusteALaRejilla_CaeEnUnPixelDePantallaYNoMueveZ()
        {
            var p = new Vector3(1.2345f, -0.7771f, -10f);
            foreach (var r in Resolutions)
                for (int z = CameraController.MinZoomLevel; z <= CameraController.MaxZoomLevel; z++)
                {
                    Vector3 s = CameraController.SnapToScreenPixels(p, z);
                    float px = PixelArt.PPU * z;
                    Assert.AreEqual(Mathf.Round(s.x * px), s.x * px, 1e-3f, $"{r.x}×{r.y}, z = {z}: x");
                    Assert.AreEqual(Mathf.Round(s.y * px), s.y * px, 1e-3f, $"{r.x}×{r.y}, z = {z}: y");
                    Assert.LessOrEqual(Mathf.Abs(s.x - p.x), 0.5f / px + 1e-6f);
                    Assert.AreEqual(p.z, s.z);
                }
        }

        [Test]
        public void NivelesDeZoom_SeQuedanEntre1y4()
        {
            for (int min = -2; min <= 7; min++)
                for (int z = -3; z <= 8; z++)
                {
                    int c = CameraController.ClampZoom(z, min);
                    Assert.That(c, Is.InRange(CameraController.MinZoomLevel, CameraController.MaxZoomLevel), $"z = {z}, min = {min}");
                }
            foreach (var r in Resolutions)
                foreach (var map in new[] { new Vector2(1f, 1f), new Vector2(20f, 20f), new Vector2(500f, 500f) })
                    Assert.That(CameraController.MinFittingZoom(map, r.x, r.y), Is.InRange(1, 4), $"{r.x}×{r.y}, mapa {map}");

            Assert.AreEqual(1, CameraController.MinFittingZoom(new Vector2(500f, 500f), 1920, 1080), "mapa grande: se puede alejar del todo");
            Assert.AreEqual(2, CameraController.MinFittingZoom(new Vector2(20f, 20f), 1920, 1080), "a z = 1 se vería 30 u de ancho");
            Assert.AreEqual(4, CameraController.MinFittingZoom(new Vector2(1f, 1f), 1920, 1080), "no cabe ninguno: el más cercano");
        }

        [Test]
        public void BurbujaDeEstado_CercaDesdeElNivel3()
        {
            foreach (var r in Resolutions)
                for (int z = 1; z <= 4; z++)
                    Assert.AreEqual(z >= 3, AntStatusBubble.IsCloseZoom(CameraController.OrthoSize(r.y, z), r.y, 3), $"{r.x}×{r.y}, z = {z}");
        }

        [TestCase(1080, 4)]
        [TestCase(720, 3)]
        [TestCase(480, 2)]
        [TestCase(2160, 6)]
        public void EscalaDeLaUI_EnteraEntre2y6(int height, int expected) =>
            Assert.AreEqual(expected, PixelCanvasScaler.ScaleFor(height, 270, 2, 6));


        private const string AntArt = "Assets/_Project/Art/Pixel/Ant";
        private const string AntPrefab = "Assets/_Project/Prefabs/Ants/Ant.prefab";

        [Test]
        public void ArteDeLaHormiga_PixelArtConPivoteEnLosPiesYElCentro()
        {
            Assert.AreEqual(new Vector2(0.5f, 0f), PixelArtImporter.AntPivot(32));
            Assert.AreEqual(new Vector2(0.4f, 0f), PixelArtImporter.AntPivot(40), "margen a la derecha: la hormiga no se mueve");

            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { AntArt });
            Assert.GreaterOrEqual(guids.Length, 7);
            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.GetSourceTextureWidthAndHeight(out int w, out _);
                var s = new TextureImporterSettings();
                imp.ReadTextureSettings(s);
                Assert.AreEqual(SpriteImportMode.Single, imp.spriteImportMode, path);
                Assert.AreEqual(PixelArt.PPU, imp.spritePixelsPerUnit, path);
                Assert.AreEqual(FilterMode.Point, imp.filterMode, path);
                Assert.AreEqual(TextureImporterCompression.Uncompressed, imp.textureCompression, path);
                Assert.AreEqual((int)SpriteAlignment.Custom, s.spriteAlignment, path);
                Assert.AreEqual(PixelArtImporter.AntPivot(w), s.spritePivot, path);
            }
        }

        [Test]
        public void BrilloDeMutacion_SoloCuentaRenderersActivosConSprite()
        {
            var root = new GameObject("Hormiga (test)");
            var tex = new Texture2D(64, 64);
            try
            {
                var sprite = Sprite.Create(tex, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), PixelArt.PPU);
                SpriteRenderer New(float x, bool withSprite)
                {
                    var sr = new GameObject("sr").AddComponent<SpriteRenderer>();
                    sr.transform.SetParent(root.transform, false);
                    sr.transform.localPosition = new Vector3(x, 0f, 0f);
                    if (withSprite) sr.sprite = sprite;
                    return sr;
                }
                var visible = New(0f, true);
                New(5f, true).enabled = false;            // forma antigua oculta
                New(-5f, true).gameObject.SetActive(false);
                New(9f, false);                           // capa vacía (antenas)

                var method = typeof(MutationVisual).GetMethod("GetBounds", BindingFlags.Static | BindingFlags.NonPublic);
                var b = (Bounds)method.Invoke(null, new object[] { root.GetComponentsInChildren<SpriteRenderer>(true), Vector3.zero });
                Assert.AreEqual(visible.bounds.center, b.center);
                Assert.AreEqual(visible.bounds.size, b.size);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(tex);
            }
        }

        [Test]
        public void AntSpread_SinDesplazamientoAlAzar_YOrdenEstablePorId()
        {
            var a = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AntPrefab));
            var b = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AntPrefab));
            var counter = typeof(AntSpread).GetField("counter", BindingFlags.Static | BindingFlags.NonPublic);
            try
            {
                counter.SetValue(null, 0);
                Call(a.GetComponent<AntSpread>(), "Awake");
                counter.SetValue(null, 50);   // mismo orden que la primera
                Call(b.GetComponent<AntSpread>(), "Awake");
                Transform va = a.transform.Find("Visual"), vb = b.transform.Find("Visual");
                Assert.AreEqual(Vector2.zero, (Vector2)va.localPosition, "sin desplazamiento: pies en el suelo de la ruta");
                Assert.AreEqual(Vector2.zero, (Vector2)vb.localPosition);
                var ga = va.GetComponent<UnityEngine.Rendering.SortingGroup>();
                var gb = vb.GetComponent<UnityEngine.Rendering.SortingGroup>();
                Assert.AreEqual(ga.sortingOrder, gb.sortingOrder);
                Assert.AreNotEqual(va.localPosition.z, vb.localPosition.z, "mismo orden: la z las desempata siempre igual");
            }
            finally
            {
                Object.DestroyImmediate(a);
                Object.DestroyImmediate(b);
            }
        }

        [Test]
        public void Reina_SinEscalaEnLaEscena()
        {
            // Reina real de Test_A13: su raíz ya no está escalada (antes ×1,5).
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
                "Assets/_Project/Scenes/Test/Test_A13.unity", UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try
            {
                Ant queen = null;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var a in root.GetComponentsInChildren<Ant>(true))
                        if (a.IsQueen) queen = a;
                Assert.IsNotNull(queen, "Test_A13 tiene reina");
                Assert.AreEqual(Vector3.one, queen.transform.localScale, "la reina no se escala");
            }
            finally { UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void SpotIn_DosHormigasEnElMismoFrame_NoSeMontan()
        {
            var roomGo = new GameObject("Sala (test)");
            var data = ScriptableObject.CreateInstance<Core.Data.RoomData>();
            var a = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AntPrefab));
            var b = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AntPrefab));
            var navigator = Navigation.Current;
            try
            {
                Navigation.Current = null;   // sin navegador: MoveTo va en línea recta
                data.type = RoomType.Storage;
                data.footprint = new Vector2Int(21, 12);
                var room = roomGo.AddComponent<Room>();
                room.Data = data;
                Call(room, "OnEnable");
                a.transform.position = new Vector3(-0.3f, 0f, 0f);
                b.transform.position = new Vector3(0.3f, 0f, 0f);
                foreach (var go in new[] { a, b }) { Call(go.GetComponent<Ant>(), "OnEnable"); Call(go.GetComponent<AntActuator>(), "Awake"); }

                // El cerebro de cada una pide sitio y echa a andar en el mismo frame.
                Vector3 spotA = a.GetComponent<AntSpread>().SpotIn(room);
                Assert.IsTrue(a.GetComponent<AntActuator>().MoveTo(spotA));
                Vector3 spotB = b.GetComponent<AntSpread>().SpotIn(room);
                Assert.IsTrue(b.GetComponent<AntActuator>().MoveTo(spotB));

                Assert.GreaterOrEqual(Mathf.Abs(spotA.x - spotB.x), 0.5f - 1e-4f, "a 32 px o más (freeGap)");
                float inner = AntSpread.HalfWidth(room) - 1f;   // doorMargin: lejos de las puertas
                Assert.LessOrEqual(Mathf.Abs(spotA.x), inner + 1e-4f);
                Assert.LessOrEqual(Mathf.Abs(spotB.x), inner + 1e-4f);
            }
            finally
            {
                foreach (var go in new[] { a, b }) Call(go.GetComponent<Ant>(), "OnDisable");
                if (roomGo.TryGetComponent<Room>(out var r)) Call(r, "OnDisable");
                Navigation.Current = navigator;
                Object.DestroyImmediate(a);
                Object.DestroyImmediate(b);
                Object.DestroyImmediate(roomGo);
                Object.DestroyImmediate(data);
            }
        }

        // A 64 PPU (AntVisual.PixelsPerUnit = PixelArt.PPU), la fila de abajo de las patas (la primera con algún píxel
        // opaco, en todos los fotogramas) cae justo en el suelo de la ruta: ni flotando ni hundida.
        [TestCase(false)]
        [TestCase(true)]
        public void AntVisual_PatasEnElSueloDeLaRuta(bool queen)
        {
            Assert.AreEqual(PixelArt.PPU, AntVisual.PixelsPerUnit);
            var go = new GameObject("Nido (test)");
            var ant = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AntPrefab));
            try
            {
                var grid = go.AddComponent<NestGrid>();
                Call(grid, "Reset");
                Call(grid, "Awake");
                var nav = go.AddComponent<GridNavigator>();
                Call(nav, "OnEnable");
                // Sala en obras: suelo excavado en la fila 6, nodos en la 7.
                foreach (var c in new RectInt(3, 6, 27, 6).allPositionsWithin) grid.Set(c, CellType.Dug);
                nav.SetRoomPlan(new RectInt(6, 6, 21, 12), true);
                var node = new Vector2Int(10, 7);
                Assert.IsTrue(nav.IsNode(node));
                float floor = grid.CellToWorld(new Vector2Int(10, 6)).y - grid.CellSize / 2f;

                typeof(Ant).GetField("isQueen", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(ant.GetComponent<Ant>(), queen);
                ant.transform.position = nav.GroundPoint(node);
                var visual = ant.GetComponent<AntVisual>();
                Call(visual, "Awake");
                Call(visual, "Start");
                Call(visual, "LateUpdate");

                var legs = ant.transform.Find("Visual/Layers/Legs").GetComponent<SpriteRenderer>();
                var frames = (Sprite[])typeof(AntVisual).GetField("legFrames", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(visual);
                int checkedFrames = 0;
                foreach (var frame in frames)
                {
                    if (frame == null) continue;
                    Assert.AreEqual(PixelArt.PPU, frame.pixelsPerUnit, 1e-3f, $"{frame.name}: importado a 64 PPU");
                    float canvasBottom = legs.transform.position.y - frame.pivot.y / PixelArt.PPU;
                    float feet = canvasBottom + LowestOpaqueRow(frame) / (float)PixelArt.PPU;
                    Assert.AreEqual(0f, (feet - floor) * PixelArt.PPU, 0.5f,
                        $"{(queen ? "reina" : "obrera")}, {frame.name}: patas a {(feet - floor) * PixelArt.PPU:0.##} px del suelo");
                    checkedFrames++;
                }
                Assert.Greater(checkedFrames, 0, "tiene fotogramas de patas");
                Call(nav, "OnDisable");
            }
            finally
            {
                Object.DestroyImmediate(ant);
                Object.DestroyImmediate(go);
                typeof(NestGrid).GetProperty("Instance").SetValue(null, null);
            }
        }

        // Primera fila (desde abajo, en px del lienzo) con algún píxel opaco. La copia con paleta (_pal) no es legible,
        // pero conserva el alfa: se mide en el PNG original.
        private static int LowestOpaqueRow(Sprite sprite)
        {
            var tex = sprite.texture;
            if (!tex.isReadable)
            {
                string name = tex.name.EndsWith("_pal") ? tex.name.Substring(0, tex.name.Length - 4) : tex.name;
                string[] guids = AssetDatabase.FindAssets($"{name} t:Texture2D", new[] { "Assets/_Project/Art/Ants" });
                foreach (var g in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(g);
                    if (System.IO.Path.GetFileNameWithoutExtension(path) == name) tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                }
                Assert.IsTrue(tex.isReadable, $"{name}: PNG original legible");
            }
            var r = new Rect(0, 0, tex.width, tex.height);   // una pieza por PNG (lienzo entero)
            var px = tex.GetPixels32();
            int w = tex.width;
            for (int y = (int)r.yMin; y < (int)r.yMax; y++)
                for (int x = (int)r.xMin; x < (int)r.xMax; x++)
                    if (px[y * w + x].a > 0) return y - (int)r.yMin;
            return 0;
        }

        private static void Call(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    }
}
