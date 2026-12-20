using System.Collections.Generic;
using System;
using System.Reflection;
using Myrmutation.Onboarding;
using NUnit.Framework;
using UnityEngine;

namespace Myrmutation.Tests
{
    /// <summary>E22 · Tutorial: textos, progreso guardado, orden de los pasos y cola de consejos (EditMode, sin escena).</summary>
    public class TutorialTests
    {
        [TearDown]
        public void TearDown() => TutorialTexts.Resolver = null;

        // ---------- Claves de texto ----------

        private static List<string> AllKeyConstants()
        {
            var list = new List<string>();
            foreach (var f in typeof(TutorialTexts.Keys).GetFields(BindingFlags.Public | BindingFlags.Static))
                if (f.IsLiteral && f.FieldType == typeof(string)) list.Add((string)f.GetRawConstantValue());
            return list;
        }

        [Test]
        public void Claves_TodasTienenTextoEnEspanol()
        {
            var keys = AllKeyConstants();
            Assert.Greater(keys.Count, 20);
            foreach (var key in keys)
                Assert.IsFalse(string.IsNullOrEmpty(TutorialTexts.Spanish(key)), "Falta el texto de " + key);
        }

        [Test]
        public void Claves_NoSobraNingunTextoSinClave()
        {
            var keys = new HashSet<string>(AllKeyConstants());
            foreach (var key in TutorialTexts.AllKeys)
                Assert.IsTrue(keys.Contains(key), "Texto sin constante en Keys: " + key);
        }

        [Test]
        public void Claves_SonUnicasYEmpiezanPorTutorial()
        {
            var seen = new HashSet<string>();
            foreach (var key in AllKeyConstants())
            {
                StringAssert.StartsWith("tutorial.", key);
                Assert.IsTrue(seen.Add(key), "Clave repetida: " + key);
            }
        }

        [Test]
        public void Textos_CabenEnElGloboDeLaDoctora()
        {
            foreach (var key in TutorialTexts.AllKeys)
                Assert.LessOrEqual(TutorialTexts.VisibleLength(TutorialTexts.Spanish(key)), TutorialTexts.MaxVisibleLength,
                    "Texto demasiado largo: " + key);
        }

        [Test]
        public void LongitudVisible_NoCuentaLasEtiquetas()
        {
            Assert.AreEqual(10, TutorialTexts.VisibleLength("<b>Hola</b> mundo"));
            Assert.AreEqual(0, TutorialTexts.VisibleLength(null));
            Assert.AreEqual(5, TutorialTexts.VisibleLength("a<color=#FFF>bcd</color>e"));
        }

        [Test]
        public void Localizacion_UsaLaTablaSiTieneLaClave_YSiNoElEspanol()
        {
            TutorialTexts.Resolver = key => key == TutorialTexts.Keys.SkipStep ? "Skip step" : null;
            Assert.AreEqual("Skip step", TutorialTexts.Get(TutorialTexts.Keys.SkipStep));
            Assert.AreEqual(TutorialTexts.Spanish(TutorialTexts.Keys.SkipAll), TutorialTexts.Get(TutorialTexts.Keys.SkipAll));
        }

        [Test]
        public void Get_ClaveInexistente_DevuelveLaClave()
        {
            Assert.AreEqual("tutorial.no.existe", TutorialTexts.Get("tutorial.no.existe"));
            Assert.AreEqual("", TutorialTexts.Get(null));
        }

        // ---------- Progreso guardado ----------

        private static readonly string[] Ids = { "a", "b", "c" };

        [Test]
        public void Progreso_IdaYVuelta_ConservaTodo()
        {
            var p = new TutorialProgress { games = 3, skipped = false };
            p.MarkChapter("a");
            p.MarkHint("foodLow");

            var loaded = TutorialProgress.FromJson(p.ToJson());

            Assert.AreEqual(3, loaded.games);
            Assert.IsTrue(loaded.IsChapterDone("a"));
            Assert.IsFalse(loaded.IsChapterDone("b"));
            Assert.IsTrue(loaded.IsHintSeen("foodLow"));
        }

        [Test]
        public void Progreso_TextoVacioORoto_EmpiezaDeCero()
        {
            foreach (var bad in new[] { null, "", "esto no es json", "{ \"games\": " })
            {
                var p = TutorialProgress.FromJson(bad);
                Assert.IsNotNull(p);
                Assert.AreEqual(0, p.games);
                Assert.IsNotNull(p.chapters);
                Assert.IsNotNull(p.hints);
                Assert.IsFalse(p.IsComplete(Ids));
            }
        }

        [Test]
        public void Progreso_MarcarDosVeces_NoDuplica()
        {
            var p = new TutorialProgress();
            Assert.IsTrue(p.MarkChapter("a"));
            Assert.IsFalse(p.MarkChapter("a"));
            Assert.IsFalse(p.MarkChapter(""));
            Assert.IsTrue(p.MarkHint("x"));
            Assert.IsFalse(p.MarkHint("x"));
            Assert.AreEqual(1, p.chapters.Count);
            Assert.AreEqual(1, p.hints.Count);
        }

        [Test]
        public void Progreso_Completo_ConTodosLosPasosOSaltado()
        {
            var p = new TutorialProgress();
            Assert.IsFalse(p.IsComplete(Ids));
            p.MarkChapter("a"); p.MarkChapter("b");
            Assert.IsFalse(p.IsComplete(Ids));
            p.MarkChapter("c");
            Assert.IsTrue(p.IsComplete(Ids));

            var skipped = new TutorialProgress { skipped = true };
            Assert.IsTrue(skipped.IsComplete(Ids));
        }

        [Test]
        public void Consejos_SoloConLaGuiaTerminadaOSaltada()
        {
            var p = new TutorialProgress { games = 5 };
            Assert.IsFalse(p.HintsEnabled(Ids), "mientras la guía no esté terminada manda la guía, aunque sea la partida 5");

            p.MarkChapter("a"); p.MarkChapter("b"); p.MarkChapter("c");
            Assert.IsTrue(p.HintsEnabled(Ids), "con la guía terminada ya salen");

            var skipped = new TutorialProgress { games = 1, skipped = true };
            Assert.IsTrue(skipped.HintsEnabled(Ids), "con el tutorial saltado también");
        }

        [Test]
        public void PartidaNueva_ConLaGuiaAMedias_EmpiezaDeCero()
        {
            var p = new TutorialProgress();
            p.MarkChapter("a");
            Assert.IsTrue(p.BeginRun(Ids), "había algo hecho de la partida anterior");
            Assert.IsFalse(p.IsChapterDone("a"), "la escena empieza de cero: la guía también");
            Assert.IsFalse(p.BeginRun(Ids), "sin nada hecho no hay nada que borrar");
        }

        [Test]
        public void PartidaNueva_ConLaGuiaTerminadaOSaltada_NoSeToca()
        {
            var done = new TutorialProgress();
            foreach (var id in Ids) done.MarkChapter(id);
            Assert.IsFalse(done.BeginRun(Ids));
            Assert.IsTrue(done.IsComplete(Ids));

            var skipped = new TutorialProgress { skipped = true };
            skipped.MarkChapter("a");
            Assert.IsFalse(skipped.BeginRun(Ids));
            Assert.IsTrue(skipped.IsChapterDone("a"));
            Assert.IsTrue(skipped.skipped);
        }

        // ---------- Orden de los pasos ----------

        private static TutorialChapter Chapter(string id, bool ready = true, bool satisfied = false) =>
            new TutorialChapter(id, ready: () => ready, satisfied: () => satisfied);

        [Test]
        public void Flujo_ElijeElPrimeroPendienteYListo()
        {
            var list = new List<TutorialChapter> { Chapter("a"), Chapter("b"), Chapter("c") };
            var done = new HashSet<string> { "a" };

            var next = TutorialFlow.PickNext(list, id => done.Contains(id), c => done.Add(c.Id));

            Assert.AreEqual("b", next.Id);
        }

        [Test]
        public void Flujo_SaltaLosQueTodaviaNoEstanListos_YVuelveAEllos()
        {
            bool larvaReady = false;
            var list = new List<TutorialChapter>
            {
                Chapter("dig"),
                new TutorialChapter("caste", ready: () => larvaReady),
                Chapter("expedition"),
            };
            var done = new HashSet<string> { "dig" };
            System.Func<string, bool> isDone = id => done.Contains(id);

            Assert.AreEqual("expedition", TutorialFlow.PickNext(list, isDone, c => done.Add(c.Id)).Id);

            larvaReady = true;
            Assert.AreEqual("caste", TutorialFlow.PickNext(list, isDone, c => done.Add(c.Id)).Id);
        }

        [Test]
        public void Flujo_LoQueElJugadorYaHizo_SeDaPorHechoSinEnsenarlo()
        {
            var list = new List<TutorialChapter> { Chapter("a", satisfied: true), Chapter("b") };
            var done = new HashSet<string>();

            var next = TutorialFlow.PickNext(list, id => done.Contains(id), c => done.Add(c.Id));

            Assert.AreEqual("b", next.Id);
            Assert.IsTrue(done.Contains("a"));
        }

        [Test]
        public void Flujo_SinNadaQueEnsenar_DevuelveNull()
        {
            var list = new List<TutorialChapter> { Chapter("a", ready: false), Chapter("b") };
            var done = new HashSet<string> { "b" };

            Assert.IsNull(TutorialFlow.PickNext(list, id => done.Contains(id), c => done.Add(c.Id)));
            Assert.IsNull(TutorialFlow.PickNext(null, id => false, null));
        }

        [Test]
        public void Pasitos_ElPrimeroPendienteSaltaLosYaCumplidos()
        {
            bool a = true, b = false, c = false;
            var stages = new List<TutorialStage>
            {
                new TutorialStage("k.a", () => a),
                new TutorialStage("k.b", () => b),
                new TutorialStage("k.c", () => c),
            };

            Assert.AreEqual(1, TutorialFlow.FirstPending(stages, 0));
            Assert.AreEqual(2, TutorialFlow.FirstPending(stages, 2));
            b = true;
            Assert.AreEqual(2, TutorialFlow.FirstPending(stages, 0));
            c = true;
            Assert.AreEqual(3, TutorialFlow.FirstPending(stages, 0));
        }

        // ---------- Consejos sueltos ----------

        [Test]
        public void ColaDeConsejos_NoMeteLosYaVistosNiLosRepetidos()
        {
            var progress = new TutorialProgress();
            progress.MarkHint("seen");
            var queue = new TutorialHintQueue();

            Assert.IsFalse(queue.Enqueue(new TutorialHint("seen", "k", 1), progress));
            Assert.IsTrue(queue.Enqueue(new TutorialHint("new", "k", 1), progress));
            Assert.IsFalse(queue.Enqueue(new TutorialHint("new", "k", 1), progress));
            Assert.AreEqual(1, queue.Count);
        }

        [Test]
        public void ColaDeConsejos_SaleElMasPrioritario_YTiraLosQueYaNoValen()
        {
            var progress = new TutorialProgress();
            var queue = new TutorialHintQueue();
            queue.Enqueue(new TutorialHint("low", "k", 1), progress);
            queue.Enqueue(new TutorialHint("stale", "k", 9, () => false), progress);
            queue.Enqueue(new TutorialHint("high", "k", 5), progress);

            Assert.AreEqual("high", queue.Dequeue().Id);
            Assert.AreEqual("low", queue.Dequeue().Id);
            Assert.IsNull(queue.Dequeue());
            Assert.AreEqual(0, queue.Count);
        }

        // ---------- ¿Llega el túnel? (TutorialReach) ----------

        // Mapa de mentira de 12×6. '#' = tierra sin plano, '.' = túnel o casilla abierta, 'N' = el nido (salida), 'E' = entrada de la sala.
        private static bool Reach(string[] rows, params RectInt[] targets)
        {
            int height = rows.Length, width = rows[0].Length;
            var seeds = new List<Vector2Int>();
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    if (rows[y][x] == 'N') seeds.Add(new Vector2Int(x, y));
            Func<Vector2Int, bool> passable = c => rows[c.y][c.x] != '#';
            return TutorialReach.Reaches(width, height, seeds, passable, targets);
        }

        private static readonly RectInt Entrance = new RectInt(9, 0, 3, 3);

        [Test]
        public void Llega_ConUnTunelQueUneElNidoConLaEntrada()
        {
            var map = new[]
            {
                "############",
                "############",
                "N..........E",
            };
            Assert.IsTrue(Reach(map, Entrance));
        }

        [Test]
        public void NoLlega_ConUnTunelCualquieraQueNoTocaLaEntrada()
        {
            // El túnel existe y sale del nido, pero se queda a mitad de camino: es justo el caso que antes se daba por bueno.
            var map = new[]
            {
                "############",
                "############",
                "N...####..#.",
            };
            Assert.IsFalse(Reach(map, Entrance));
        }

        [Test]
        public void NoLlega_SiElTunelTocaLaEntradaPeroNoEstaUnidoAlNido()
        {
            var isolated = new[]
            {
                "############",
                "############",
                "N#.......###",
            };
            Assert.IsFalse(Reach(isolated, new RectInt(5, 0, 3, 3)), "el túnel de la entrada no sale del nido");
        }

        [Test]
        public void Llega_EnDiagonal()
        {
            var map = new[]
            {
                "N###########",
                "#.##########",
                "##.#########",
            };
            Assert.IsTrue(Reach(map, new RectInt(2, 2, 3, 3)));
        }

        [Test]
        public void Llega_PorUnTunelConCodo()
        {
            var map = new[]
            {
                "...........E",
                ".##########.",
                "N##########.",
            };
            Assert.IsTrue(Reach(map, Entrance));
        }

        [Test]
        public void Reach_SinNidoSinDestinosOFueraDeLaRejilla_NoLlega()
        {
            Func<Vector2Int, bool> open = c => true;
            var target = new[] { new RectInt(2, 0, 1, 1) };
            Assert.IsFalse(TutorialReach.Reaches(5, 1, new Vector2Int[0], open, target), "sin nido");
            Assert.IsFalse(TutorialReach.Reaches(5, 1, null, open, target), "seeds nulo");
            Assert.IsFalse(TutorialReach.Reaches(5, 1, new[] { new Vector2Int(0, 0) }, open, new RectInt[0]), "sin destinos");
            Assert.IsFalse(TutorialReach.Reaches(5, 1, new[] { new Vector2Int(0, 0) }, open, null), "destinos nulo");
            Assert.IsFalse(TutorialReach.Reaches(5, 1, new[] { new Vector2Int(-3, 0), new Vector2Int(9, 9) }, open, target), "nido fuera");
            Assert.IsFalse(TutorialReach.Reaches(0, 0, new[] { new Vector2Int(0, 0) }, open, target), "rejilla vacía");
            Assert.IsFalse(TutorialReach.Reaches(5, 1, new[] { new Vector2Int(0, 0) }, null, target), "passable nulo");
        }

        [Test]
        public void Reach_ElNidoYaEnLaEntrada_Llega()
        {
            Func<Vector2Int, bool> closed = c => false;
            Assert.IsTrue(TutorialReach.Reaches(5, 1, new[] { new Vector2Int(2, 0) }, closed, new[] { new RectInt(2, 0, 1, 1) }));
        }
    }
}
