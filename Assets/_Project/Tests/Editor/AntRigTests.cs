using System.Reflection;
using System.Text.RegularExpressions;
using Myrmutation.Ants;
using Myrmutation.Ants.EditorTools;
using Myrmutation.Building;
using Myrmutation.Core;
using Myrmutation.Core.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Myrmutation.Tests
{
    /// <summary>
    /// EditMode. Obrera por capas con rig (AntVisual + AntRig): el montaje de cada fotograma es el del rig, el rig es el
    /// del json, mira hacia donde anda y los genes ponen su pieza solo si es del lienzo del rig (si no, tiñen su ranura).
    /// </summary>
    public class AntRigTests
    {
        private const string AntPrefab = "Assets/_Project/Prefabs/Ants/Ant.prefab";
        private const string RigPath = "Assets/_Project/Data/Ants/ObreraRig.asset";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        private GameObject ant;
        private AntVisual visual;
        private AntRig rig;

        [SetUp]
        public void SetUp()
        {
            rig = AssetDatabase.LoadAssetAtPath<AntRig>(RigPath);
            Assert.IsNotNull(rig, $"{RigPath} (menú Myrmutation → Hormiga → Crear rig desde JSON)");
            ant = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AntPrefab));
            visual = ant.GetComponent<AntVisual>();
            typeof(AntVisual).GetField("workerRig", Private).SetValue(visual, rig);
            Call("Awake");
            Call("Start");
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(ant);

        [Test]
        public void Rig_EsElDelJson()
        {
            Assert.AreEqual(new Vector2Int(50, 27), rig.canvas);
            Assert.IsTrue(rig.facesLeft, "mira a la izquierda");
            Assert.AreEqual(4, rig.FrameCount);
            CollectionAssert.AreEqual(new[]
            {
                AntLayer.LegsBack, AntLayer.Abdomen, AntLayer.Thorax2, AntLayer.Thorax, AntLayer.Head,
                AntLayer.Mandible, AntLayer.Antenna, AntLayer.Helmet, AntLayer.Legs,
            }, rig.drawOrder, "orden del json, con el casco detrás de las antenas");
            // Fotograma 4 del json: tórax 1 (0, -2) y abdomen (0, -1) con dy hacia abajo → suben 2 y 1 px.
            Assert.AreEqual(new Vector2Int(0, 2), rig.frames[3].Offset(AntLayer.Thorax));
            Assert.AreEqual(new Vector2Int(0, 1), rig.frames[3].Offset(AntLayer.Abdomen));
            Assert.AreEqual(new Vector2Int(0, -1), rig.frames[1].Offset(AntLayer.Head), "fotograma 2: la cabeza baja 1 px");
            for (int f = 0; f < 4; f++)
            {
                Assert.AreEqual($"obrera_patas_{f + 1}", rig.frames[f].legs.name);
                Assert.AreEqual($"obrera_patas_fondo_{f + 1}", rig.frames[f].legsBack.name);
                Assert.AreEqual(rig.frames[f].Offset(AntLayer.Head), rig.frames[f].Offset(AntLayer.Helmet), "el casco va con la cabeza");
            }
            foreach (var s in new[] { rig.abdomen, rig.thorax, rig.thorax2, rig.head, rig.mandible, rig.antenna, rig.helmet })
                Assert.IsTrue(rig.Fits(s), $"{s}: lienzo 50 × 27");
            Assert.AreEqual(AntLayer.Thorax2, AntRigImporter.LayerOf("obrera_torax_2"));
            Assert.AreEqual(AntLayer.LegsBack, AntRigImporter.LayerOf("obrera_patas_fondo_3"));
        }

        [Test]
        public void Montaje_CadaFotogramaCoincideConElRig()
        {
            var layers = ant.transform.Find("Visual/Layers");
            Assert.Less(layers.localScale.x, 0f, "el dibujo mira a la izquierda: se voltea para mirar a la derecha como Visual");
            for (int i = 0; i < rig.drawOrder.Length; i++)
                Assert.AreEqual(i, Renderer(rig.drawOrder[i]).sortingOrder, $"orden de dibujo de {rig.drawOrder[i]}");
            Assert.IsFalse(Renderer(AntLayer.Helmet).enabled, "el casco solo al excavar");
            Assert.AreEqual(rig.frames[0].legs.name, Renderer(AntLayer.Legs).sprite.name, "parada = fotograma 1");

            for (int f = 0; f < rig.FrameCount; f++)
            {
                ShowFrame(f, Vector2Int.zero, Vector2Int.zero);
                Assert.AreEqual(rig.frames[f].legs.name, Renderer(AntLayer.Legs).sprite.name, $"fotograma {f + 1}: patas");
                Assert.AreEqual(rig.frames[f].legsBack.name, Renderer(AntLayer.LegsBack).sprite.name, $"fotograma {f + 1}: patas de fondo");
                foreach (var layer in new[] { AntLayer.Abdomen, AntLayer.Thorax, AntLayer.Thorax2, AntLayer.Head, AntLayer.Mandible, AntLayer.Antenna, AntLayer.Helmet })
                {
                    var r = Renderer(layer);
                    Assert.AreEqual(rig.Single(layer).name, r.sprite.name, $"{layer}");
                    Assert.AreEqual((Vector2)rig.frames[f].Offset(layer), (Vector2)r.transform.localPosition * PixelArt.PPU, $"fotograma {f + 1}: {layer}");
                }
            }

            // Cabeceo de excavar sobre el fotograma 1: solo cabeza, mandíbula, antenas y casco.
            ShowFrame(0, Vector2Int.zero, new Vector2Int(1, -1));
            Assert.AreEqual(new Vector2(1, -1), (Vector2)Renderer(AntLayer.Head).transform.localPosition * PixelArt.PPU);
            Assert.AreEqual(Vector2.zero, (Vector2)Renderer(AntLayer.Thorax).transform.localPosition * PixelArt.PPU);
        }

        [Test]
        public void Medidas_SalenDelLienzo()
        {
            Assert.AreEqual(50f / 64f, visual.Width, 1e-5f);
            Assert.AreEqual(-0.175f, visual.GroundOffset, 1e-5f, "pies en la fila de abajo del lienzo en los 4 fotogramas");
            Assert.AreEqual(-0.175f + 27f / 64f, visual.Top, 1e-5f);
        }

        [Test]
        public void GenDeOtroTamano_CaeATinteDeSuRanura()
        {
            var tex = new Texture2D(32, 20);
            var gene = ScriptableObject.CreateInstance<GeneData>();
            try
            {
                gene.slot = BodySlot.Thorax;
                gene.bodyPart = Sprite.Create(tex, new Rect(0, 0, 32, 20), new Vector2(0.5f, 0f), PixelArt.PPU);
                gene.tint = new Color(0.55f, 0.6f, 0.66f);
                var before = Sprites();

                ant.GetComponent<Ant>().Genes.Add(gene);
                LogAssert.Expect(LogType.Warning, new Regex("no es del lienzo del rig"));
                visual.Refresh();
                var after = Sprites();

                foreach (var layer in new[] { AntLayer.Thorax, AntLayer.Thorax2 })
                {
                    Assert.AreEqual(rig.Single(layer).name, after[(int)layer].name, $"{layer}: no se pone la pieza de 32 × 20");
                    Assert.AreNotSame(before[(int)layer], after[(int)layer], $"{layer}: teñido");
                }
                foreach (var layer in new[] { AntLayer.Abdomen, AntLayer.Head, AntLayer.Mandible, AntLayer.Antenna })
                    Assert.AreSame(before[(int)layer], after[(int)layer], $"{layer}: fuera de la ranura, sin tinte");
            }
            finally
            {
                Object.DestroyImmediate(gene);
                Object.DestroyImmediate(tex);
            }
        }

        [Test]
        public void GenDelLienzo_SePoneConElDesplazamientoDeSuCapa()
        {
            var tex = new Texture2D(50, 27);
            var gene = ScriptableObject.CreateInstance<GeneData>();
            try
            {
                gene.slot = BodySlot.Head;
                gene.bodyPart = Sprite.Create(tex, new Rect(0, 0, 50, 27), new Vector2(0.5f, 0f), PixelArt.PPU);
                gene.bodyPart.name = "cabeza_de_gen";
                ant.GetComponent<Ant>().Genes.Add(gene);
                visual.Refresh();

                Assert.AreEqual("cabeza_de_gen", Renderer(AntLayer.Head).sprite.name);
                ShowFrame(3, Vector2Int.zero, Vector2Int.zero);
                Assert.AreEqual((Vector2)rig.frames[3].Offset(AntLayer.Head), (Vector2)Renderer(AntLayer.Head).transform.localPosition * PixelArt.PPU);
            }
            finally
            {
                Object.DestroyImmediate(gene);
                Object.DestroyImmediate(tex);
            }
        }

        // Casco: desde que reclama el bloque (antes de llegar), sin apagarse al encadenar otro, hasta soltarlo o interrumpirse.
        [Test]
        public void Casco_MientrasTieneBloqueReservado()
        {
            var navigator = Navigation.Current;
            var digging = Digging.Current;
            var brain = ant.GetComponent<AntBrain>();
            var helmet = Renderer(AntLayer.Helmet);
            var first = new DigJob(Vector2Int.zero, new Vector3(5f, 0f, 0f), true, 1f);
            var second = new DigJob(Vector2Int.one, new Vector3(6f, 0f, 0f), true, 1f);
            try
            {
                Navigation.Current = null;   // sin navegador: MoveTo va en línea recta
                Digging.Current = new FakeDigJobs(first, second, new DigJob(Vector2Int.right, Vector3.zero, true, 1f));
                foreach (var c in new Component[] { ant.GetComponent<AntActuator>(), ant.GetComponent<AntSensor>(), brain }) CallOn(c, "Awake");
                Call("OnEnable");   // se suscribe a StateChanged

                BrainCall("ChangeGoal", BrainGoal.Dig);
                Assert.IsFalse(helmet.enabled, "Dig sin bloque todavía");
                Assert.IsTrue((bool)BrainCall("ClaimDigJob"), "reclama el primer bloque");
                Assert.IsTrue(helmet.enabled, "al reclamar el bloque");
                BrainCall("TickDig");
                Assert.AreEqual(AntAction.Moving, ant.GetComponent<AntActuator>().Current, "va hacia el bloque");
                Assert.IsTrue(helmet.enabled, "yendo hacia el bloque, antes de llegar");

                first.Work(ant.GetComponent<Ant>(), 100f, 1f);   // terminado: UpdateDig lo suelta y coge el siguiente
                BrainCall("UpdateDig");
                Assert.IsTrue(second.HasWorker(ant.GetComponent<Ant>()), "encadena el segundo bloque");
                Assert.IsTrue(helmet.enabled, "sigue con casco al encadenar");

                BrainCall("ReleaseDigJob");
                Assert.IsFalse(helmet.enabled, "al soltar el bloque");

                Assert.IsTrue((bool)BrainCall("ClaimDigJob"));
                Assert.IsTrue(helmet.enabled);
                BrainCall("ChangeGoal", BrainGoal.Eat);   // hambre: deja el bloque
                Assert.IsFalse(helmet.enabled, "al interrumpirse para comer");
            }
            finally
            {
                Call("OnDisable");
                Navigation.Current = navigator;
                Digging.Current = digging;
            }

            object BrainCall(string method, params object[] args) =>
                typeof(AntBrain).GetMethod(method, Private).Invoke(brain, args.Length == 0 ? null : args);
        }

        private sealed class FakeDigJobs : IDigJobs
        {
            private readonly System.Collections.Generic.Queue<DigJob> jobs;
            public FakeDigJobs(params DigJob[] jobs) => this.jobs = new System.Collections.Generic.Queue<DigJob>(jobs);
            public bool HasWork => jobs.Count > 0;
            public bool TryClaim(Ant ant, out DigJob job)
            {
                job = jobs.Count > 0 ? jobs.Dequeue() : null;
                return job != null && job.Claim(ant);
            }
        }

        private SpriteRenderer Renderer(AntLayer layer) =>
            ant.transform.Find($"Visual/Layers/{layer}").GetComponent<SpriteRenderer>();

        private Sprite[] Sprites()
        {
            var s = new Sprite[AntRig.LayerCount];
            for (int i = 0; i < s.Length; i++) s[i] = Renderer((AntLayer)i).sprite;
            return s;
        }

        private void ShowFrame(int frame, Vector2Int body, Vector2Int head) =>
            typeof(AntVisual).GetMethod("ShowFrame", Private).Invoke(visual, new object[] { frame, body, head });

        private void Call(string method) => CallOn(visual, method);

        private static void CallOn(object target, string method) => target.GetType().GetMethod(method, Private).Invoke(target, null);
    }
}
