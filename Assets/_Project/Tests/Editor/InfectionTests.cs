using System.Reflection;
using Myrmutation.Ants;
using Myrmutation.Core;
using Myrmutation.Infection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Myrmutation.Tests
{
    /// <summary>D14 · Probabilidad de contagio del Ophiocordyceps y tallo del parásito en la cabeza (EditMode).</summary>
    public class InfectionTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string AntPrefab = "Assets/_Project/Prefabs/Ants/Ant.prefab";
        private const string ObreraRig = "Assets/_Project/Data/Ants/ObreraRig.asset";
        private const float Px = 1f / PixelArt.PPU;

        private GameObject antGo, eventGo;

        [TearDown]
        public void TearDown()
        {
            if (antGo != null) Object.DestroyImmediate(antGo);
            if (eventGo != null) Object.DestroyImmediate(eventGo);
            FungusOverlay.OffsetPx = Vector2Int.zero;
        }

        [Test]
        public void Contagio_SinGen_Es20PorCiento()
        {
            var s = new AntInfection.Settings();
            Assert.AreEqual(0.2f, AntInfection.ChanceFor(false, s), 1e-5f);
        }

        [Test]
        public void Contagio_ConHigienista_Baja70PorCiento()
        {
            var s = new AntInfection.Settings();
            Assert.AreEqual(0.06f, AntInfection.ChanceFor(true, s), 1e-5f);
        }

        [Test]
        public void ValoresPorDefecto_SonLosDeLaTarjeta()
        {
            var s = new AntInfection.Settings();
            Assert.AreEqual(10f, s.contagionInterval);
            Assert.AreEqual(60f, s.lethalSeconds);
        }

        // ================= TALLO =================

        [TestCase(true)]
        [TestCase(false)]
        public void Tallo_LaManchaSigueAlOjoEnCadaFotograma_ALosDosLados_YPorEncimaDeLaCabeza(bool facingRight)
        {
            var visual = NewWorker();
            var vis = antGo.transform.Find("Visual");
            var s = vis.localScale;
            vis.localScale = new Vector3(facingRight ? Mathf.Abs(s.x) : -Mathf.Abs(s.x), s.y, s.z);   // como AntActuator.SetFacing

            var head = visual.HeadLayer;
            Assert.AreEqual("obrera_cabeza_media", head.sprite.name);
            var stalk = FungusOverlay.Attach(antGo.GetComponent<Ant>());
            Assert.IsNotNull(stalk);
            var sr = stalk.GetComponent<SpriteRenderer>();
            Assert.AreSame(FungusOverlay.Default, sr.sprite, "sin overlaySprite, el de Resources");
            Assert.IsFalse(sr.flipX, "el espejo lo dan Layers y Visual, a la posición y al dibujo");

            // Centro del ojo de la Media (12, 13 px desde arriba a la izquierda del lienzo de 50 × 27) en el espacio de la capa.
            var eyeLocal = new Vector3((12f - 25f) * Px, (27f - 13f) * Px, 0f);
            var layers = antGo.transform.Find("Visual/Layers");
            Vector3 lastHead = head.transform.position;
            int moved = 0;
            var poses = new[] { (0, Vector2Int.zero), (1, Vector2Int.zero), (2, Vector2Int.zero), (3, Vector2Int.zero),
                                (0, new Vector2Int(0, -1)), (2, new Vector2Int(1, -1)) };   // los 4 fotogramas y el cabeceo
            foreach (var (frame, nod) in poses)
            {
                typeof(AntVisual).GetMethod("ShowFrame", Private).Invoke(visual, new object[] { frame, Vector2Int.zero, nod });
                if ((head.transform.position - lastHead).sqrMagnitude > 1e-8f) moved++;
                lastHead = head.transform.position;

                Vector3 eye = head.transform.TransformPoint(eyeLocal);
                Vector3 blob = head.transform.TransformPoint(eyeLocal + new Vector3(0f, -4f * Px, 0f));
                string what = $"fotograma {frame}, cabeceo {nod}, mirando a la {(facingRight ? "derecha" : "izquierda")}";
                Assert.AreEqual(blob.x, stalk.transform.position.x, 1e-4f, $"{what}: mancha centrada en el ojo");
                Assert.AreEqual(blob.y, stalk.transform.position.y, 1e-4f, $"{what}: base de la mancha 4 px bajo el centro del ojo");

                // Los tallos van hacia atrás (hacia el tórax), sea cual sea el lado.
                float back = Mathf.Sign(layers.position.x - eye.x);
                Assert.AreEqual(back, Mathf.Sign(sr.bounds.center.x - eye.x), $"{what}: tallos hacia atrás");
                Assert.AreEqual(facingRight, eye.x > antGo.transform.position.x, $"{what}: la cabeza va delante");
            }
            Assert.GreaterOrEqual(moved, 3, "la cabeza se ha movido entre fotogramas: si no, el test no prueba nada");

            // Por encima de la cabeza, la mandíbula, las antenas y el casco de excavar (la mancha tapa el ojo).
            foreach (var layer in new[] { AntLayer.Head, AntLayer.Mandible, AntLayer.Antenna, AntLayer.Helmet })
            {
                var r = layers.Find(layer.ToString()).GetComponent<SpriteRenderer>();
                Assert.AreEqual(r.sortingLayerID, sr.sortingLayerID, layer.ToString());
                Assert.Greater(sr.sortingOrder, r.sortingOrder, $"por encima de {layer}");
            }
        }

        [Test]
        public void Tallo_CadaCabezaConSuOjo_YSinTablaElDeLaMedia()
        {
            var media = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/Pixel/Ant/Obrera/obrera_cabeza_media.png");
            var tapon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/Pixel/Ant/Genes/gen_cabeza_tapon.png");
            Assert.IsNotNull(tapon, "cabeza del gen Cabeza-tapón");
            Assert.AreEqual(new Vector2Int(12, 13), FungusOverlay.EyeOf(media));
            Assert.AreEqual(new Vector2Int(12, 13), FungusOverlay.EyeOf(tapon), "el ojo de la cabeza tapón cae donde el de la Media");
            Assert.AreEqual(FungusOverlay.EyeOf(media), FungusOverlay.EyeOf(null), "sin cabeza, el de la Media");
        }

        [Test]
        public void Offset_MueveLosTallosYaPuestosYLosNuevos()
        {
            NewWorker();
            var ant = antGo.GetComponent<Ant>();
            var first = FungusOverlay.Attach(ant).transform;
            Vector3 before = first.localPosition;

            FungusOverlay.OffsetPx = new Vector2Int(2, -3);
            Assert.AreEqual(before + new Vector3(-2f, -3f, 0f) * Px, first.localPosition, "x hacia delante: en el lienzo, que mira a la izquierda, es −x");
            var second = FungusOverlay.Attach(ant).transform;
            Assert.AreEqual(first.localPosition, second.localPosition, "el nuevo sale ya con el offset");

            Object.DestroyImmediate(second.gameObject);   // curada: no debe romper el siguiente cambio
            FungusOverlay.OffsetPx = Vector2Int.zero;
            Assert.AreEqual(before, first.localPosition);
        }

        [Test]
        public void Offset_AlCambiarloEnElInspector_LlegaAlTallo()
        {
            eventGo = new GameObject("InfectionEvent (test)");
            var ev = eventGo.AddComponent<InfectionEvent>();
            typeof(InfectionEvent).GetField("overlayOffsetPx", Private).SetValue(ev, new Vector2Int(1, 4));
            typeof(InfectionEvent).GetMethod("OnValidate", Private).Invoke(ev, null);
            Assert.AreEqual(new Vector2Int(1, 4), FungusOverlay.OffsetPx);
        }

        [Test]
        public void Tallo_SinCapas_NoSePone()
        {
            antGo = new GameObject("Hormiga sin AntVisual (test)");
            Assert.IsNull(FungusOverlay.Attach(antGo.AddComponent<Ant>()));
        }

        // Obrera Media del prefab con su rig, con las capas construidas (fuera de Play no hay Awake ni Start).
        private AntVisual NewWorker()
        {
            antGo = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AntPrefab));
            var visual = antGo.GetComponent<AntVisual>();
            typeof(AntVisual).GetField("workerRig", Private).SetValue(visual, AssetDatabase.LoadAssetAtPath<AntRig>(ObreraRig));
            foreach (var m in new[] { "Awake", "Start", "LateUpdate" })
                typeof(AntVisual).GetMethod(m, Private | BindingFlags.Public).Invoke(visual, null);
            Assert.IsNotNull(visual.Rig, "la obrera usa ObreraRig");
            return visual;
        }
    }
}
