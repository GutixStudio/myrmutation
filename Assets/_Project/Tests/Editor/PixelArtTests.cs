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
    /// niveles de zoom 1–4, cercanía de las burbujas de estado, escala de la UI y que el Visual de la hormiga nunca gire
    /// ni escale.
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

        [Test]
        public void VisualDeLaHormiga_NuncaGiraNiEscala()
        {
            var antGo = new GameObject("Hormiga (test)");
            try
            {
                antGo.AddComponent<Ant>();
                var actuator = antGo.AddComponent<AntActuator>();
                var visual = new GameObject("Visual").transform;
                visual.SetParent(antGo.transform, false);
                var leg = new GameObject("Pata").AddComponent<SpriteRenderer>();
                leg.transform.SetParent(visual, false);
                leg.transform.localPosition = new Vector3(0.1f, 0f, 0f);
                leg.transform.localRotation = Quaternion.Euler(0f, 0f, 20f);
                var pixel = visual.gameObject.AddComponent<AntPixelVisual>();
                typeof(AntActuator).GetField("visual", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(actuator, visual);
                Call(actuator, "Awake");
                Call(pixel, "Awake");

                // Cuesta hacia arriba a la izquierda, excavar y trabajar: antes giraban y volteaban con escala.
                actuator.MoveAlong(new[] { new Vector3(-1f, 1f, 0f), new Vector3(-2f, 3f, 0f) }, 1f);
                for (int i = 0; i < 20; i++) { Step(actuator, pixel); AssertUpright(visual); }
                Assert.IsTrue(leg.enabled, "sin sprites en las capas, las formas siguen de respaldo");
                Assert.IsFalse(actuator.FacingRight, "va a la izquierda");
                Assert.IsTrue(leg.flipX, "voltea con flipX");
                Assert.AreEqual(-0.1f, leg.transform.localPosition.x, 1e-5f, "refleja la x de las piezas");

                actuator.Dig(true);
                for (int i = 0; i < 20; i++) { Step(actuator, pixel); AssertUpright(visual); }
                Assert.IsFalse(leg.flipX);

                Vector3 p = visual.position * PixelArt.PPU;
                Assert.AreEqual(Mathf.Round(p.x), p.x, 1e-3f, "Visual en la rejilla de píxeles de arte (x)");
                Assert.AreEqual(Mathf.Round(p.y), p.y, 1e-3f, "Visual en la rejilla de píxeles de arte (y)");
            }
            finally { Object.DestroyImmediate(antGo); }
        }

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
        public void PrefabConSprites_OcultaLasFormasAntiguas_YLosPiesTocanElSuelo()
        {
            var go = new GameObject("Nido (test)");
            var ant = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AntPrefab));
            try
            {
                var grid = go.AddComponent<NestGrid>();
                Call(grid, "Reset");
                Call(grid, "Awake");
                var nav = go.AddComponent<GridNavigator>();
                Call(nav, "OnEnable");
                // Sala en obras como en GridNavigatorTests: suelo excavado en la fila 6, nodos en la 7.
                foreach (var c in new RectInt(3, 6, 27, 6).allPositionsWithin) grid.Set(c, CellType.Dug);
                nav.SetRoomPlan(new RectInt(6, 6, 21, 12), true);
                var node = new Vector2Int(10, 7);
                Assert.IsTrue(nav.IsNode(node));
                float floor = grid.CellToWorld(new Vector2Int(10, 6)).y - grid.CellSize / 2f;

                ant.transform.position = nav.GroundPoint(node);
                var pixel = ant.GetComponentInChildren<AntPixelVisual>(true);
                Call(pixel, "Awake");
                Call(pixel, "LateUpdate");

                var layers = pixel.transform.Find("Pixel");
                foreach (var sr in pixel.GetComponentsInChildren<SpriteRenderer>(true))
                    Assert.AreEqual(sr.transform.IsChildOf(layers), sr.enabled, $"{sr.name}: capa visible, forma antigua oculta");

                var legs = layers.Find("Legs").GetComponent<SpriteRenderer>();
                Assert.AreEqual(0f, (legs.bounds.min.y - floor) * PixelArt.PPU, 1f, "borde inferior de las patas en el suelo (± 1 px)");
                foreach (Transform t in layers.GetComponentsInChildren<Transform>(true))
                {
                    Assert.AreEqual(Quaternion.identity, t.rotation, $"{t.name} sin giro");
                    Assert.AreEqual(Vector3.one, t.lossyScale, $"{t.name} sin escala");
                }
                Call(nav, "OnDisable");
            }
            finally
            {
                Object.DestroyImmediate(ant);
                Object.DestroyImmediate(go);
                typeof(NestGrid).GetProperty("Instance").SetValue(null, null);
            }
        }

        [Test]
        public void Patas_AvanzanConLaDistancia_YSeParanConLaHormigaQuieta()
        {
            var antGo = new GameObject("Hormiga (test)");
            try
            {
                antGo.AddComponent<Ant>();
                var actuator = antGo.AddComponent<AntActuator>();
                var visual = new GameObject("Visual").transform;
                visual.SetParent(antGo.transform, false);
                var legs = new GameObject("Patas").AddComponent<SpriteRenderer>();
                legs.transform.SetParent(visual, false);
                var tex = new Texture2D(2, 2);
                var frames = new Sprite[5];
                for (int i = 0; i < frames.Length; i++) frames[i] = Sprite.Create(tex, new Rect(0, 0, 2, 2), Vector2.zero);
                var pixel = visual.gameObject.AddComponent<AntPixelVisual>();
                Set(pixel, "legs", legs);
                Set(pixel, "legsWalk", new[] { frames[0], frames[1], frames[2], frames[3] });
                Set(pixel, "legsIdle", frames[4]);
                Call(actuator, "Awake");
                Call(pixel, "Awake");

                actuator.MoveAlong(new[] { new Vector3(5f, 0f, 0f) }, 1f);
                Assert.AreEqual(AntAction.Moving, actuator.Current);
                for (int i = 0; i < 5; i++) Call(pixel, "LateUpdate");
                Assert.AreSame(frames[0], legs.sprite, "andando pero sin avanzar: no cambia");

                Legs(pixel, 5f, 1f);
                Assert.AreSame(frames[1], legs.sprite, "5 px = 1 fotograma");
                Legs(pixel, 10f, 1f);
                Assert.AreSame(frames[3], legs.sprite, "10 px = 2 fotogramas");
                Legs(pixel, 1000f, 0.1f);
                Assert.AreSame(frames[0], legs.sprite, "a ×3 corre mucho, pero en 0,1 s reales solo 1,2 fotogramas (tope 12/s)");
                Legs(pixel, 0f, 1f);
                Assert.AreSame(frames[0], legs.sprite, "en pausa no avanza aunque pase tiempo real");

                actuator.Dig(true);
                Call(pixel, "LateUpdate");
                Assert.AreSame(frames[4], legs.sprite, "parada (excavando): patas quietas");
                Object.DestroyImmediate(tex);
            }
            finally { Object.DestroyImmediate(antGo); }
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
        public void Pozos_CapasGiradas90_CabezaHaciaDondeVa_PatasEnLaPared()
        {
            var go = new GameObject("Nido (test)");
            var ant = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AntPrefab));
            try
            {
                var grid = go.AddComponent<NestGrid>();
                Call(grid, "Reset");
                Call(grid, "Awake");
                foreach (var c in new RectInt(9, 6, 3, 24).allPositionsWithin) grid.Set(c, CellType.Dug);    // pozo de 3 (x 9–11)
                foreach (var c in new RectInt(20, 6, 7, 24).allPositionsWithin) grid.Set(c, CellType.Dug);   // pozo de 7 (x 20–26)
                float cs = grid.CellSize;

                var actuator = ant.GetComponent<AntActuator>();
                var pixel = ant.GetComponentInChildren<AntPixelVisual>(true);
                var layers = pixel.transform.Find("Pixel");
                var head = layers.Find("Head").GetComponent<SpriteRenderer>();
                Call(actuator, "Awake");
                Call(pixel, "Awake");

                // Pozo de 3: las dos paredes a 1,5 casillas; manda hacia dónde mira. Pozo de 7, en la columna 22: la izquierda.
                var cases = new[]
                {
                    (x: 10, up: true, facingRight: true, wallX: 12 * cs, name: "pozo 3, sube mirando a la derecha"),
                    (x: 10, up: false, facingRight: true, wallX: 12 * cs, name: "pozo 3, baja mirando a la derecha"),
                    (x: 10, up: true, facingRight: false, wallX: 9 * cs, name: "pozo 3, sube mirando a la izquierda"),
                    (x: 22, up: true, facingRight: true, wallX: 20 * cs, name: "pozo 7: la pared más cercana"),
                };
                foreach (var k in cases)
                {
                    Vector3 start = grid.CellToWorld(new Vector2Int(k.x, 15));
                    ant.transform.position = start;
                    Call(pixel, "LateUpdate");
                    actuator.MoveAlong(new[] { start + new Vector3(0f, k.up ? 1f : -1f, 0f) }, 1f);
                    typeof(AntActuator).GetProperty("FacingRight").SetValue(actuator, k.facingRight);
                    for (int i = 0; i < 5; i++)
                    {
                        ant.transform.position += new Vector3(0f, k.up ? 0.03f : -0.03f, 0f);
                        Call(pixel, "LateUpdate");
                        AssertRightAngles(pixel.transform);
                    }
                    float z = Mathf.DeltaAngle(0f, layers.eulerAngles.z);
                    Assert.AreEqual(90f, Mathf.Abs(z), 1e-3f, $"{k.name}: ±90°");
                    Vector3 headDir = layers.TransformDirection(head.flipX ? Vector3.left : Vector3.right);
                    Assert.AreEqual(k.up ? 1f : -1f, headDir.y, 1e-3f, $"{k.name}: cabeza hacia donde va");
                    Assert.AreEqual(k.wallX, layers.position.x, 1f / PixelArt.PPU + 1e-4f, $"{k.name}: patas en la pared (± 1 px)");
                }

                // Rampa (dx = dy): sin giro.
                Vector3 r = grid.CellToWorld(new Vector2Int(22, 15));
                ant.transform.position = r;
                Call(pixel, "LateUpdate");
                actuator.MoveAlong(new[] { r + new Vector3(1f, 1f, 0f) }, 1f);
                ant.transform.position += new Vector3(0.03f, 0.03f, 0f);
                Call(pixel, "LateUpdate");
                Assert.AreEqual(Quaternion.identity, layers.rotation, "rampa: sin giro");
            }
            finally
            {
                Object.DestroyImmediate(ant);
                Object.DestroyImmediate(go);
                typeof(NestGrid).GetProperty("Instance").SetValue(null, null);
            }
        }

        [Test]
        public void ModoConstruccion_TodasLasCapasConSpriteEnSiluetaEncimaDelPapel()
        {
            const int paperOrder = 300;   // BlueprintOverlay.sortingOrder
            var ant = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AntPrefab));
            var mat = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Shaders/BlueprintSilhouette.mat"));
            try
            {
                Call(ant.GetComponent<AntSpread>(), "Awake");   // pone el SortingGroup, como en juego
                Call(ant.GetComponentInChildren<AntPixelVisual>(true), "Awake");
                new BlueprintOverlay.Silhouettes(mat, paperOrder + 5).Apply(ant.GetComponent<Ant>());

                var group = ant.GetComponentInChildren<UnityEngine.Rendering.SortingGroup>(true);
                int layersWithSprite = 0;
                foreach (var sr in ant.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (!sr.enabled || sr.sprite == null) continue;
                    layersWithSprite++;
                    Assert.AreSame(mat, sr.sharedMaterial, $"{sr.name}: material de silueta");
                    Assert.Greater(group != null ? group.sortingOrder : sr.sortingOrder, paperOrder, $"{sr.name}: encima del papel");
                }
                Assert.AreEqual(4, layersWithSprite, "patas, abdomen, tórax y cabeza");
            }
            finally
            {
                Object.DestroyImmediate(ant);
                Object.DestroyImmediate(mat);
            }
        }

        [Test]
        public void Excavar_TresPosturas_PiesEnLaSuperficie_YDosObrerasSinSolaparse()
        {
            var go = new GameObject("Nido (test)");
            var spawned = new System.Collections.Generic.List<GameObject>();
            try
            {
                var grid = go.AddComponent<NestGrid>();
                Call(grid, "Reset");
                Call(grid, "Awake");
                float cs = grid.CellSize, px = 1f / PixelArt.PPU, head = 16f * px, tol = px + 1e-4f;
                void Dig(RectInt r) { foreach (var c in r.allPositionsWithin) grid.Set(c, CellType.Dug); }
                Dig(new RectInt(6, 24, 15, 6));   // túnel alto (6 filas): de lado, con el nodo por encima del suelo
                Dig(new RectInt(9, 9, 3, 12));    // pozo de 3 sobre el bloque de abajo (casillas 9–11, 6–8)
                Dig(new RectInt(24, 6, 3, 9));    // pozo de 3 bajo el bloque de arriba (casillas 24–26, 15–17)

                // De lado: bloque a la derecha (casillas 21–23, 24–26); nodo en la fila 27, suelo en el borde de arriba de la 23.
                var (a, b) = DigBoth(spawned, grid, new Vector2Int(14, 27), new Vector2Int(7, 8), true);
                WalkIn(a, 21 * cs);
                WalkIn(b, 21 * cs);
                Transform la = Layers(a), lb = Layers(b);
                Assert.AreEqual(Quaternion.identity, la.rotation, "de lado: recta");
                Assert.AreEqual(24 * cs, la.position.y, tol, "de lado: pies en el suelo real (± 1 px)");
                Assert.AreEqual(24 * cs, lb.position.y, tol, "de lado: la segunda, en el mismo suelo");
                Assert.IsFalse(HeadDir(la).x < 0f || HeadDir(lb).x < 0f, "las dos miran al bloque");
                foreach (var l in new[] { la, lb })
                    Assert.That(FaceGapPx(l, 21 * cs, true), Is.InRange(-0.01f, 12.01f), "cabeza a 0–12 px de la cara (x = 21·cs)");

                // Hacia abajo: cabeza en el fondo (borde de arriba de la fila 8), patas en paredes distintas (x 9·cs y 12·cs).
                (a, b) = DigBoth(spawned, grid, new Vector2Int(10, 10), new Vector2Int(3, 2), true);
                la = Layers(a); lb = Layers(b);
                Assert.AreEqual(-1f, HeadDir(la).y, 1e-3f, "abajo: cabeza abajo");
                Assert.AreEqual(-1f, HeadDir(lb).y, 1e-3f, "abajo: la segunda también");
                Assert.AreEqual(9 * cs, la.position.y - head, tol, "abajo: cabeza en el fondo (± 1 px)");
                Assert.AreEqual(9 * cs, lb.position.y - head, tol);
                AssertOnWalls(la, lb, 9 * cs, 12 * cs, tol, "abajo");
                AssertNoOverlap(a, b, "abajo");

                // Hacia arriba: cabeza en el techo (borde de abajo de la fila 15), patas en paredes distintas (x 24·cs y 27·cs).
                (a, b) = DigBoth(spawned, grid, new Vector2Int(25, 13), new Vector2Int(8, 5), true);
                la = Layers(a); lb = Layers(b);
                Assert.AreEqual(1f, HeadDir(la).y, 1e-3f, "arriba: cabeza arriba");
                Assert.AreEqual(1f, HeadDir(lb).y, 1e-3f, "arriba: la segunda también");
                Assert.AreEqual(15 * cs, la.position.y + head, tol, "arriba: cabeza en el techo (± 1 px)");
                Assert.AreEqual(15 * cs, lb.position.y + head, tol);
                AssertOnWalls(la, lb, 24 * cs, 27 * cs, tol, "arriba");
                AssertNoOverlap(a, b, "arriba");
                AssertRightAngles(a.GetComponentInChildren<AntPixelVisual>().transform);
            }
            finally
            {
                foreach (var s in spawned) Object.DestroyImmediate(s);
                Object.DestroyImmediate(go);
                typeof(NestGrid).GetProperty("Instance").SetValue(null, null);
            }
        }

        [Test]
        public void Excavar_Abajo_LaParedDeCadaObreraNoCambia_AunqueSeVacienCasillasYCambieSuHueco()
        {
            var go = new GameObject("Nido (test)");
            var spawned = new System.Collections.Generic.List<GameObject>();
            try
            {
                var grid = go.AddComponent<NestGrid>();
                Call(grid, "Reset");
                Call(grid, "Awake");
                foreach (var c in new RectInt(9, 9, 3, 12).allPositionsWithin) grid.Set(c, CellType.Dug);   // pozo sobre el bloque
                Vector3 stand = grid.CellToWorld(new Vector2Int(10, 10)) + Vector3.down * 0.2f;
                var job = new DigJob(new Vector2Int(3, 2), stand, true, 1f);   // casillas 9–11, 6–8

                var pair = new GameObject[2];
                for (int i = 0; i < 2; i++)
                {
                    pair[i] = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AntPrefab));
                    spawned.Add(pair[i]);
                    pair[i].transform.position = stand;
                    Assert.IsTrue(job.Claim(pair[i].GetComponent<Ant>()));
                }
                // Las dos empiezan a la vez (ya las dos con el bloque reservado): la de id menor, a la izquierda.
                var low = pair[0].GetComponent<Ant>().GetInstanceID() < pair[1].GetComponent<Ant>().GetInstanceID() ? pair[0] : pair[1];
                var pixels = new AntPixelVisual[2];
                for (int i = 0; i < 2; i++)
                {
                    var actuator = pair[i].GetComponent<AntActuator>();
                    pixels[i] = pair[i].GetComponentInChildren<AntPixelVisual>(true);
                    Call(actuator, "Awake");
                    Call(pixels[i], "Awake");
                    actuator.Dig(true);
                    Set(pixels[i], "digJob", job);
                    Set(pixels[i], "digJobSearched", true);
                }

                var block = new System.Collections.Generic.List<Vector2Int>();
                foreach (var c in new RectInt(9, 6, 3, 3).allPositionsWithin) block.Add(c);
                float[] firstX = new float[2], firstZ = new float[2];
                for (int frame = 0; frame < 300; frame++)
                {
                    if (frame % 30 == 15 && block.Count > 0)
                    {
                        grid.Set(block[block.Count - 1], CellType.Dug);   // se vacía una casilla del bloque (de arriba abajo)
                        block.RemoveAt(block.Count - 1);
                    }
                    if (frame == 150)
                    {
                        // El hueco de cada una en DigJob se intercambia (sueltan y vuelven a pedir en otro orden).
                        foreach (var p in pair) job.Release(p.GetComponent<Ant>());
                        job.Claim(pair[1].GetComponent<Ant>());
                        job.Claim(pair[0].GetComponent<Ant>());
                    }
                    for (int i = 0; i < 2; i++)
                    {
                        Call(pixels[i], "LateUpdate");
                        var layers = Layers(pair[i]);
                        float x = layers.position.x, z = Mathf.DeltaAngle(0f, layers.eulerAngles.z);
                        if (frame == 0) { firstX[i] = x; firstZ[i] = z; continue; }
                        Assert.AreEqual(firstX[i], x, 1e-5f, $"obrera {i}: la pared cambió en el frame {frame}");
                        Assert.AreEqual(firstZ[i], z, 1e-3f, $"obrera {i}: el giro cambió en el frame {frame}");
                    }
                }
                float cs = grid.CellSize;
                Assert.AreEqual(9 * cs, Layers(low).position.x, 1f / PixelArt.PPU + 1e-4f, "id menor: pared izquierda");
                Assert.AreNotEqual(Mathf.Sign(firstZ[0]), Mathf.Sign(firstZ[1]), "en paredes opuestas");
                Assert.AreEqual(12 * cs - 9 * cs, Mathf.Abs(firstX[0] - firstX[1]), 1f / PixelArt.PPU + 1e-4f);
                AssertNoOverlap(pair[0], pair[1], "abajo, tras vaciarse el bloque");
            }
            finally
            {
                foreach (var s in spawned) Object.DestroyImmediate(s);
                Object.DestroyImmediate(go);
                typeof(NestGrid).GetProperty("Instance").SetValue(null, null);
            }
        }

        [Test]
        public void Excavar_DeLado_300Frames_MiranAlBloque_PiesEnElSuelo_YCercaDeLaCara()
        {
            var go = new GameObject("Nido (test)");
            var spawned = new System.Collections.Generic.List<GameObject>();
            try
            {
                var grid = SideTunnel(go);
                float cs = grid.CellSize;
                var (a, b) = DigBoth(spawned, grid, new Vector2Int(14, 27), new Vector2Int(7, 8), true);
                var pair = new[] { a, b };
                var last = new float[2];
                bool headMoved = false;
                for (int i = 0; i < 2; i++) { WalkIn(pair[i], 21 * cs); last[i] = Layers(pair[i]).position.x; }
                for (int frame = 0; frame < 300; frame++)
                    for (int i = 0; i < 2; i++)
                    {
                        Tick(pair[i], 0.05f);   // 15 s de juego: da para varios gestos (cada 2–5 s)
                        var l = Layers(pair[i]);
                        // Cabeceo: solo cabeza, mandíbula y antenas, 0–2 px hacia el bloque; el resto quieto.
                        foreach (var part in new[] { "Legs", "Thorax", "Abdomen" })
                            Assert.AreEqual(0f, l.Find(part).localPosition.x, 1e-5f, $"{part} quieto");
                        float nudge = l.Find("Head").localPosition.x * PixelArt.PPU;
                        Assert.That(nudge, Is.InRange(-0.001f, 2.001f), "la cabeza solo se adelanta 0–2 px hacia el bloque");
                        Assert.AreEqual(nudge, l.Find("Mandible").localPosition.x * PixelArt.PPU, 1e-3f);
                        Assert.AreEqual(nudge, l.Find("Antennae").localPosition.x * PixelArt.PPU, 1e-3f);
                        headMoved |= nudge > 0.5f;
                        Assert.Greater(HeadDir(l).x, 0f, $"obrera {i}, frame {frame}: mira al bloque");
                        Assert.AreEqual(24 * cs, l.position.y, 1f / PixelArt.PPU + 1e-4f, $"obrera {i}, frame {frame}: pies en el suelo (± 1 px)");
                        Assert.That(FaceGapPx(l, 21 * cs, true), Is.InRange(-0.01f, 12.01f), $"obrera {i}, frame {frame}: a 0–12 px de la cara");
                        Assert.LessOrEqual(Mathf.Abs(l.position.x - last[i]) * PixelArt.PPU, 2.01f, $"obrera {i}, frame {frame}: solo pasitos de 1–2 px");
                        float onGrid = l.position.x * PixelArt.PPU;
                        Assert.AreEqual(Mathf.Round(onGrid), onGrid, 1e-3f, "px enteros");
                        last[i] = l.position.x;
                    }
                Assert.IsTrue(headMoved, "la cabeza cabecea");
            }
            finally
            {
                foreach (var s in spawned) Object.DestroyImmediate(s);
                Object.DestroyImmediate(go);
                typeof(NestGrid).GetProperty("Instance").SetValue(null, null);
            }
        }

        [Test]
        public void Excavar_DeLado_CuandoLaCaraRetrocede_AndaHastaSuDistancia_ConLasPatas()
        {
            var go = new GameObject("Nido (test)");
            var spawned = new System.Collections.Generic.List<GameObject>();
            try
            {
                var grid = SideTunnel(go);
                float cs = grid.CellSize;
                var (a, _) = DigBoth(spawned, grid, new Vector2Int(14, 27), new Vector2Int(7, 8), true);
                var pixel = a.GetComponentInChildren<AntPixelVisual>(true);
                Set(pixel, "gestureInterval", new Vector2(1000f, 1000f));   // sin pasitos: solo se mueve por la cara
                Set(pixel, "gestureTimer", 1000f);
                WalkIn(a, 21 * cs);
                var layers = Layers(a);
                int gap = (int)typeof(AntPixelVisual).GetField("faceGapPx", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(pixel);
                var legs = layers.Find("Legs").GetComponent<SpriteRenderer>();

                // Se vacía la primera columna del bloque (x 21): la cara pasa a x = 22·cs, 16 px más allá.
                for (int y = 24; y <= 26; y++) grid.Set(new Vector2Int(21, y), CellType.Dug);
                var frames = new System.Collections.Generic.HashSet<Sprite>();
                float prev = layers.position.x;
                for (int frame = 0; frame < 120; frame++)
                {
                    Tick(a, 1f / 60f);
                    float x = layers.position.x;
                    Assert.GreaterOrEqual(x, prev - 1e-5f, "avanza hacia la cara, sin volver atrás");
                    Assert.AreEqual(Mathf.Round(x * PixelArt.PPU), x * PixelArt.PPU, 1e-3f, "px enteros");
                    if (x != prev) frames.Add(legs.sprite);
                    prev = x;
                }
                Assert.AreEqual(gap, FaceGapPx(layers, 22 * cs, true), 0.01f, "vuelve a su distancia de la cara nueva");
                Assert.Greater(frames.Count, 1, "anda con las patas animadas");
                Assert.AreEqual(24 * cs, layers.position.y, 1f / PixelArt.PPU + 1e-4f, "pies en el suelo");
            }
            finally
            {
                foreach (var s in spawned) Object.DestroyImmediate(s);
                Object.DestroyImmediate(go);
                typeof(NestGrid).GetProperty("Instance").SetValue(null, null);
            }
        }

        // Sala en obras cavada por capas: la primera capa (15 × 3, x 6–20, y 24–26) ya está hueca y el bloque siguiente
        // (4, 9: casillas 12–14, 27–29) queda encima. No hay pared cerca: recta y de pie en el suelo, nunca vertical.
        [Test]
        public void Excavar_SalaPorCapas_BloqueEncima_Recta_PiesEnElSuelo() =>
            AssertUprightDig(new RectInt(6, 24, 15, 3), new Vector2Int(4, 9), 1);

        // Hueco ancho (15 × 6) con el bloque debajo (4, 7: casillas 12–14, 21–23), que es su suelo: recta, no cabeza abajo.
        [Test]
        public void Excavar_HuecoAncho_BloqueDebajo_Recta_PiesEnElSuelo() =>
            AssertUprightDig(new RectInt(6, 24, 15, 6), new Vector2Int(4, 7), -1);

        [Test]
        public void Excavar_PozoDeTres_Vertical_EnSuPared()
        {
            var go = new GameObject("Nido (test)");
            var spawned = new System.Collections.Generic.List<GameObject>();
            try
            {
                var grid = go.AddComponent<NestGrid>();
                Call(grid, "Reset");
                Call(grid, "Awake");
                foreach (var c in new RectInt(9, 9, 3, 12).allPositionsWithin) grid.Set(c, CellType.Dug);   // pozo de 3 (x 9–11)
                float cs = grid.CellSize, tol = 1f / PixelArt.PPU + 1e-4f;
                var (a, b) = DigBoth(spawned, grid, new Vector2Int(10, 10), new Vector2Int(3, 2), true);   // bloque debajo
                for (int frame = 0; frame < 120; frame++) { Tick(a, 0.05f); Tick(b, 0.05f); }
                Transform la = Layers(a), lb = Layers(b);
                Assert.AreEqual(90f, Mathf.Abs(Mathf.DeltaAngle(0f, la.eulerAngles.z)), 1e-3f, "pozo de 3: vertical");
                Assert.AreEqual(90f, Mathf.Abs(Mathf.DeltaAngle(0f, lb.eulerAngles.z)), 1e-3f, "la segunda también");
                AssertOnWalls(la, lb, 9 * cs, 12 * cs, tol, "pozo de 3");
            }
            finally
            {
                foreach (var s in spawned) Object.DestroyImmediate(s);
                Object.DestroyImmediate(go);
                typeof(NestGrid).GetProperty("Instance").SetValue(null, null);
            }
        }

        // Dos obreras cavan 'chunk' desde el nodo (13, 25) de un hueco ancho 'hole' (suelo en y = hole.yMin): 300 frames
        // rectas, sin moverse de su sitio, pies a 0 ± 1 px del suelo y solo la cabeza cabeceando 0–2 px hacia 'up' (±1).
        private static void AssertUprightDig(RectInt hole, Vector2Int chunk, int up)
        {
            var go = new GameObject("Nido (test)");
            var spawned = new System.Collections.Generic.List<GameObject>();
            try
            {
                var grid = go.AddComponent<NestGrid>();
                Call(grid, "Reset");
                Call(grid, "Awake");
                foreach (var c in hole.allPositionsWithin) grid.Set(c, CellType.Dug);
                float cs = grid.CellSize, tol = 1f / PixelArt.PPU + 1e-4f;
                var (a, b) = DigBoth(spawned, grid, new Vector2Int(13, 25), chunk, true);
                var pair = new[] { a, b };
                // Altura de la cabeza sin cabeceo: la del prefab (DigBoth ya ha dado un frame y puede estar adelantada).
                float headY = AssetDatabase.LoadAssetAtPath<GameObject>(AntPrefab).transform.Find("Visual/Pixel/Head").localPosition.y;
                bool headMoved = false;
                for (int frame = 0; frame < 300; frame++)
                    foreach (var ant in pair)
                    {
                        Tick(ant, 0.05f);
                        var l = Layers(ant);
                        Assert.AreEqual(Quaternion.identity, l.rotation, $"frame {frame}: recta");
                        Assert.AreEqual(hole.yMin * cs, l.position.y, tol, $"frame {frame}: pies en el suelo (± 1 px)");
                        Assert.AreEqual(ant.transform.position.x, l.position.x, tol, $"frame {frame}: en su sitio");
                        foreach (var part in new[] { "Legs", "Thorax", "Abdomen" })
                            Assert.AreEqual(0f, l.Find(part).localPosition.x, 1e-5f, $"{part} quieto");
                        float nudge = (l.Find("Head").localPosition.y - headY) * PixelArt.PPU * up;
                        Assert.That(nudge, Is.InRange(-0.001f, 2.001f), "la cabeza cabecea 0–2 px hacia el bloque");
                        Assert.AreEqual(0f, l.Find("Head").localPosition.x, 1e-5f, "sin cabecear de lado");
                        headMoved |= nudge > 0.5f;
                    }
                Assert.IsTrue(headMoved, "la cabeza cabecea");
            }
            finally
            {
                foreach (var s in spawned) Object.DestroyImmediate(s);
                Object.DestroyImmediate(go);
                typeof(NestGrid).GetProperty("Instance").SetValue(null, null);
            }
        }

        // Rejilla con un túnel alto (6 filas, x 6–20, y 24–29) que acaba en el bloque (7, 8): casillas 21–23, 24–26.
        private static NestGrid SideTunnel(GameObject go)
        {
            var grid = go.AddComponent<NestGrid>();
            Call(grid, "Reset");
            Call(grid, "Awake");
            foreach (var c in new RectInt(6, 24, 15, 6).allPositionsWithin) grid.Set(c, CellType.Dug);
            return grid;
        }

        // Al empezar el bloque anda hasta su sitio (0–12 px de la cara): siempre hacia la cara, en px enteros, con las patas
        // animadas y los pies en el suelo. Sin aparecer de golpe: cada frame, como mucho approachPxPerSecond × dt.
        private static void WalkIn(GameObject ant, float faceX)
        {
            var layers = Layers(ant);
            var legs = layers.Find("Legs").GetComponent<SpriteRenderer>();
            var sprites = new System.Collections.Generic.HashSet<Sprite>();
            float floorY = layers.position.y, prev = layers.position.x, start = prev;
            for (int frame = 0; frame < 400 && !(FaceGapPx(layers, faceX, true) is var g && g >= -0.01f && g <= 12.01f); frame++)
            {
                Tick(ant, 0.05f);
                float x = layers.position.x;
                Assert.GreaterOrEqual(x, prev - 2f / PixelArt.PPU - 1e-5f, "anda hacia la cara");
                Assert.LessOrEqual(Mathf.Abs(x - prev) * PixelArt.PPU, 24f * 0.05f + 1.01f, "sin aparecer de golpe");
                Assert.AreEqual(Mathf.Round(x * PixelArt.PPU), x * PixelArt.PPU, 1e-3f, "px enteros");
                Assert.AreEqual(floorY, layers.position.y, 1f / PixelArt.PPU + 1e-4f, "pies en el suelo mientras anda");
                if (x != prev) sprites.Add(legs.sprite);
                prev = x;
            }
            Assert.That(FaceGapPx(layers, faceX, true), Is.InRange(-0.01f, 12.01f), "llega a 0–12 px de la cara");
            if (Mathf.Abs(prev - start) * PixelArt.PPU > 8f) Assert.Greater(sprites.Count, 1, "anda con las patas animadas");
        }

        private static void Tick(GameObject ant, float deltaTime) =>
            typeof(AntPixelVisual).GetMethod("Tick", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(ant.GetComponentInChildren<AntPixelVisual>(true), new object[] { deltaTime, deltaTime });

        // Px de la punta de la cabeza (a 16 px del pivote) a la cara del bloque.
        private static float FaceGapPx(Transform layers, float faceX, bool right) =>
            (right ? faceX - (layers.position.x + 16f / PixelArt.PPU) : layers.position.x - 16f / PixelArt.PPU - faceX) * PixelArt.PPU;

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

        // Dos hormigas nuevas excavan el mismo bloque desde el mismo nodo (la primera, hueco 0; la segunda, hueco 1).
        private static (GameObject, GameObject) DigBoth(System.Collections.Generic.List<GameObject> spawned, NestGrid grid,
            Vector2Int node, Vector2Int chunk, bool facingRight)
        {
            Vector3 stand = grid.CellToWorld(node) + Vector3.down * 0.2f;   // GroundPoint
            var job = new DigJob(chunk, stand, facingRight, 1f);
            var pair = new GameObject[2];
            for (int i = 0; i < 2; i++)
            {
                var go = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AntPrefab));
                spawned.Add(go);
                pair[i] = go;
                Assert.IsTrue(job.Claim(go.GetComponent<Ant>()));
                go.transform.position = stand;
                var actuator = go.GetComponent<AntActuator>();
                var pixel = go.GetComponentInChildren<AntPixelVisual>(true);
                Call(actuator, "Awake");
                Call(pixel, "Awake");
                actuator.Dig(facingRight);
                Set(pixel, "digJob", job);
                Set(pixel, "digJobSearched", true);
                Call(pixel, "LateUpdate");
            }
            return (pair[0], pair[1]);
        }

        private static Transform Layers(GameObject ant) => ant.transform.Find("Visual/Pixel");

        private static Vector3 HeadDir(Transform layers) =>
            layers.TransformDirection(layers.Find("Head").GetComponent<SpriteRenderer>().flipX ? Vector3.left : Vector3.right);

        private static void AssertOnWalls(Transform la, Transform lb, float leftWall, float rightWall, float tol, string name)
        {
            float xa = la.position.x, xb = lb.position.x;
            Assert.AreEqual(Mathf.Min(leftWall, rightWall), Mathf.Min(xa, xb), tol, $"{name}: una con los pies en la pared izquierda (± 1 px)");
            Assert.AreEqual(Mathf.Max(leftWall, rightWall), Mathf.Max(xa, xb), tol, $"{name}: la otra en la derecha (± 1 px)");
        }

        // Los lienzos de las patas (abarcan toda la hormiga) no se pisan; tocarse en el borde vale.
        private static void AssertNoOverlap(GameObject a, GameObject b, string name)
        {
            Bounds ba = a.transform.Find("Visual/Pixel/Legs").GetComponent<SpriteRenderer>().bounds;
            Bounds bb = b.transform.Find("Visual/Pixel/Legs").GetComponent<SpriteRenderer>().bounds;
            float ox = Mathf.Min(ba.max.x, bb.max.x) - Mathf.Max(ba.min.x, bb.min.x);
            float oy = Mathf.Min(ba.max.y, bb.max.y) - Mathf.Max(ba.min.y, bb.min.y);
            Assert.IsTrue(ox <= 1e-4f || oy <= 1e-4f, $"{name}: dos obreras solapadas ({ox * PixelArt.PPU:0.#} × {oy * PixelArt.PPU:0.#} px)");
        }

        [Test]
        public void Reina_SinEscala_YPiesEnElSuelo()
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

            // Aunque una escena la escale, el dibujo queda a 1:1 y con los pies en el suelo.
            var ant = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AntPrefab));
            try
            {
                ant.transform.localScale = new Vector3(1.5f, 1.5f, 1f);
                ant.transform.position = new Vector3(2f, 3f, 0f);   // un GroundPoint: el suelo está 0,175 u debajo
                var pixel = ant.GetComponentInChildren<AntPixelVisual>(true);
                Call(pixel, "Awake");
                Call(pixel, "LateUpdate");
                var layers = pixel.transform.Find("Pixel");
                Assert.Less((layers.lossyScale - Vector3.one).magnitude, 1e-4f, "dibujo a escala 1");
                float feet = layers.Find("Legs").GetComponent<SpriteRenderer>().bounds.min.y;
                Assert.AreEqual(0f, (feet - (3f - 0.175f)) * PixelArt.PPU, 1f, "pies en el suelo (± 1 px)");
            }
            finally { Object.DestroyImmediate(ant); }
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

        private static void Legs(AntPixelVisual pixel, float movedPx, float realDeltaTime) =>
            typeof(AntPixelVisual).GetMethod("AnimateLegs", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(pixel, new object[] { true, movedPx, realDeltaTime });

        // El Visual nunca gira; en las capas solo se permiten múltiplos de 90° (pozos), y nada escala.
        private static void AssertRightAngles(Transform visual)
        {
            Assert.AreEqual(Quaternion.identity, visual.localRotation, "Visual sin giro");
            var layers = visual.Find("Pixel");
            foreach (var t in layers.GetComponentsInChildren<Transform>(true))
            {
                float z = t.eulerAngles.z;
                Assert.AreEqual(0f, Mathf.Abs(Mathf.DeltaAngle(z, Mathf.Round(z / 90f) * 90f)), 1e-3f, $"{t.name}: {z}° no es múltiplo de 90");
                Assert.Less((t.lossyScale - Vector3.one).magnitude, 1e-4f, $"{t.name} sin escala");
            }
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private static void Step(AntActuator actuator, AntPixelVisual pixel)
        {
            Call(actuator, "Update");
            Call(pixel, "LateUpdate");
        }

        private static void AssertUpright(Transform visual)
        {
            Assert.AreEqual(Quaternion.identity, visual.localRotation, "sin giro");
            Assert.AreEqual(Vector3.one, visual.localScale, "sin escala");
        }

        private static void Call(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    }
}
