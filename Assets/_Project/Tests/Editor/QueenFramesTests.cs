using System.Reflection;
using Myrmutation.Ants;
using Myrmutation.Building;
using Myrmutation.Core;
using Myrmutation.Core.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Myrmutation.Tests
{
    /// <summary>
    /// EditMode. Reina de fotogramas enteros (AntVisual): los 17 dibujos del prefab, el bucle de parada, el andar atado a la
    /// distancia recorrida, el volteo y que los genes no le pongan piezas. Los pies en el suelo, en
    /// PixelArtTests.AntVisual_PatasEnElSueloDeLaRuta.
    /// </summary>
    public class QueenFramesTests
    {
        private const string AntPrefab = "Assets/_Project/Prefabs/Ants/Ant.prefab";
        private const int IdleCount = 5, WalkCount = 12;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        private GameObject ant;
        private AntVisual visual;
        private AntActuator actuator;
        private INavigator navigator;

        [SetUp]
        public void SetUp()
        {
            navigator = Navigation.Current;
            Navigation.Current = null;   // sin navegador: MoveTo va en línea recta
            ant = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AntPrefab));
            typeof(Ant).GetField("isQueen", Private).SetValue(ant.GetComponent<Ant>(), true);
            visual = ant.GetComponent<AntVisual>();
            actuator = ant.GetComponent<AntActuator>();
            Call(actuator, "Awake");
            Call(visual, "Awake");
            Call(visual, "Start");
        }

        [TearDown]
        public void TearDown()
        {
            Navigation.Current = navigator;
            Object.DestroyImmediate(ant);
        }

        [Test]
        public void Prefab_TieneLos17FotogramasEnOrden_YLasMedidasSalenDelLienzo()
        {
            var idle = (Sprite[])Get("queenIdle");
            var walk = (Sprite[])Get("queenWalk");
            Assert.AreEqual(IdleCount, idle.Length, "parada (menú Myrmutation → Hormiga → Asignar fotogramas de la reina)");
            Assert.AreEqual(WalkCount, walk.Length, "andar");
            for (int i = 0; i < IdleCount; i++) Check(idle[i], $"queen_idle_{i + 1}");
            for (int i = 0; i < WalkCount; i++) Check(walk[i], $"queen_walk_{i + 1}");

            Assert.AreEqual(58f / 64f, visual.Width, 1e-5f);
            Assert.AreEqual(visual.Width, AntVisual.QueenWidth, 1e-5f, "el hueco de la Sala Real usa el mismo ancho");
            Assert.AreEqual(-0.175f, visual.GroundOffset, 1e-5f, "pisa igual que la obrera");
            Assert.AreEqual(-0.175f + 32f / 64f, visual.Top, 1e-5f, "altura de la burbuja de estado");

            static void Check(Sprite s, string name)
            {
                Assert.AreEqual(name, s.name);
                Assert.AreEqual(new Vector2(58f, 32f), s.rect.size, name);
                Assert.AreEqual(new Vector2(29f, 0f), s.pivot, $"{name}: pivote abajo al centro");
            }
        }

        [Test]
        public void Parada_RecorreLos5FotogramasEnBucle()
        {
            float rate = (float)Get("queenIdleRate");
            for (int i = 0; i <= IdleCount; i++)
            {
                Set("animTime", (i + 0.5f) / rate);
                Call(visual, "Animate");
                Assert.AreEqual($"queen_idle_{i % IdleCount + 1}", Shown);
            }
        }

        [Test]
        public void Andar_UnFotogramaPorZancada_SoloSiSeMueve_YAlPararEmpiezaElBucle()
        {
            float stride = (float)Get("queenStride");
            Assert.IsTrue(actuator.MoveTo(Vector3.right * 100f));
            Move(stride * 0.5f);   // a mitad de zancada, lejos de los redondeos
            Assert.AreEqual("queen_walk_1", Shown);
            for (int i = 1; i <= WalkCount; i++)
            {
                Move(stride);
                Assert.AreEqual($"queen_walk_{i % WalkCount + 1}", Shown, $"tras {i} zancadas");
            }

            Move(stride);
            Move(0f);
            Move(0f);
            Assert.AreEqual("queen_walk_2", Shown, "sin avanzar no cambia de fotograma");

            actuator.Stop();
            Call(visual, "Animate");
            Assert.AreEqual("queen_idle_1", Shown, "el bucle de parada empieza por el principio");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void MiraHaciaDondeAnda(bool right)
        {
            typeof(AntActuator).GetMethod("SetFacing", Private).Invoke(actuator, new object[] { right });
            Call(visual, "LateUpdate");
            // El dibujo mira a la izquierda: al derecho (x > 0) mira a la izquierda.
            Assert.AreEqual(right ? -1f : 1f, Mathf.Sign(Renderer(AntLayer.Legs).transform.lossyScale.x));
        }

        [Test]
        public void Genes_SinPiezasEnLaReina_YLaTaraTineElDibujoSinMoverLosPies()
        {
            var tex = new Texture2D(32, 20);
            var gene = ScriptableObject.CreateInstance<GeneData>();
            var flaw = ScriptableObject.CreateInstance<GeneData>();
            try
            {
                gene.slot = BodySlot.Head;
                gene.bodyPart = Sprite.Create(tex, new Rect(0, 0, 32, 20), new Vector2(0.5f, 0f), PixelArt.PPU);
                var original = Renderer(AntLayer.Legs).sprite;

                ant.GetComponent<Ant>().Genes.Add(gene);
                visual.Refresh();
                visual.SetPart(BodySlot.Abdomen, gene.bodyPart);
                OnlyTheWholeDrawing();
                Assert.AreSame(original, Renderer(AntLayer.Legs).sprite, "sin tara, el PNG tal cual");

                flaw.isFlaw = true;
                flaw.tint = Color.green;
                ant.GetComponent<Ant>().Genes.Add(flaw);
                visual.Refresh();
                OnlyTheWholeDrawing();
                var tinted = Renderer(AntLayer.Legs).sprite;
                Assert.AreNotSame(original, tinted, "teñida");
                Assert.AreEqual(original.rect.size, tinted.rect.size);
                Assert.AreEqual(original.pivot, tinted.pivot);
                Assert.AreEqual(-0.175f, visual.GroundOffset, 1e-5f);
            }
            finally
            {
                Object.DestroyImmediate(gene.bodyPart);
                Object.DestroyImmediate(gene);
                Object.DestroyImmediate(flaw);
                Object.DestroyImmediate(tex);
            }

            void OnlyTheWholeDrawing()
            {
                for (int i = 0; i < AntRig.LayerCount; i++)
                    Assert.AreEqual((AntLayer)i == AntLayer.Legs, Renderer((AntLayer)i).sprite != null, $"{(AntLayer)i}");
            }
        }

        private string Shown => Renderer(AntLayer.Legs).sprite.name;

        private void Move(float distance)
        {
            ant.transform.position += Vector3.right * distance;
            Call(visual, "Animate");
        }

        private SpriteRenderer Renderer(AntLayer layer) =>
            ant.transform.Find($"Visual/Layers/{layer}").GetComponent<SpriteRenderer>();

        private object Get(string field) => typeof(AntVisual).GetField(field, Private).GetValue(visual);
        private void Set(string field, object value) => typeof(AntVisual).GetField(field, Private).SetValue(visual, value);
        private static void Call(object target, string method) => target.GetType().GetMethod(method, Private).Invoke(target, null);
    }
}
