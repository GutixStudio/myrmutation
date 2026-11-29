using System.Collections.Generic;
using System.Reflection;
using Myrmutation.Core;
using Myrmutation.UI;
using Myrmutation.UI.EditorTools;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Myrmutation.Tests
{
    /// <summary>
    /// EditMode. Layout para móvil: Game.unity con el canvas a varias resoluciones y safe areas simuladas
    /// (Match = 1: el canvas mide siempre 1080 de alto), "Gira el móvil" (pausa y reanuda) y Match = 1 en las escenas.
    /// Las escenas se abren aditivas y se cierran sin guardar.
    /// </summary>
    public class MobileLayoutTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private const float Eps = 0.5f;
        private const float ItchCorner = 120f;

        /// <summary>Pantalla (px) y su safe area simulado: iPhone apaisado con muesca e indicador, Android con cámara, PC e iPad.</summary>
        public static IEnumerable<TestCaseData> Screens()
        {
            yield return new TestCaseData(2532, 1170, new Rect(141, 63, 2250, 1107)).SetName("iPhone 2532x1170");
            yield return new TestCaseData(2400, 1080, new Rect(80, 0, 2320, 1080)).SetName("Android 2400x1080");
            yield return new TestCaseData(1920, 1080, new Rect(0, 0, 1920, 1080)).SetName("PC 1920x1080");
            yield return new TestCaseData(2048, 1536, new Rect(0, 0, 2048, 1536)).SetName("iPad 2048x1536");
        }

        private Scene scene;
        private readonly List<GameObject> created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            if (scene.IsValid()) EditorSceneManager.CloseScene(scene, true);
            scene = default;
            foreach (var go in created) if (go != null) Object.DestroyImmediate(go);
            created.Clear();
            PanelRegistry.CloseAll();
            Time.timeScale = 1f;
        }

        // ================= BARRA INFERIOR =================

        [TestCaseSource(nameof(Screens))]
        public void BarraInferior_SinSolapes_DentroDelSafeArea_YEsquinaLibre(int w, int h, Rect safeArea)
        {
            var canvas = OpenGame(w, h, safeArea, out var safe);
            var hudTabs = Find<HudTabs>();
            var row = ((Button)Get(Find<EventLogUI>(), "openButton")).transform.parent;
            Assert.AreSame(hudTabs.transform, row.parent, "la fila de pestañas está en la barra inferior");

            var rects = new List<(string name, Rect rect)>();
            foreach (RectTransform tab in row)
            {
                if (!tab.gameObject.activeSelf) continue;
                rects.Add((tab.name, WorldRect(tab)));
                var label = tab.GetComponentInChildren<TMP_Text>(true);
                Assert.LessOrEqual(label.GetPreferredValues(label.text).x, label.rectTransform.rect.width + Eps, $"'{label.text}' cabe");
            }
            CollectionAssert.AreEqual(new[] { "NurseryTab", "ExpeditionTab", "BuildButton", "LogTab" }, rects.ConvertAll(r => r.name));
            var speedBar = (RectTransform)((Button)Get(Find<HUD>(), "pauseButton")).transform.parent;
            rects.Add((speedBar.name, WorldRect(speedBar)));

            Rect safeRect = WorldRect(safe), canvasRect = WorldRect(canvas);
            var corner = new Rect(canvasRect.xMax - ItchCorner, canvasRect.yMin, ItchCorner, ItchCorner);
            for (int i = 0; i < rects.Count; i++)
            {
                AssertInside(safeRect, rects[i].rect, rects[i].name);
                Assert.IsFalse(Overlaps(corner, rects[i].rect), $"{rects[i].name} deja libre la esquina de itch");
                for (int j = i + 1; j < rects.Count; j++)
                    Assert.IsFalse(Overlaps(rects[i].rect, rects[j].rect), $"{rects[i].name} no se solapa con {rects[j].name}");
            }
        }

        // ================= BARRA SUPERIOR =================

        [TestCaseSource(nameof(Screens))]
        public void BarraSuperior_AcabaAntesDeSalir_YRecursosSinTruncar(int w, int h, Rect safeArea)
        {
            OpenGame(w, h, safeArea, out var safe);
            var hud = Find<HUD>();
            var quit = (RectTransform)((Button)Get(hud, "quitButton")).transform;
            var day = (TMP_Text)Get(hud, "dayText");
            var bar = (RectTransform)day.transform.parent;

            // La etiqueta más larga con el número más alto realista; el ritmo, debajo.
            var resources = new[] { ("foodText", "Comida"), ("leavesText", "Hojas"), ("fungusText", "Hongo"), ("biomassText", "Biomasa") };
            foreach (var (field, label) in resources)
                ((TMP_Text)Get(hud, field)).text = $"{label} 999\n<size=32>-99/min</size>";
            Relayout(safe);

            Rect quitRect = WorldRect(quit);
            AssertInside(WorldRect(safe), quitRect, "Salir");
            foreach (RectTransform child in bar)
                Assert.LessOrEqual(WorldRect(child).xMax, quitRect.xMin + Eps, $"{child.name} acaba antes de Salir");

            foreach (var (field, label) in resources)
            {
                var text = (TMP_Text)Get(hud, field);
                text.ForceMeshUpdate();
                Assert.IsFalse(text.isTextTruncated,
                    $"{label} 999 cabe sin '…' (tiene {text.rectTransform.rect.width:0} px, necesita {text.GetPreferredValues(text.text).x:0})");
                Assert.AreEqual(2, text.textInfo.lineCount, $"{label}: el valor en una línea y el ritmo debajo");
            }
        }

        // ================= PESTAÑA HORMIGAS Y POBLACIÓN =================

        [TestCaseSource(nameof(Screens))]
        public void HormigasYPoblacion_NoTocanLaBarraSuperiorNiLosAvisos(int w, int h, Rect safeArea)
        {
            OpenGame(w, h, safeArea, out var safe);
            var hud = Find<HUD>();
            var bar = (RectTransform)((TMP_Text)Get(hud, "dayText")).transform.parent;
            var quit = (RectTransform)((Button)Get(hud, "quitButton")).transform;

            Call(Find<AntListUI>(), "Awake");   // crea la pestaña "Hormigas N"
            var chipText = (TMP_Text)Call(hud, "CreatePopulationChip");
            chipText.text = "Obreras 99 (99 libres)";
            var log = Find<EventLogUI>();
            Relayout(safe);
            Call(log, "PlaceToastContainer");

            var tab = WorldRect(Find<AntListUI>().transform.Find("AntListTab") as RectTransform);
            var chip = WorldRect((RectTransform)chipText.transform.parent);
            var toasts = WorldRect((RectTransform)Get(log, "toastContainer"));
            Rect barRect = WorldRect(bar), quitRect = WorldRect(quit), safeRect = WorldRect(safe);

            AssertInside(safeRect, tab, "Hormigas");
            AssertInside(safeRect, chip, "Obreras");
            Assert.IsFalse(Overlaps(tab, barRect), "Hormigas no toca la barra superior");
            Assert.IsFalse(Overlaps(chip, barRect) || Overlaps(chip, quitRect), "Obreras no toca la barra superior ni Salir");
            Assert.LessOrEqual(toasts.yMax, chip.yMin + Eps, "los avisos empiezan debajo de Obreras");
            Assert.LessOrEqual(toasts.yMax, barRect.yMin + Eps, "los avisos empiezan debajo de la barra superior");
        }

        // ================= REGISTRO COMO PESTAÑA =================

        [Test]
        public void Registro_SeComportaComoLasPestanas()
        {
            OpenGame(1920, 1080, new Rect(0, 0, 1920, 1080), out _);
            var tabs = Find<HudTabs>();
            var log = Find<EventLogUI>();
            Call(tabs, "Awake");
            Call(log, "Awake");
            var panel = (GameObject)Get(log, "panel");
            var nursery = Tab(tabs, 0);
            tabs.CloseAll();   // lo que hace su Start

            tabs.Toggle(0);
            Assert.IsTrue(nursery.activeSelf);
            ((Button)Get(log, "openButton")).onClick.Invoke();
            Assert.IsTrue(panel.activeSelf, "Registro abre su panel");
            Assert.IsFalse(nursery.activeSelf, "y cierra la Guardería");

            tabs.Toggle(0);
            Assert.IsFalse(panel.activeSelf, "abrir la Guardería cierra el Registro");
            ((Button)Get(log, "openButton")).onClick.Invoke();
            ((Button)Get(log, "openButton")).onClick.Invoke();
            Assert.IsFalse(panel.activeSelf, "pulsarlo otra vez lo cierra");
        }

        // ================= AVISOS =================

        [Test]
        public void Avisos_AnchoMinimo_YComoMucho35PorCiento()
        {
            Assert.AreEqual(672f, EventLogUI.ToastWidth(1920f, 0.35f, 420f), 1e-3f);
            Assert.AreEqual(504f, EventLogUI.ToastWidth(1440f, 0.35f, 420f), 1e-3f, "iPad: 35 %");
            Assert.AreEqual(420f, EventLogUI.ToastWidth(600f, 0.35f, 420f), 1e-3f, "estrecha: nunca por debajo del mínimo");

            OpenGame(1920, 1080, new Rect(0, 0, 1920, 1080), out _);
            Assert.AreEqual(0.35f, (float)Get(Find<EventLogUI>(), "maxWidthFraction"), 1e-4f, "Game.unity no sobrescribe el 35 %");
        }

        // ================= SAFE AREA =================

        [Test]
        public void SafeArea_AnclasDelRectanguloSeguro()
        {
            SafeAreaFitter.Anchors(new Rect(141, 63, 2250, 1107), new Vector2(2532, 1170), out var min, out var max);
            Assert.AreEqual(141f / 2532f, min.x, 1e-5f);
            Assert.AreEqual(63f / 1170f, min.y, 1e-5f);
            Assert.AreEqual(2391f / 2532f, max.x, 1e-5f);
            Assert.AreEqual(1f, max.y, 1e-5f);

            SafeAreaFitter.Anchors(new Rect(0, 0, 0, 0), Vector2.zero, out min, out max);
            Assert.AreEqual(Vector2.zero, min, "sin pantalla: entera");
            Assert.AreEqual(Vector2.one, max);
        }

        [Test]
        public void Game_TodaLaUICuelgaDeSafeArea()
        {
            var canvas = OpenGame(1920, 1080, new Rect(0, 0, 1920, 1080), out var safe);
            Assert.AreEqual(1, canvas.childCount, "el Canvas solo tiene SafeArea");
            Assert.IsNotNull(safe.GetComponent<SafeAreaFitter>());
            Assert.AreEqual("HUD", safe.GetChild(0).name, "se mantiene el orden de hermanos");
        }

        // ================= CANVAS SCALER =================

        [Test]
        public void Escenas_CanvasScalerPorAlto()
        {
            foreach (var path in MobileLayoutSetup.Scenes)
            {
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                int count = 0;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var s in root.GetComponentsInChildren<CanvasScaler>(true))
                    {
                        count++;
                        Assert.AreEqual(CanvasScaler.ScaleMode.ScaleWithScreenSize, s.uiScaleMode, path);
                        Assert.AreEqual(new Vector2(1920f, 1080f), s.referenceResolution, path);
                        Assert.AreEqual(1f, s.matchWidthOrHeight, 1e-4f, $"{path}: Match = 1");
                    }
                Assert.Greater(count, 0, $"{path} tiene CanvasScaler");
                EditorSceneManager.CloseScene(scene, true);
                scene = default;
            }
        }

        // ================= GIRA EL MÓVIL =================

        [Test]
        public void Vertical_PausaYReanudaALaVelocidadAnterior()
        {
            var gm = NewGameManager(2);
            var guard = NewGuard();

            guard.SetBlocked(true);
            Assert.AreEqual(0, gm.Speed, "en vertical, pausa");
            Assert.AreEqual(GameState.Paused, gm.State);
            guard.SetBlocked(true);   // seguir en vertical no cambia nada
            guard.SetBlocked(false);
            Assert.AreEqual(2, gm.Speed, "en horizontal, vuelve a ×2");
        }

        [Test]
        public void Vertical_YaEnPausa_SigueEnPausaAlVolver()
        {
            var gm = NewGameManager(0);   // p. ej. en el modo Construcción
            var guard = NewGuard();
            guard.SetBlocked(true);
            guard.SetBlocked(false);
            Assert.AreEqual(0, gm.Speed);
        }

        [Test]
        public void Vertical_EscenaNueva_PausaSuGameManager_YSinErrorAlVolver()
        {
            var first = NewGameManager(3);
            var guard = NewGuard();
            guard.SetBlocked(true);

            Object.DestroyImmediate(first.gameObject);   // cambio de escena
            var second = NewGameManager(1);
            guard.PauseCurrent();                         // sceneLoaded
            Assert.AreEqual(0, second.Speed, "la escena nueva empieza en pausa");
            guard.SetBlocked(false);
            Assert.AreEqual(1, second.Speed, "y vuelve a su velocidad");

            guard.SetBlocked(true);
            Object.DestroyImmediate(second.gameObject);
            Assert.DoesNotThrow(() => guard.SetBlocked(false), "sin GameManager no hay nada que reanudar");
        }

        // ================= AYUDAS =================

        /// <summary>Abre Game.unity con el canvas del tamaño que daría Match = 1 y SafeArea ajustado al safe area simulado.</summary>
        private RectTransform OpenGame(int w, int h, Rect safeArea, out RectTransform safe)
        {
            scene = EditorSceneManager.OpenScene(MobileLayoutSetup.GameScene, OpenSceneMode.Additive);
            var canvas = Find<HUD>().GetComponentInParent<Canvas>(true).rootCanvas;
            canvas.renderMode = RenderMode.WorldSpace;   // para fijar su tamaño a mano
            var rt = (RectTransform)canvas.transform;
            rt.localScale = Vector3.one;
            rt.sizeDelta = new Vector2(1080f * w / h, 1080f);
            safe = (RectTransform)rt.Find("SafeArea");
            Assert.IsNotNull(safe, "Game.unity tiene SafeArea (Myrmutation → UI → Montar layout móvil)");
            safe.GetComponent<SafeAreaFitter>().Fit(safeArea, new Vector2(w, h));
            Relayout(rt);
            return rt;
        }

        private static void Relayout(RectTransform root)
        {
            var canvas = root.GetComponentInParent<Canvas>().rootCanvas.transform as RectTransform;
            for (int i = 0; i < 2; i++)   // dos pasadas: Content Size Fitter dentro de Layout Group
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(canvas);
            }
        }

        private T Find<T>() where T : Component
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var c = root.GetComponentInChildren<T>(true);
                if (c != null) return c;
            }
            Assert.Fail($"{typeof(T).Name} en Game.unity");
            return null;
        }

        private GameManager NewGameManager(int speed)
        {
            var go = new GameObject("GameManager (test)");
            created.Add(go);
            var gm = go.AddComponent<GameManager>();
            Call(gm, "Awake");
            gm.SetSpeed(speed);
            return gm;
        }

        private OrientationGuard NewGuard()
        {
            var go = new GameObject("OrientationGuard (test)");
            created.Add(go);
            return go.AddComponent<OrientationGuard>();
        }

        private static GameObject Tab(HudTabs tabs, int i) =>
            ((List<HudTabs.Tab>)Get(tabs, "tabs"))[i].panel;

        private static Rect WorldRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        private static bool Overlaps(Rect a, Rect b) =>
            a.xMin < b.xMax - Eps && b.xMin < a.xMax - Eps && a.yMin < b.yMax - Eps && b.yMin < a.yMax - Eps;

        private static void AssertInside(Rect outer, Rect inner, string name)
        {
            Assert.IsTrue(inner.xMin >= outer.xMin - Eps && inner.xMax <= outer.xMax + Eps &&
                          inner.yMin >= outer.yMin - Eps && inner.yMax <= outer.yMax + Eps,
                          $"{name} {inner} dentro del safe area {outer}");
        }

        private static object Get(object target, string field) =>
            target.GetType().GetField(field, Private).GetValue(target);

        private static object Call(object target, string method) =>
            target.GetType().GetMethod(method, Private | BindingFlags.Public).Invoke(target, null);
    }
}
