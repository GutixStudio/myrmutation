using System.Linq;
using System.Reflection;
using Myrmutation.Ants;
using Myrmutation.Building;
using Myrmutation.Core;
using Myrmutation.Core.EditorTools;
using Myrmutation.Flies;
using Myrmutation.Genetics;
using Myrmutation.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Myrmutation.Tests
{
    /// <summary>
    /// EditMode. Base técnica de pixel art (A13): tamaño ortográfico y ajuste a la rejilla de la cámara con zoom entero,
    /// niveles de zoom 1–4 y "ajustar al mapa", cercanía de las burbujas de estado, escala de la UI, importación del arte de la hormiga y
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

        // "Ajustar al mapa": todo el mapa en pantalla y justo por el lado que limita, en apaisado, vertical y ultrapanorámico.
        [Test]
        public void AjustarAlMapa_CabeElMapaEntero_JustoPorUnLado()
        {
            var screens = new[] { new Vector2Int(1920, 1080), new Vector2Int(1080, 1920), new Vector2Int(1280, 720), new Vector2Int(800, 600), new Vector2Int(2560, 1080) };
            var maps = new[] { new Vector2(22.75f, 24.5f), new Vector2(40f, 24.5f), new Vector2(500f, 10f), new Vector2(5f, 300f) };
            const float eps = 1e-4f;
            foreach (var s in screens)
                foreach (var map in maps)
                {
                    float h = CameraController.FitOrthoSize(map, s.x, s.y), w = h * s.x / s.y;
                    string at = $"{s.x}×{s.y}, mapa {map}";
                    Assert.GreaterOrEqual(2f * h, map.y - eps, $"{at}: cabe de alto");
                    Assert.GreaterOrEqual(2f * w, map.x - eps, $"{at}: cabe de ancho");
                    Assert.IsTrue(Mathf.Abs(2f * h - map.y) < eps || Mathf.Abs(2f * w - map.x) < eps, $"{at}: justo por un lado");
                }
            // Mapa de 91 × 98 casillas de 0,25 u (el de antes de ensanchar): en apaisado limita el alto; en vertical, el ancho.
            Assert.AreEqual(12.25f, CameraController.FitOrthoSize(new Vector2(22.75f, 24.5f), 1920, 1080), eps);
            Assert.AreEqual(22.75f * 1920f / 1080f / 2f, CameraController.FitOrthoSize(new Vector2(22.75f, 24.5f), 1080, 1920), eps);
            Assert.IsFalse(float.IsInfinity(CameraController.FitOrthoSize(new Vector2(22.75f, 24.5f), 0, 0)), "pantalla sin tamaño");
        }

        [Test]
        public void PasosDeZoom_PorDebajoDelMasAlejado_AjustarAlMapa()
        {
            const int fit = CameraController.FitZoomLevel;
            Assert.AreEqual(fit, CameraController.StepZoom(1, -1, 1), "alejar desde ×1");
            Assert.AreEqual(1, CameraController.StepZoom(fit, 1, 1), "acercar desde ajustar: ×1");
            Assert.AreEqual(fit, CameraController.StepZoom(fit, -1, 1), "alejar más: se queda");
            Assert.AreEqual(2, CameraController.StepZoom(1, 1, 1));
            Assert.AreEqual(4, CameraController.StepZoom(4, 1, 1), "acercar desde ×4: se queda");
            Assert.AreEqual(fit, CameraController.StepZoom(2, -1, 2), "mapa pequeño: alejar desde el mínimo (×2)");
            Assert.AreEqual(2, CameraController.StepZoom(fit, 1, 2), "y acercar vuelve a ese mínimo");
            Assert.AreEqual(2, CameraController.StepZoom(3, -1, 2));
        }

        // Con el componente: alejar desde ×1 pasa a ajustar (tamaño del mapa, centrada); acercar vuelve a ×1 con el tamaño exacto
        // del pixel perfect, ajustada a píxeles de pantalla y centrada en el punto señalado.
        [Test]
        public void AjustarAlMapa_YVolverAx1_ReactivaElPixelPerfect()
        {
            if (Screen.width <= 0 || Screen.height <= 0) Assert.Ignore("Sin tamaño de pantalla en este modo");
            var go = new GameObject("Nido (test)");
            var camGo = new GameObject("Cámara (test)");
            try
            {
                var grid = go.AddComponent<NestGrid>();
                Call(grid, "Reset");
                Call(grid, "Awake");
                Bounds map = grid.WorldBounds;
                camGo.AddComponent<Camera>();
                var ctrl = camGo.AddComponent<CameraController>();
                Call(ctrl, "Awake");
                var cam = camGo.GetComponent<Camera>();
                var level = typeof(CameraController).GetField("zoomLevel", BindingFlags.Instance | BindingFlags.NonPublic);
                var zoomAt = typeof(CameraController).GetMethod("ZoomAt", BindingFlags.Instance | BindingFlags.NonPublic);
                int min = CameraController.MinFittingZoom(map.size, Screen.width, Screen.height);
                level.SetValue(ctrl, min);
                camGo.transform.position = new Vector3(map.center.x, map.center.y, -10f);
                Call(ctrl, "ClampToBounds");

                var screenCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                zoomAt.Invoke(ctrl, new object[] { screenCenter, -1 });
                Call(ctrl, "ClampToBounds");
                Assert.AreEqual(CameraController.FitZoomLevel, level.GetValue(ctrl), "alejar desde el mínimo: ajustar al mapa");
                Assert.AreEqual(CameraController.FitOrthoSize(map.size, Screen.width, Screen.height), cam.orthographicSize, 1e-4f, "tamaño del mapa");
                Assert.AreEqual(map.center.x, camGo.transform.position.x, 1e-4f, "centrada en x");
                Assert.AreEqual(map.center.y, camGo.transform.position.y, 1e-4f, "centrada en y");

                // Acercar señalando un punto cerca del centro (lejos de los límites, que no lo muevan).
                Vector3 target = map.center + new Vector3(1.3f, -0.7f, 0f);
                Vector2 targetScreen = cam.WorldToScreenPoint(target);
                zoomAt.Invoke(ctrl, new object[] { targetScreen, 1 });
                Call(ctrl, "ClampToBounds");
                Assert.AreEqual(min, level.GetValue(ctrl), "acercar: vuelve al nivel entero");
                Assert.AreEqual(CameraController.OrthoSize(Screen.height, min), cam.orthographicSize, 1e-5f, "tamaño exacto del pixel perfect");
                Vector3 p = camGo.transform.position;
                Assert.AreEqual(CameraController.SnapToScreenPixels(p, min), p, "ajustada a píxeles de pantalla");
                Assert.AreEqual(target.x, p.x, 1f / (PixelArt.PPU * min) + 1e-4f, "centrada en el punto señalado (x)");
                Assert.AreEqual(target.y, p.y, 1f / (PixelArt.PPU * min) + 1e-4f, "centrada en el punto señalado (y)");
            }
            finally
            {
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(go);
                typeof(NestGrid).GetProperty("Instance").SetValue(null, null);
            }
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
        private const string ObreraRig = "Assets/_Project/Data/Ants/ObreraRig.asset";

        public enum Floor { Tunnel, Room, Surface }

        [Test]
        public void ArteDeLaHormiga_PixelArtConPivoteEnLosPiesYElCentro()
        {
            Assert.AreEqual(new Vector2(0.5f, 0f), PixelArtImporter.AntPivot, "abajo al centro del lienzo");

            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { AntArt });
            Assert.GreaterOrEqual(guids.Length, 7);
            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                var s = new TextureImporterSettings();
                imp.ReadTextureSettings(s);
                Assert.AreEqual(SpriteImportMode.Single, imp.spriteImportMode, path);
                Assert.AreEqual(PixelArt.PPU, imp.spritePixelsPerUnit, path);
                Assert.AreEqual(FilterMode.Point, imp.filterMode, path);
                Assert.AreEqual(TextureImporterCompression.Uncompressed, imp.textureCompression, path);
                Assert.AreEqual((int)SpriteAlignment.Custom, s.spriteAlignment, path);
                Assert.AreEqual(PixelArtImporter.AntPivot, s.spritePivot, path);
                Assert.IsTrue(imp.isReadable, $"{path}: Read/Write (paleta y pies)");
            }
        }

        [Test]
        public void ArteDeLaMosca_PixelArtConPivoteEnLosPies_YElPrefabConSusCuatroAnimaciones()
        {
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_Project/Art/Pixel/Fly" });
            Assert.AreEqual(8 + 4 + 6 + 9, guids.Length);
            foreach (var guid in guids) AssertPixelArt(AssetDatabase.GUIDToAssetPath(guid), PixelArtImporter.FlyPivot);

            var fly = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/Flies/Fly.prefab").GetComponent<Fly>();
            var so = new SerializedObject(fly);
            foreach (var (field, prefix, count) in new[] { ("flyFrames", "fly_volar", 8), ("landedFrames", "fly_posada", 4),
                                                         ("layFrames", "fly_poner", 6), ("deathFrames", "fly_muerte", 9) })
            {
                var array = so.FindProperty(field);
                Assert.AreEqual(count, array.arraySize, field);
                for (int i = 0; i < count; i++)
                {
                    var sprite = (Sprite)array.GetArrayElementAtIndex(i).objectReferenceValue;
                    Assert.AreEqual($"{prefix}_{i + 1}", sprite != null ? sprite.name : null, $"{field}[{i}], en orden");
                    Assert.AreEqual(new Rect(0, 0, 56, 48), sprite.rect, sprite.name);
                }
            }
            Assert.AreEqual("fly_posada_1", fly.Icon.name, "icono de la presa en el Festín");
        }

        [Test]
        public void TalloDelParasito_EnResources_ConPivoteEnLaBase()
        {
            AssertPixelArt("Assets/_Project/Resources/Infection/infeccion_hongo.png", PixelArtImporter.FungusPivot);
            var sprite = Myrmutation.Infection.FungusOverlay.Default;
            Assert.IsNotNull(sprite, "se carga de Resources aunque no haya InfectionEvent");
            Assert.AreEqual(new Rect(0, 0, 23, 22), sprite.rect);
        }

        private static void AssertPixelArt(string path, Vector2 pivot)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.IsNotNull(imp, path);
            var s = new TextureImporterSettings();
            imp.ReadTextureSettings(s);
            Assert.AreEqual(SpriteImportMode.Single, imp.spriteImportMode, path);
            Assert.AreEqual(PixelArt.PPU, imp.spritePixelsPerUnit, path);
            Assert.AreEqual(FilterMode.Point, imp.filterMode, path);
            Assert.AreEqual(TextureImporterCompression.Uncompressed, imp.textureCompression, path);
            Assert.AreEqual((int)SpriteAlignment.Custom, s.spriteAlignment, path);
            Assert.AreEqual(pivot.x, s.spritePivot.x, 1e-5f, path);   // el .meta guarda el float en texto
            Assert.AreEqual(pivot.y, s.spritePivot.y, 1e-5f, path);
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

                float width = a.GetComponent<AntVisual>().Width;
                Assert.GreaterOrEqual(Mathf.Abs(spotA.x - spotB.x), width - 1e-4f, "a su ancho o más (freeGap)");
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
        // opaco, en todos los fotogramas) cae justo en el suelo de la ruta: ni flotando ni hundida. En la superficie, el
        // suelo es la fila 324 del arte de la superficie (base de setas y piedras), 4 px por debajo del borde del terreno.
        // La obrera va con su rig (ObreraRig): los 4 fotogramas de patas de delante y los 4 de fondo. La reina, con sus 17
        // fotogramas enteros (5 de parada y 12 de andar), que van en la misma capa Legs.
        [TestCase(false, Floor.Tunnel)]
        [TestCase(false, Floor.Room)]
        [TestCase(false, Floor.Surface)]
        [TestCase(true, Floor.Tunnel)]
        [TestCase(true, Floor.Room)]
        public void AntVisual_PatasEnElSueloDeLaRuta(bool queen, Floor where)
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
                // Túnel: sala en obras, suelo excavado en la fila 6 y nodos en la 7. Sala: la misma huella ya construida, sin suelo
                // dibujado subido (como la Sala Real; la cueva, con floorOffsetPx, en RoomCaveTests).
                foreach (var c in new RectInt(3, 6, 27, 6).allPositionsWithin) grid.Set(c, CellType.Dug);
                if (where == Floor.Room) foreach (var c in new RectInt(6, 6, 21, 12).allPositionsWithin) grid.Set(c, CellType.Room);
                else nav.SetRoomPlan(new RectInt(6, 6, 21, 12), true);
                var node = where == Floor.Surface ? nav.SurfaceNode(10) : new Vector2Int(where == Floor.Room ? 16 : 10, 7);
                Assert.IsTrue(nav.IsNode(node), $"{node} es nodo");
                const int surfaceFootRowPx = 324;   // fila del arte de la superficie, contada desde arriba del mapa
                float floor = where == Floor.Surface
                    ? go.transform.position.y + grid.Height * grid.CellSize - surfaceFootRowPx / (float)PixelArt.PPU
                    : grid.CellToWorld(new Vector2Int(node.x, 6)).y - grid.CellSize / 2f;

                typeof(Ant).GetField("isQueen", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(ant.GetComponent<Ant>(), queen);
                ant.transform.position = nav.GroundPoint(node);
                var visual = ant.GetComponent<AntVisual>();
                typeof(AntVisual).GetField("workerRig", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(visual, AssetDatabase.LoadAssetAtPath<AntRig>(ObreraRig));
                Call(visual, "Awake");
                Call(visual, "Start");
                Call(visual, "LateUpdate");
                if (!queen) Assert.IsNotNull(visual.Rig, "la obrera usa ObreraRig");

                var legs = ant.transform.Find("Visual/Layers/Legs").GetComponent<SpriteRenderer>();
                int checkedFrames = 0;
                // Las de delante pisan el suelo; las de fondo (el otro lado, más arriba en el dibujo) nunca quedan por debajo.
                foreach (var field in new[] { "legFrames", "legBackFrames" })
                    foreach (var frame in (Sprite[])typeof(AntVisual).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(visual))
                    {
                        if (frame == null) continue;
                        Assert.AreEqual(PixelArt.PPU, frame.pixelsPerUnit, 1e-3f, $"{frame.name}: importado a 64 PPU");
                        float canvasBottom = legs.transform.position.y - frame.pivot.y / PixelArt.PPU;
                        float px = (canvasBottom + LowestOpaqueRow(frame) / (float)PixelArt.PPU - floor) * PixelArt.PPU;
                        string what = $"{(queen ? "reina" : "obrera")} ({where}), {frame.name}: patas a {px:0.##} px del suelo";
                        if (field == "legFrames") Assert.AreEqual(0f, px, 0.5f, what);
                        else Assert.GreaterOrEqual(px, -0.5f, what);
                        checkedFrames++;
                    }
                Assert.AreEqual(queen ? 17 : 8, checkedFrames, "fotogramas (la reina: 5 + 12; la obrera: 4 + 4 de fondo)");
                Call(nav, "OnDisable");
            }
            finally
            {
                Object.DestroyImmediate(ant);
                Object.DestroyImmediate(go);
                typeof(NestGrid).GetProperty("Instance").SetValue(null, null);
            }
        }

        // El arte de la superficie de la izquierda (1464 × 394, con el árbol y la boca del pozo) sobresale 5 px por la izquierda del
        // mapa; a su derecha va el de la derecha, repetido hasta cubrir el ancho (182 columnas + 5 = 2917 px: 1 copia). La boca
        // propia está apagada por defecto (la trae el arte); encendida, es un negro provisional sobre las columnas del cráter.
        // Y el ciclo funde atardecer y noche encima.
        [Test]
        public void SurfaceBackdrop_IzquierdaYDerecha_BocaApagada_YCicloDelDia()
        {
            var go = new GameObject("Nido (test)");
            go.transform.position = new Vector3(3f, -2f, 0f);
            try
            {
                var grid = go.AddComponent<NestGrid>();
                Call(grid, "Reset");
                Call(grid, "Awake");
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                SurfaceBackdrop NewBackdrop()
                {
                    var b = go.AddComponent<SurfaceBackdrop>();
                    foreach (var (field, file) in new[] { ("day", "surface_dia"), ("dusk", "surface_atardecer"), ("night", "surface_noche"),
                                                          ("dayRight", "surface_dia_derecha"), ("duskRight", "surface_atardecer_derecha"), ("nightRight", "surface_noche_derecha") })
                    {
                        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/_Project/Art/Pixel/Surface/{file}.png");
                        Assert.IsNotNull(sprite, file);
                        Assert.AreEqual(new Vector2(1464f, 394f), sprite.rect.size, file);
                        Assert.AreEqual(PixelArt.PPU, sprite.pixelsPerUnit, 1e-3f, file);
                        typeof(SurfaceBackdrop).GetField(field, flags).SetValue(b, sprite);
                    }
                    return b;
                }
                var backdrop = NewBackdrop();
                Call(backdrop, "Start");

                float ppu = PixelArt.PPU, cs = grid.CellSize, artW = 1464f / ppu;
                float left = go.transform.position.x - 5f / ppu, top = go.transform.position.y + grid.Height * cs;
                var layers = go.GetComponentsInChildren<SpriteRenderer>(true).OrderBy(r => r.sortingOrder).ThenBy(r => r.bounds.min.x).ToArray();
                Assert.AreEqual(6, layers.Length, "día, atardecer y noche: el de la izquierda y 1 del de la derecha; sin boca propia");
                for (int i = 0; i < layers.Length; i++)
                {
                    var sr = layers[i];
                    Assert.AreEqual(i % 2 == 1, sr.sprite.name.EndsWith("_derecha"), $"{sr.name}: la izquierda primero");
                    Assert.AreEqual(left + (i % 2) * artW, sr.bounds.min.x, 1e-4f, $"{sr.name}: borde izquierdo");
                    Assert.AreEqual(top, sr.bounds.max.y, 1e-4f, $"{sr.name}: borde de arriba");
                    Assert.Less(sr.sortingOrder, -10, $"{sr.name}: debajo del Tilemap");
                }
                Assert.GreaterOrEqual(layers[1].bounds.max.x, go.transform.position.x + grid.Width * cs - 1e-4f, "cubre hasta el borde derecho del mapa");
                Assert.IsTrue(layers[0].enabled && layers[1].enabled && layers.Skip(2).All(r => !r.enabled), "sin GameManager, de día");

                var withMouth = NewBackdrop();
                typeof(SurfaceBackdrop).GetField("drawMouth", flags).SetValue(withMouth, true);
                Call(withMouth, "Start");
                var mouth = go.GetComponentsInChildren<SpriteRenderer>(true).Single(r => r.name == "Boca del pozo");
                Assert.AreEqual(-9, mouth.sortingOrder, "boca: encima de la superficie (−13 a −11) y del Tilemap (−10)");
                Assert.AreEqual(go.transform.position.x + grid.CraterFirstX * cs, mouth.bounds.min.x, 1e-4f, "boca: desde la primera columna del cráter");
                Assert.AreEqual(grid.CraterWidth * cs, mouth.bounds.size.x, 1e-4f, "boca: del ancho del pozo");
                Assert.AreEqual(46, grid.WorldToCell(mouth.bounds.center).x, "boca: centrada en la columna del pozo");
                Assert.AreEqual(top - 394f / ppu, mouth.bounds.min.y, 1e-4f, "boca: hasta abajo del arte");
                Assert.AreEqual(top - 318f / ppu, mouth.bounds.max.y, 1e-4f, "boca provisional: desde 2 filas sobre la línea de tierra (mouthTopRow)");

                var alphas = typeof(SurfaceBackdrop).GetMethod("AlphasAt", flags);
                void Check(float t, float dusk, float night, string what)
                {
                    var a = (Vector2)alphas.Invoke(backdrop, new object[] { t });
                    Assert.AreEqual(dusk, a.x, 1e-4f, $"{what}: atardecer");
                    Assert.AreEqual(night, a.y, 1e-4f, $"{what}: noche");
                }
                Check(0.3f, 0f, 0f, "día");
                Check(0.6f, 0.5f, 0f, "fundido a atardecer");
                Check(0.68f, 1f, 0f, "atardecer");
                Check(0.75f, 1f, 0.5f, "fundido a noche");
                Check(0.85f, 0f, 1f, "noche");
                Check(0.96f, 0f, 0.5f, "fundido a día");
            }
            finally
            {
                Object.DestroyImmediate(go);
                typeof(NestGrid).GetProperty("Instance").SetValue(null, null);
            }
        }

        [Test]
        public void NestPrefab_TieneLaSuperficieConSusTresMomentos()
        {
            var nest = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Nest.prefab");
            var backdrop = nest.GetComponentInChildren<SurfaceBackdrop>(true);
            Assert.IsNotNull(backdrop, "SurfaceBackdrop en Nest.prefab");
            Assert.IsNotNull(backdrop.GetComponent<NestGrid>(), "en el objeto del NestGrid (NestRenderer lo busca ahí)");
            foreach (var field in new[] { "day", "dusk", "night" })
                Assert.IsNotNull(typeof(SurfaceBackdrop).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(backdrop), field);
        }

        // Primera fila (desde abajo, en px del lienzo) con algún píxel opaco. La copia con paleta (_pal) no es legible,
        // pero conserva el alfa: se mide en el PNG original.
        private static int LowestOpaqueRow(Sprite sprite)
        {
            var tex = sprite.texture;
            if (!tex.isReadable)
            {
                string name = tex.name.EndsWith("_pal") ? tex.name.Substring(0, tex.name.Length - 4) : tex.name;
                string[] guids = AssetDatabase.FindAssets($"{name} t:Texture2D", new[] { "Assets/_Project/Art" });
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
