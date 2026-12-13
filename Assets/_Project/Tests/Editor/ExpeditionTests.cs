using System.Collections.Generic;
using System.Reflection;
using Myrmutation.Ants;
using Myrmutation.Core;
using Myrmutation.Expedition;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;
using Myrmutation.Localization;

namespace Myrmutation.Tests
{
    /// <summary>
    /// EditMode. Expedición (B3 · D4/D10): las necesidades se pausan desde que salen hasta que entregan o se cancela,
    /// no puede ir una hormiga con hambre ≥ 0,85 y quién sale (solo las apuntadas o, si no hay, obreras sin sala).
    /// Fuera del modo Play no hay Awake ni OnEnable: se llaman a mano y Ant.All se rellena aquí. Sin NestEntrance
    /// en la escena, salen y vuelven al momento (como en la alfa).
    /// </summary>
    public class ExpeditionTests
    {
        // E23: los textos que se comprueban están en español; se fuerza el idioma para que no dependa del sistema.
        [SetUp] public void ForceSpanish() => Loc.SetLanguage(Language.Es, save: false);
        [TearDown] public void RestoreLanguage() => Loc.Reload();

        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private ExpeditionSystem sys;
        private Room room;
        private readonly List<GameObject> created = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            Ant.All.Clear();
            var go = new GameObject("ExpeditionSystem (test)");
            created.Add(go);
            sys = go.AddComponent<ExpeditionSystem>();
            Set(sys, "logExpeditions", false);
            Call(sys, "Awake");
            var roomGo = new GameObject("Sala (test)");
            created.Add(roomGo);
            room = roomGo.AddComponent<Room>();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in created) if (go != null) Object.DestroyImmediate(go);
            created.Clear();
            Ant.All.Clear();
        }

        // ================= HAMBRE =================

        [Test]
        public void Necesidades_EnPausa_NiSubeElHambreNiBajaLaEnergia()
        {
            var needs = NewAnt().GetComponent<AntNeeds>();
            needs.SetHungerForTesting(0.5f);
            needs.SetEnergyForTesting(0.5f);

            needs.Paused = true;
            Call(needs, "Tick", 5f);
            Assert.AreEqual(0.5f, needs.Hunger01, 1e-5f, "En pausa el hambre no sube");
            Assert.AreEqual(0.5f, needs.Energy01, 1e-5f, "En pausa la energía no baja");

            needs.Paused = false;
            Call(needs, "Tick", 5f);
            Assert.Greater(needs.Hunger01, 0.5f, "Sin pausa vuelve a subir");
            Assert.Less(needs.Energy01, 0.5f, "Sin pausa vuelve a bajar");
        }

        [Test]
        public void Necesidades_EnPausa_NoMuereDeHambre()
        {
            var ant = NewAnt();
            var needs = ant.GetComponent<AntNeeds>();
            needs.SetHungerForTesting(1f);
            needs.Paused = true;
            for (int i = 0; i < 10; i++) Call(needs, "Tick", 5f);
            Assert.IsTrue(ant.IsAlive);
        }

        [Test]
        public void Expedicion_PausaLasNecesidadesDesdeQueSaleHastaQueEntrega()
        {
            var needs = NewAnt().GetComponent<AntNeeds>();
            Assert.IsTrue(sys.Send(1));
            Assert.IsTrue(needs.Paused, "Pausada al salir");

            Call(sys, "Return");
            Assert.IsFalse(needs.Paused, "Sin pausa al entregar el botín");
            Assert.AreEqual(ExpeditionPhase.None, sys.Phase);
        }

        [Test]
        public void Expedicion_Cancelada_QuitaLaPausa()
        {
            var needs = NewAnt().GetComponent<AntNeeds>();
            Assert.IsTrue(sys.Send(1));
            Call(sys, "Cancel", "test");
            Assert.IsFalse(needs.Paused);
        }

        [Test]
        public void ConHambre_085_NoPuedeIr()
        {
            var ant = NewAnt();
            var needs = ant.GetComponent<AntNeeds>();

            needs.SetHungerForTesting(0.84f);
            Assert.IsTrue(sys.CanVolunteer(ant));
            Assert.AreEqual(0, sys.CountHungry());

            needs.SetHungerForTesting(0.85f);
            Assert.IsFalse(sys.CanVolunteer(ant));
            Assert.IsTrue(sys.IsTooHungry(ant));
            Assert.AreEqual(1, sys.CountHungry(), "En el menú sale \"con hambre\"");
            Assert.IsFalse(sys.Send(1));

            sys.Volunteer(ant);
            Assert.AreEqual(0, sys.Volunteers.Count, "No se puede apuntar con hambre");
        }

        [Test]
        public void ApuntadaConHambre_SeQuedaApuntadaPeroNoSale()
        {
            var ant = NewAnt();
            NewAnt();   // obrera sin sala: no la sustituye
            sys.Volunteer(ant);
            ant.GetComponent<AntNeeds>().SetHungerForTesting(0.9f);

            Assert.AreEqual(0, sys.VolunteersReady);
            Assert.IsFalse(sys.CanSendAuto(1, out var reason));
            StringAssert.Contains("apuntadas", reason);
            Assert.AreEqual(1, sys.Volunteers.Count, "Sigue apuntada: irá cuando coma");
        }

        // ================= GRUPO =================

        [Test]
        public void ConApuntadas_SalenSoloLasApuntadas()
        {
            // El fallo: 1 apuntada y el contador en 7 → salían 7, incluidas obreras de salas.
            var volunteer = NewAnt();
            for (int i = 0; i < 3; i++) NewAnt();
            for (int i = 0; i < 3; i++) NewAnt(room);
            sys.Volunteer(volunteer);

            Assert.IsFalse(sys.CanSendAuto(7, out var reason));
            Assert.AreEqual("Sale la apuntada", reason);
            Assert.IsFalse(sys.Send(7));
            Assert.AreEqual(1, sys.Estimate(1).Ants);

            Assert.IsTrue(sys.Send(1));
            CollectionAssert.AreEqual(new[] { volunteer }, sys.AntsAway);
        }

        [Test]
        public void SinApuntadas_SoloObrerasSinSala()
        {
            var free = new[] { NewAnt(), NewAnt() };
            for (int i = 0; i < 3; i++) NewAnt(room);

            Assert.AreEqual(2, sys.CountUnassigned());
            Assert.IsFalse(sys.CanSendAuto(3, out var reason), "Nunca coge obreras de salas");
            Assert.AreEqual("Solo hay 2 obreras libres", reason);

            Assert.IsTrue(sys.Send(2));
            CollectionAssert.AreEquivalent(free, sys.AntsAway);
        }

        [Test]
        public void SinApuntadasNiObrerasSinSala_NoSale()
        {
            NewAnt(room);
            Assert.IsFalse(sys.CanSendAuto(1, out var reason));
            Assert.AreEqual("No hay obreras libres: apunta alguna desde su panel", reason);
        }

        // ================= BALANCE DE LA BETA =================

        [Test]
        public void Hojas_6PorCargaElevadaA085()
        {
            // Una Menor (carga 1): 6 × 1^0,85 = 6 → ±15 % = 5–7.
            NewAnt();
            var one = sys.Estimate(1);
            Assert.AreEqual(1f, one.Carry, 1e-4f);
            Assert.AreEqual(Mathf.RoundToInt(6f * 0.85f), one.LeavesMin);
            Assert.AreEqual(Mathf.RoundToInt(6f * 1.15f), one.LeavesMax);

            // Dos Mayor (carga 3 cada una, del asset): 6 × 6^0,85 ≈ 27,5 → 23–32.
            Ant.All.Clear();
            var mayor = UnityEditor.AssetDatabase.LoadAssetAtPath<Core.Data.CasteData>("Assets/_Project/Data/Castes/Caste_Mayor.asset");
            Assert.AreEqual(3f, mayor.baseStats.carryCapacity, 1e-4f, "Caste_Mayor: carryCapacity 3");
            NewAnt(caste: mayor); NewAnt(caste: mayor);
            var two = sys.Estimate(2);
            float average = 6f * Mathf.Pow(6f, 0.85f);
            Assert.AreEqual(6f, two.Carry, 1e-4f);
            Assert.AreEqual(Mathf.RoundToInt(average * 0.85f), two.LeavesMin);
            Assert.AreEqual(Mathf.RoundToInt(average * 1.15f), two.LeavesMax);
        }

        [Test]
        public void Botin_EntraEnLaEstimacionDelMenu()
        {
            for (int i = 0; i < 3; i++) NewAnt();
            var estimate = sys.Estimate(3);
            var args = new object[] { new List<Ant>(Ant.All), 0, null };   // RollLoot(group, out leaves, out preys)
            for (int i = 0; i < 200; i++)
            {
                typeof(ExpeditionSystem).GetMethod("RollLoot", Private).Invoke(sys, args);
                int leaves = (int)args[1];
                Assert.That(leaves, Is.InRange(estimate.LeavesMin, estimate.LeavesMax), "Lo que trae cabe en la estimación");
            }
        }

        [Test]
        public void Balance_ValoresPorDefecto()
        {
            Assert.AreEqual(20f, Get<float>(sys, "duration"), "Duración de la expedición: 20 s");

            var seasons = new GameObject("SeasonRules (test)");
            created.Add(seasons);
            var rules = seasons.AddComponent<Economy.SeasonRules>();
            Assert.AreEqual(1, Get<int[]>(rules, "foodPerAntPerDay")[(int)Season.Winter], "Invierno: 1 comida por hormiga y día");

            var rm = NewResources();
            Assert.AreEqual(20, rm.Get(ResourceType.Leaves), "Hojas al empezar: 20");
        }

        [Test]
        public void Festin_ComerPresa_GastaLaPresaYSuma8DeComida_ConSuEntradaEnElLog()
        {
            var rm = NewResources();
            int food = rm.Get(ResourceType.Food);
            var prey = new Prey { displayName = "Hormiga del desierto" };
            sys.AddPrey(prey);

            var menuGo = new GameObject("FeastMenuUI (test)");
            created.Add(menuGo);
            var menu = menuGo.AddComponent<Genetics.FeastMenuUI>();

            var log = new List<LogMessage>();
            System.Action<LogMessage> onLog = log.Add;
            EventBus.Subscribe(onLog);
            try
            {
                Assert.IsTrue(menu.EatPrey(prey));
            }
            finally
            {
                EventBus.Unsubscribe(onLog);
            }

            Assert.AreEqual(0, sys.PreyCount, "La presa se gasta");
            Assert.AreEqual(food + 8, rm.Get(ResourceType.Food), "+8 comida (valor por defecto del Inspector)");
            Assert.AreEqual(1, log.Count, "Una entrada en el log");
            StringAssert.Contains("+8 comida", log[0].Text);
            StringAssert.Contains(prey.displayName, log[0].Text);

            Assert.IsFalse(menu.EatPrey(prey), "Ya no está en el almacén");
            Assert.AreEqual(food + 8, rm.Get(ResourceType.Food));
        }

        // ================= MENÚ =================

        [Test]
        public void Menu_ContadorEmpiezaEn1_YSeBloqueaEnLasApuntadas()
        {
            for (int i = 0; i < 4; i++) NewAnt();
            var go = new GameObject("ExpeditionUI (test)");
            created.Add(go);
            var ui = go.AddComponent<ExpeditionUI>();
            Call(ui, "Awake");
            Call(ui, "Refresh");
            Assert.AreEqual(1, Get<int>(ui, "count"), "Empieza en 1");

            Call(ui, "ChangeCount", 2);
            Assert.AreEqual(3, Get<int>(ui, "count"));
            Assert.AreEqual("Salen 3 (libres)", Call(ui, "GroupText"));

            sys.Volunteer(Ant.All[0]);
            sys.Volunteer(Ant.All[1]);
            Call(ui, "Refresh");
            Assert.AreEqual(2, Get<int>(ui, "count"), "Bloqueado en las apuntadas");
            Call(ui, "ChangeCount", 1);
            Assert.AreEqual(2, Get<int>(ui, "count"), "Con apuntadas no se mueve");
            Assert.AreEqual("Salen 2 (apuntadas)", Call(ui, "GroupText"));
        }

        // ================= PANEL (prefab) =================

        private const string PanelPrefab = "Assets/_Project/Prefabs/Expedition/ExpeditionPanel.prefab";
        // Como en Game.unity: arriba a la izquierda, 130 por debajo del borde, crece hacia abajo.
        private const float PanelTop = 130f;

        [Test]
        public void Panel_TextosLargos_NoSeSolapanYCabeEnPantalla()
        {
            NewAnt(); NewAnt(); NewAnt();
            sys.Volunteer(Ant.All[0]);
            var root = Panel(out var ui);
            Call(ui, "Refresh");

            var info = Text(root, "InfoText");
            var status = Text(root, "StatusText");
            Assert.AreEqual("Libres: 3 · Apuntadas: 1 · Con hambre: 0", info.text);   // libres = sin sala (la apuntada también)
            StringAssert.StartsWith("Sale 1 (apuntada) · ~", status.text);
            StringAssert.Contains(" % presa", status.text, "El % va pegado al número (espacio de no separación)");
            Assert.IsTrue(info.font.HasCharacter(' '), "La fuente tiene el espacio de no separación");

            // Peor caso: textos de tres líneas, barra de progreso y aviso de vuelta a la vez.
            status.text = "Sale 1 (apuntada) · ~10–13 hojas · 36 % presa · 2.ª presa 20 % · " +
                          "texto largo de prueba para que salte de línea varias veces";
            root.Find("ProgressBar").gameObject.SetActive(true);
            root.Find("ResultText").gameObject.SetActive(true);
            Layout(root);

            Assert.Greater(status.rectTransform.rect.height, 42f * 1.5f, "La fila del estado crece con el texto");
            AssertNoOverlap(root);

            // 1920×1080 y móviles en apaisado (CanvasScaler de Game: 1920×1080, match 0,5).
            float height = root.rect.height;
            foreach (var screen in new[] { new Vector2(1920, 1080), new Vector2(2400, 1080), new Vector2(2532, 1170), new Vector2(1280, 720), new Vector2(2048, 1536) })
            {
                float scale = Mathf.Pow(2f, 0.5f * Mathf.Log(screen.x / 1920f, 2f) + 0.5f * Mathf.Log(screen.y / 1080f, 2f));
                float canvasHeight = screen.y / scale;
                Assert.LessOrEqual(PanelTop + height, canvasHeight, $"El panel ({height:0} de alto) se sale por abajo en {screen.x}×{screen.y}");
                Assert.LessOrEqual(20f + root.rect.width, screen.x / scale, $"El panel se sale por la derecha en {screen.x}×{screen.y}");
            }
        }

        [Test]
        public void Panel_ConApuntadas_MenosYMasDesactivadosYApagados()
        {
            for (int i = 0; i < 3; i++) NewAnt();
            var root = Panel(out var ui);
            Call(ui, "Refresh");
            Call(ui, "ChangeCount", 1);
            var minus = root.Find("GroupRow/MinusButton").GetComponent<UnityEngine.UI.Button>();
            var plus = root.Find("GroupRow/PlusButton").GetComponent<UnityEngine.UI.Button>();
            Assert.IsTrue(minus.interactable && plus.interactable, "Sin apuntadas, en 2 de 3: los dos activos");
            Assert.AreEqual(1f, Label(minus).alpha);

            sys.Volunteer(Ant.All[0]);
            Call(ui, "Refresh");
            Assert.IsFalse(minus.interactable, "Bloqueado por las apuntadas");
            Assert.IsFalse(plus.interactable, "Bloqueado por las apuntadas");
            Assert.Less(Label(minus).alpha, 0.5f, "El signo se apaga");
            Assert.Less(Label(plus).alpha, 0.5f, "El signo se apaga");

            // El fondo, con el tinte de desactivado, es más oscuro que el activo.
            var c = minus.colors;
            Assert.AreEqual(UnityEngine.UI.Selectable.Transition.ColorTint, minus.transition);
            Assert.Less(Luma(Over(minus.image.color * c.disabledColor)), Luma(Over(minus.image.color * c.normalColor)));
        }

        private RectTransform Panel(out ExpeditionUI ui)
        {
            var canvasGo = new GameObject("Canvas (test)", typeof(RectTransform), typeof(Canvas));
            created.Add(canvasGo);
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PanelPrefab);
            Assert.IsNotNull(prefab, PanelPrefab);
            var go = Object.Instantiate(prefab, canvasGo.transform, false);
            created.Add(go);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(600f, 0f);   // ancho de Game.unity
            ui = go.GetComponent<ExpeditionUI>();
            Call(ui, "Awake");
            return rt;
        }

        private static void Layout(RectTransform root)
        {
            foreach (var t in root.GetComponentsInChildren<TMPro.TMP_Text>(true)) t.ForceMeshUpdate(true, true);
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(root);
        }

        // Cada fila activa empieza por debajo de donde acaba la anterior, y cada texto cabe en su fila.
        private static void AssertNoOverlap(RectTransform root)
        {
            float previousBottom = float.MaxValue;
            string previous = null;
            foreach (RectTransform child in root)
            {
                if (!child.gameObject.activeSelf) continue;
                var corners = new Vector3[4];
                child.GetWorldCorners(corners);
                float top = corners[1].y, bottom = corners[0].y;
                Assert.LessOrEqual(top, previousBottom + 0.01f, $"{child.name} pisa a {previous}");
                if (child.TryGetComponent<TMPro.TMP_Text>(out var text))
                    Assert.GreaterOrEqual(child.rect.height + 0.5f, text.preferredHeight, $"{child.name} no cabe en su fila");
                previousBottom = bottom;
                previous = child.name;
            }
        }

        private static TMPro.TMP_Text Text(Transform root, string name) => root.Find(name).GetComponent<TMPro.TMP_Text>();

        private static TMPro.TMP_Text Label(UnityEngine.UI.Button b) => b.GetComponentInChildren<TMPro.TMP_Text>(true);

        // Color sobre el fondo del panel (0,10; 0,15; 0,26).
        private static Color Over(Color c) => Color.Lerp(new Color(0.10f, 0.15f, 0.26f), c, c.a);

        private static float Luma(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        // ================= AUXILIARES =================

        private ResourceManager NewResources()
        {
            var go = new GameObject("ResourceManager (test)");
            created.Add(go);
            var rm = go.AddComponent<ResourceManager>();
            Call(rm, "Awake");
            return rm;
        }

        private Ant NewAnt(Room assigned = null, Core.Data.CasteData caste = null)
        {
            var go = new GameObject("Ant (test)");
            created.Add(go);
            var ant = go.AddComponent<Ant>();
            var needs = go.AddComponent<AntNeeds>();
            if (caste != null) Set(ant, "caste", caste);   // Awake copia sus baseStats a Stats
            Call(ant, "Awake");
            Call(needs, "Awake");
            ant.AssignedRoom = assigned;
            Ant.All.Add(ant);
            return ant;
        }

        private static object Call(object target, string method, params object[] args) =>
            target.GetType().GetMethod(method, Private | BindingFlags.Public).Invoke(target, args.Length == 0 ? null : args);

        private static T Get<T>(object target, string field) => (T)target.GetType().GetField(field, Private).GetValue(target);

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, Private).SetValue(target, value);
    }
}
