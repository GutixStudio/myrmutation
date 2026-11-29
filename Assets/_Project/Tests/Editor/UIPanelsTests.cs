using System.Collections.Generic;
using System.Reflection;
using Myrmutation.Building;
using Myrmutation.Core;
using Myrmutation.Core.Data;
using Myrmutation.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Myrmutation.Tests
{
    /// <summary>
    /// EditMode. Un solo panel abierto a la vez (PanelRegistry, HudTabs), la lista de hormigas en el modo Construcción
    /// y que el panel de sala enseñe todas sus obreras. Fuera del modo Play no hay Awake: se llama a mano.
    /// </summary>
    public class UIPanelsTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly List<GameObject> created = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            PanelRegistry.CloseAll();
            Ant.All.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            PanelRegistry.CloseAll();
            CameraController.ToolMode = false;
            foreach (var go in created) if (go != null) Object.DestroyImmediate(go);
            created.Clear();
            Ant.All.Clear();
        }

        // ================= REGISTRO =================

        [Test]
        public void Registro_AbrirUnoCierraLosDemas()
        {
            object a = new object(), b = new object();
            int closedA = 0, closedB = 0;
            PanelRegistry.Opened(a, () => closedA++);
            PanelRegistry.Opened(b, () => closedB++);

            Assert.AreEqual(1, closedA, "Abrir B cierra A");
            Assert.AreEqual(0, closedB);
            Assert.IsFalse(PanelRegistry.IsOpen(a));
            Assert.IsTrue(PanelRegistry.IsOpen(b));
            Assert.AreEqual(1, PanelRegistry.OpenCount);

            PanelRegistry.Opened(b, () => closedB++);   // reabrir el mismo (otra hormiga) no lo cierra
            Assert.AreEqual(0, closedB);
            Assert.AreEqual(1, PanelRegistry.OpenCount);
        }

        [Test]
        public void Registro_CerradoPorSuBoton_NoSeVuelveACerrar()
        {
            object a = new object(), b = new object();
            int closedA = 0;
            PanelRegistry.Opened(a, () => closedA++);
            PanelRegistry.Closed(a);
            PanelRegistry.Opened(b, null);
            Assert.AreEqual(0, closedA);
        }

        [Test]
        public void Registro_CloseAll_CierraTodos_AunqueAlCerrarSeAvise()
        {
            object a = new object();
            int closed = 0;
            PanelRegistry.Opened(a, () => { closed++; PanelRegistry.Closed(a); });   // como Close() de los paneles
            PanelRegistry.CloseAll();
            Assert.AreEqual(1, closed);
            Assert.AreEqual(0, PanelRegistry.OpenCount);
        }

        [Test]
        public void Registro_PanelDestruido_NoSeLlama()
        {
            var go = new GameObject("Panel destruido (test)");
            bool called = false;
            PanelRegistry.Opened(go, () => called = true);
            Object.DestroyImmediate(go);
            PanelRegistry.CloseAll();
            Assert.IsFalse(called);
        }

        // ================= PESTAÑAS DEL HUD =================

        [Test]
        public void Pestanas_AbrirUnaCierraOtroPanel_YAbrirOtroCierraLaPestana()
        {
            var tabs = NewTabs(out var nursery, out var expedition);
            object antPanel = new object();
            bool antClosed = false;
            PanelRegistry.Opened(antPanel, () => antClosed = true);

            tabs.Toggle(0);
            Assert.IsTrue(nursery.activeSelf);
            Assert.IsTrue(antClosed, "Abrir la Guardería cierra el panel de hormiga");

            tabs.Toggle(1);
            Assert.IsFalse(nursery.activeSelf);
            Assert.IsTrue(expedition.activeSelf);

            PanelRegistry.Opened(new object(), null);   // p. ej. se abre el panel de sala
            Assert.IsFalse(expedition.activeSelf, "Abrir otro panel cierra la pestaña de expedición");

            tabs.Toggle(1);
            PanelRegistry.CloseAll();   // modo Construcción
            Assert.IsFalse(expedition.activeSelf);
        }

        // ================= MODO CONSTRUCCIÓN =================

        [Test]
        public void ModoConstruccion_OcultaLaListaDeHormigas_YAlSalirVuelve()
        {
            var list = NewUI<AntListUI>("AntListUI (test)");
            var tab = Get<Button>(list, "tabButton");
            list.Open();
            Assert.IsTrue(list.IsOpen);

            CameraController.ToolMode = true;
            Call(list, "UpdateBuildMode");
            Assert.IsFalse(list.IsOpen, "Se cierra el cajón");
            Assert.IsFalse(tab.gameObject.activeSelf, "Se oculta la pestaña \"Hormigas N\"");
            list.Open();
            Assert.IsFalse(list.IsOpen, "En el modo no se abre");

            CameraController.ToolMode = false;
            Call(list, "UpdateBuildMode");
            Assert.IsTrue(tab.gameObject.activeSelf, "Al salir vuelve la pestaña");
            Assert.IsFalse(list.IsOpen);
        }

        // ================= PANEL DE SALA =================

        // 1920×1080 y móvil apaisado 2400×1080 (CanvasScaler de Game: 1920×1080, match 0,5 → lienzo de 2147×966).
        [TestCase(1920, 1080)]
        [TestCase(2400, 1080)]
        public void PanelDeSala_LlenaConSuDescripcion_EnsenaLasCuatroObrerasEnterasSinScroll(int screenW, int screenH)
        {
            float scale = Mathf.Pow(2f, 0.5f * Mathf.Log(screenW / 1920f, 2f) + 0.5f * Mathf.Log(screenH / 1080f, 2f));
            var canvasSize = new Vector2(screenW / scale, screenH / scale);

            var data = UnityEditor.AssetDatabase.LoadAssetAtPath<RoomData>("Assets/_Project/Data/Rooms/Room_Fungus.asset");
            Assert.IsNotNull(data);
            var roomGo = new GameObject("Sala (test)");
            created.Add(roomGo);
            var room = roomGo.AddComponent<Room>();
            room.Data = data;
            for (int i = 0; i < data.workerCapacity; i++)
            {
                var antGo = new GameObject("Obrera (test)");
                created.Add(antGo);
                var ant = antGo.AddComponent<Ant>();
                ant.AssignedRoom = room;
                Ant.All.Add(ant);
            }

            var panelUi = NewUI<RoomPanelUI>("RoomPanelUI (test)", canvasSize);
            panelUi.Open(room);
            var panel = Get<RectTransform>(panelUi, "panel");
            foreach (var t in panel.GetComponentsInChildren<TMPro.TMP_Text>(true)) t.ForceMeshUpdate(true, true);
            var content = Get<RectTransform>(panelUi, "listContent");
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel);

            // Estirado entre las barras del HUD (márgenes por defecto: 120 arriba, 130 abajo).
            Assert.AreEqual(canvasSize.y - 120f - 130f, panel.rect.height, 0.5f, "El panel ocupa el alto entre las barras");

            var rows = Get<List<GameObject>>(panelUi, "rows");
            Assert.AreEqual(data.workerCapacity, rows.Count, "Una fila por obrera");
            var viewport = (RectTransform)content.parent;
            Assert.GreaterOrEqual(viewport.rect.height + 0.5f, content.rect.height,
                $"En {screenW}×{screenH} la lista mide {viewport.rect.height:0} de alto y las {rows.Count} filas necesitan {content.rect.height:0}. " +
                $"Filas del panel: {Heights(panel)}");

            var view = WorldRect(viewport);
            foreach (var row in rows)
            {
                var r = WorldRect((RectTransform)row.transform);
                Assert.AreEqual(88f, r.height, 0.5f, "Filas de 88");
                Assert.IsTrue(r.yMin >= view.yMin - 0.5f && r.yMax <= view.yMax + 0.5f, $"{row.name} se ve entera en {screenW}×{screenH}");
            }

            var scroll = viewport.GetComponentInParent<ScrollRect>();
            Assert.IsNotNull(scroll.verticalScrollbar, "Hay barra de scroll por si no caben");
            Assert.AreEqual(ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport, scroll.verticalScrollbarVisibility);

            panelUi.Close();   // DestroyImmediate de las filas fuera de Play: sin errores en el log
            Assert.AreEqual(0, rows.Count);
        }

        [Test]
        public void Silueta_ShaderCompila()
        {
            var shader = Shader.Find("Myrmutation/BlueprintSilhouette");
            Assert.IsNotNull(shader);
            Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(shader), "El shader de la silueta tiene errores");
        }

        private static string Heights(RectTransform panel)
        {
            var parts = new List<string>();
            foreach (RectTransform c in panel)
                if (c.gameObject.activeSelf) parts.Add($"{c.name} {c.rect.height:0} (pref {LayoutUtility.GetPreferredHeight(c):0})");
            return string.Join(", ", parts);
        }

        private static Rect WorldRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        // ================= AUXILIARES =================

        private HudTabs NewTabs(out GameObject nursery, out GameObject expedition)
        {
            var go = new GameObject("HudTabs (test)");
            created.Add(go);
            nursery = new GameObject("NurseryBar (test)");
            expedition = new GameObject("ExpeditionPanel (test)");
            created.Add(nursery);
            created.Add(expedition);
            var tabs = go.AddComponent<HudTabs>();
            var list = new List<HudTabs.Tab>
            {
                new HudTabs.Tab { panel = nursery },
                new HudTabs.Tab { panel = expedition },
            };
            Set(tabs, "tabs", list);
            tabs.CloseAll();
            return tabs;
        }

        // Lienzo en espacio de mundo para fijar su tamaño (en pantalla lo marcaría la ventana del editor).
        private T NewUI<T>(string name, Vector2? canvasSize = null) where T : MonoBehaviour
        {
            var canvasGo = new GameObject("Canvas (test)", typeof(RectTransform), typeof(Canvas));
            created.Add(canvasGo);
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)canvasGo.transform).sizeDelta = canvasSize ?? new Vector2(1920f, 1080f);
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(canvasGo.transform, false);
            var ui = go.AddComponent<T>();
            Call(ui, "Awake");
            return ui;
        }

        private static object Call(object target, string method, params object[] args) =>
            target.GetType().GetMethod(method, Private | BindingFlags.Public).Invoke(target, args.Length == 0 ? null : args);

        private static T Get<T>(object target, string field) => (T)target.GetType().GetField(field, Private).GetValue(target);

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, Private).SetValue(target, value);
    }
}
