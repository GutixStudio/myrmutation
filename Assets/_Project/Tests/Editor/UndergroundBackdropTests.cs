using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Myrmutation.Building;
using Myrmutation.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Piece = Myrmutation.Building.UndergroundBackdrop.Piece;
using Source = Myrmutation.Building.UndergroundBackdrop.Source;

namespace Myrmutation.Tests
{
    /// <summary>
    /// EditMode. Fondo del subsuelo de Naroa (UndergroundBackdrop): recortes de cada estrato a la altura de NestGrid, sin huecos
    /// de 0 a 1248 px, separadores con su banda opaca sobre el límite, cortes de la roca sin fósiles a medias y sin el fondo de
    /// estratos de NestRenderer.
    /// </summary>
    public class UndergroundBackdropTests
    {
        private const string Folder = "Assets/_Project/Art/Pixel/Subsuelo/";
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly Color32 FossilColor = new Color32(0x40, 0x2F, 0x27, 0xFF);

        private static readonly (string field, string file, int height)[] Art =
        {
            ("soil", "subsuelo_tierra", 500), ("clay", "subsuelo_arcilla", 500), ("rock", "subsuelo_roca", 500),
            ("rockBed", "subsuelo_roca_fondo", 754), ("soilClaySeparator", "separador_tierra_arcilla", 145),
            ("clayRockSeparator", "separador_arcilla_roca", 193),
        };

        private GameObject go;
        private NestGrid grid;

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("Nido (test)");
            go.transform.position = new Vector3(3f, -2f, 0f);
            grid = go.AddComponent<NestGrid>();
            Call(grid, "Reset");
            Call(grid, "Awake");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>(true))
                if (sr.sprite != null && !AssetDatabase.Contains(sr.sprite)) Object.DestroyImmediate(sr.sprite);
            Object.DestroyImmediate(go);
            typeof(NestGrid).GetProperty("Instance").SetValue(null, null);
        }

        private static int CellPx(NestGrid g) => Mathf.RoundToInt(g.CellSize * PixelArt.PPU);

        [Test]
        public void Layout_CadaEstratoConSusFilasYSinHuecos()
        {
            int cell = CellPx(grid);
            int soilPx = grid.SoilRows * cell, clayPx = grid.ClayRows * cell, rockPx = grid.TerrainRows * cell - soilPx - clayPx;
            Assert.AreEqual((384, 432, 432), (soilPx, clayPx, rockPx), "estratos de juego sin cambios (24, 27 y 27 filas)");
            // Los límites del dibujo caen donde cambia el estrato de juego.
            Assert.AreEqual(Stratum.Soil, grid.StratumAt(new Vector2Int(5, grid.TerrainRows - grid.SoilRows)));
            Assert.AreEqual(Stratum.Clay, grid.StratumAt(new Vector2Int(5, grid.TerrainRows - grid.SoilRows - 1)));
            Assert.AreEqual(Stratum.Clay, grid.StratumAt(new Vector2Int(5, grid.TerrainRows - grid.SoilRows - grid.ClayRows)));
            Assert.AreEqual(Stratum.Rock, grid.StratumAt(new Vector2Int(5, grid.TerrainRows - grid.SoilRows - grid.ClayRows - 1)));

            var pieces = UndergroundBackdrop.Layout(soilPx, clayPx, rockPx, 500, 500, 500, 754, 450, 117);
            CollectionAssert.AreEqual(new[]
            {
                new Piece(Source.Soil, 0, 384, 0),
                new Piece(Source.Clay, 0, 432, 384),
                new Piece(Source.Rock, 117, 128, 816),
                new Piece(Source.RockBed, 450, 304, 944),
            }, pieces);
            AssertContiguous(pieces, 1248);
        }

        [Test]
        public void Layout_LaArcillaSeRepiteSiElEstratoEsMasAlto()
        {
            var pieces = UndergroundBackdrop.Layout(384, 1100, 432, 500, 500, 500, 754, 450, 117);
            CollectionAssert.AreEqual(new[]
            {
                new Piece(Source.Clay, 0, 500, 384), new Piece(Source.Clay, 0, 500, 884), new Piece(Source.Clay, 0, 100, 1384),
            }, pieces.Where(p => p.source == Source.Clay));
            AssertContiguous(pieces, 384 + 1100 + 432);
        }

        // Separadores: la fila que cae en el límite es opaca del todo. Roca: la primera y la última fila de cada recorte no
        // tienen píxeles de fósil (el corte no parte ninguno).
        [Test]
        public void Arte_SeparadoresTapanElLimite_YLaRocaNoParteFosiles()
        {
            var backdrop = go.AddComponent<UndergroundBackdrop>();
            foreach (var (field, file, height) in Art)
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{Folder}{file}.png");
                Assert.IsNotNull(sprite, file);
                Assert.AreEqual(new Vector2(1464f, height), sprite.rect.size, file);
                Assert.AreEqual(PixelArt.PPU, sprite.pixelsPerUnit, 1e-3f, file);
                Assert.AreEqual(FilterMode.Point, sprite.texture.filterMode, file);
            }

            Assert.IsTrue(RowIsOpaque("separador_tierra_arcilla", (int)Get(backdrop, "soilClayAnchorRow")), "tierra/arcilla");
            Assert.IsTrue(RowIsOpaque("separador_arcilla_roca", (int)Get(backdrop, "clayRockAnchorRow")), "arcilla/roca");

            foreach (var p in UndergroundBackdrop.Layout(384, 432, 432, 500, 500, 500, 754,
                         (int)Get(backdrop, "rockBedFirstRow"), (int)Get(backdrop, "rockFillFirstRow")))
            {
                if (p.source != Source.Rock && p.source != Source.RockBed) continue;
                string file = p.source == Source.Rock ? "subsuelo_roca" : "subsuelo_roca_fondo";
                Assert.AreEqual(0, FossilPixels(file, p.srcTop), $"{file}: primera fila {p.srcTop}");
                Assert.AreEqual(0, FossilPixels(file, p.srcTop + p.rows - 1), $"{file}: última fila {p.srcTop + p.rows - 1}");
                if (p.source == Source.Rock) Assert.Greater(FossilPixelsIn(file, p.srcTop, p.rows), 0, "el relleno lleva un fósil entero");
            }
        }

        [Test]
        public void Montaje_RecortesSinHuecosDebajoDeLaSuperficie_YSinFondoDeNestRenderer()
        {
            var backdrop = go.AddComponent<UndergroundBackdrop>();
            foreach (var (field, file, _) in Art)
                typeof(UndergroundBackdrop).GetField(field, Flags).SetValue(backdrop, AssetDatabase.LoadAssetAtPath<Sprite>($"{Folder}{file}.png"));
            Call(backdrop, "Start");

            // 182 columnas × 16 px + 5 = 2917 px: cada pieza va 2 veces seguidas (1464 px), sobresaliendo 5 px por la izquierda del mapa.
            const int copies = 2;
            float ppu = PixelArt.PPU, artW = 1464f / ppu;
            float left = go.transform.position.x - 5f / ppu, top = go.transform.position.y + grid.TerrainRows * grid.CellSize;
            Assert.AreEqual(copies, SurfaceBackdrop.CopiesFor(grid.Width * 16 + 5, 1464), "copias para el ancho del mapa");
            var all = go.GetComponentsInChildren<SpriteRenderer>(true);
            var strips = all.Where(r => r.sortingOrder == -15).OrderByDescending(r => r.bounds.max.y).ThenBy(r => r.bounds.min.x).ToArray();
            var separators = all.Where(r => r.sortingOrder == -14).ToArray();
            Assert.AreEqual(6 * copies, all.Length);
            Assert.AreEqual(4 * copies, strips.Length, "tierra, arcilla, relleno de roca y lecho");

            float y = top;
            int[] heights = { 384, 432, 128, 304 };
            for (int i = 0; i < heights.Length; i++)
            {
                for (int c = 0; c < copies; c++)
                {
                    var sr = strips[i * copies + c];
                    Bounds b = sr.bounds;
                    Assert.AreEqual(left + c * artW, b.min.x, 1e-4f, $"{sr.name} ({c + 1}.ª copia): borde izquierdo");
                    Assert.AreEqual(artW, b.size.x, 1e-4f, $"{sr.name}: ancho");
                    Assert.AreEqual(y, b.max.y, 1e-4f, $"{sr.name}: pegado al de encima");
                    Assert.AreEqual(heights[i] / ppu, b.size.y, 1e-4f, $"{sr.name}: alto");
                }
                y = strips[i * copies].bounds.min.y;
            }
            Assert.AreEqual(go.transform.position.y, y, 1e-4f, "el lecho acaba en el borde de abajo del mapa");
            Assert.GreaterOrEqual(strips[strips.Length - 1].bounds.max.x, go.transform.position.x + grid.Width * grid.CellSize - 1e-4f, "la última copia llega al borde derecho");

            foreach (var (sprite, boundaryPx, anchor) in new[] { ("separador_tierra_arcilla", 384, 72), ("separador_arcilla_roca", 816, 51) })
            {
                var seps = separators.Where(r => r.sprite.name == sprite).OrderBy(r => r.bounds.min.x).ToArray();
                Assert.AreEqual(copies, seps.Length, sprite);
                for (int c = 0; c < copies; c++)
                {
                    Assert.AreEqual(left + c * artW, seps[c].bounds.min.x, 1e-4f, $"{sprite} ({c + 1}.ª copia)");
                    Assert.AreEqual(top - (boundaryPx - anchor) / ppu, seps[c].bounds.max.y, 1e-4f, $"{sprite}: fila {anchor} en el límite {boundaryPx}");
                }
            }

            var nestRenderer = go.AddComponent<NestRenderer>();
            typeof(NestRenderer).GetField("nest", Flags).SetValue(nestRenderer, grid);
            Call(nestRenderer, "BuildBackground");
            Assert.AreEqual(6 * copies, go.GetComponentsInChildren<SpriteRenderer>(true).Length, "NestRenderer no pinta el fondo de estratos");
        }

        [Test]
        public void NestPrefab_TieneElSubsueloConSusSeisImagenes()
        {
            var nest = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Nest.prefab");
            var backdrop = nest.GetComponentInChildren<UndergroundBackdrop>(true);
            Assert.IsNotNull(backdrop, "UndergroundBackdrop en Nest.prefab");
            Assert.IsNotNull(backdrop.GetComponent<NestGrid>(), "en el objeto del NestGrid (NestRenderer lo busca ahí)");
            foreach (var (field, file, _) in Art)
            {
                var sprite = (Sprite)typeof(UndergroundBackdrop).GetField(field, Flags).GetValue(backdrop);
                Assert.IsNotNull(sprite, field);
                Assert.AreEqual(file, sprite.name, field);
            }
        }

        private static void AssertContiguous(List<Piece> pieces, int totalPx)
        {
            int y = 0;
            foreach (var p in pieces)
            {
                Assert.AreEqual(y, p.destTop, $"{p.source} {p.srcTop}: sin hueco ni solape");
                Assert.Greater(p.rows, 0);
                y += p.rows;
            }
            Assert.AreEqual(totalPx, y);
        }

        // Píxeles del PNG leídos de disco (la textura importada no es legible). Fila contada desde arriba.
        private static readonly Dictionary<string, (Color32[] pixels, int width, int height)> cache = new Dictionary<string, (Color32[], int, int)>();

        private static IEnumerable<Color32> Row(string file, int row)
        {
            if (!cache.TryGetValue(file, out var img))
            {
                var tex = new Texture2D(2, 2);
                tex.LoadImage(File.ReadAllBytes($"{Folder}{file}.png"));
                img = (tex.GetPixels32(), tex.width, tex.height);
                Object.DestroyImmediate(tex);
                cache[file] = img;
            }
            return new System.ArraySegment<Color32>(img.pixels, (img.height - 1 - row) * img.width, img.width);
        }

        private static bool RowIsOpaque(string file, int row) => Row(file, row).All(c => c.a == 255);

        private static int FossilPixels(string file, int row) => Row(file, row).Count(c => c.Equals(FossilColor));

        private static int FossilPixelsIn(string file, int top, int rows) =>
            Enumerable.Range(top, rows).Sum(r => FossilPixels(file, r));

        private static object Get(object target, string field) => target.GetType().GetField(field, Flags).GetValue(target);

        private static void Call(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(target, null);
    }
}
