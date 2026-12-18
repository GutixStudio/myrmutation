using System.Collections.Generic;
using System.Reflection;
using Myrmutation.Combat;
using Myrmutation.Core;
using Myrmutation.Core.Data;
using Myrmutation.Genetics;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Myrmutation.Tests
{
    /// <summary>
    /// D15 · Tope de la Glándula ácida: 1 hormiga por cada 15 de la colonia (sin contar a la reina), siempre al menos 1.
    /// EditMode (Window → General → Test Runner). Fuera de Play no hay OnEnable: se llama a mano para que la hormiga
    /// entre en Ant.All.
    /// </summary>
    public class AcidQuotaTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly List<GameObject> created = new List<GameObject>();
        private readonly List<Ant> ants = new List<Ant>();
        private readonly List<ScriptableObject> assets = new List<ScriptableObject>();
        private GeneData acid;

        [SetUp]
        public void SetUp()
        {
            Ant.All.Clear();
            acid = Gene(AcidGland.Tag);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var a in ants) if (a != null) Call(a, "OnDisable");
            ants.Clear();
            foreach (var go in created) if (go != null) Object.DestroyImmediate(go);
            created.Clear();
            foreach (var a in assets) if (a != null) Object.DestroyImmediate(a);
            assets.Clear();
            Ant.All.Clear();
        }

        [Test]
        public void Permitidas_UnaPorCadaQuince_SiempreAlMenosUna()
        {
            Assert.AreEqual(1, AcidQuota.Allowed(0));
            Assert.AreEqual(1, AcidQuota.Allowed(1));
            Assert.AreEqual(1, AcidQuota.Allowed(15));
            Assert.AreEqual(2, AcidQuota.Allowed(16));
            Assert.AreEqual(2, AcidQuota.Allowed(30));
            Assert.AreEqual(3, AcidQuota.Allowed(31));
            Assert.AreEqual(3, AcidQuota.Allowed(45));
            Assert.AreEqual(4, AcidQuota.Allowed(46));
        }

        [Test]
        public void ConQuinceOMenos_SoloEntraEnUna()
        {
            NewAnt(queen: true);
            var workers = NewAnts(15);

            Assert.IsTrue(AddGene(workers[0], acid));
            Assert.IsFalse(AddGene(workers[1], acid), "la segunda no: el gen no entra");
            Assert.IsFalse(workers[1].Genes.Contains(acid));
            Assert.AreEqual(1, AcidQuota.AcidCount());
        }

        [Test]
        public void ConDieciseis_CabenDos_YConTreintaYUno_Tres()
        {
            NewAnt(queen: true);
            var workers = NewAnts(16);
            Assert.IsTrue(AddGene(workers[0], acid));
            Assert.IsTrue(AddGene(workers[1], acid));
            Assert.IsFalse(AddGene(workers[2], acid));

            workers.AddRange(NewAnts(15));   // 31 hormigas
            Assert.IsTrue(AddGene(workers[2], acid), "la tercera, al llegar a 31");
            Assert.IsFalse(AddGene(workers[3], acid));
            Assert.AreEqual(3, AcidQuota.AcidCount());
        }

        [Test]
        public void LaReina_NoCuentaParaElTotal()
        {
            NewAnt(queen: true);
            var workers = NewAnts(15);   // 16 con la reina, pero solo 15 sin ella
            Assert.AreEqual(15, AcidQuota.Workers());
            Assert.IsTrue(AddGene(workers[0], acid));
            Assert.IsFalse(AddGene(workers[1], acid), "15 sin reina: solo 1");
        }

        [Test]
        public void LaReina_NoEstaLimitadaNiCuentaComoAcida()
        {
            var queen = NewAnt(queen: true);
            var workers = NewAnts(3);
            Assert.IsTrue(AddGene(queen, acid));
            Assert.AreEqual(0, AcidQuota.AcidCount(), "no cuenta");
            Assert.IsTrue(AddGene(workers[0], acid), "y no ocupa el sitio de una obrera");
        }

        [Test]
        public void SiMuereLaPortadora_OtraPuedeRecibirla()
        {
            var workers = NewAnts(5);
            Assert.IsTrue(AddGene(workers[0], acid));
            Assert.IsFalse(AddGene(workers[1], acid));

            typeof(Ant).GetProperty("IsAlive").SetValue(workers[0], false);

            Assert.IsTrue(AddGene(workers[1], acid), "la muerta ya no cuenta");
        }

        [Test]
        public void SinEstarEnLaLista_CuentaIgual_YOtrosGenesNoSeLimitan()
        {
            var newborn = NewAnt(queen: false, enabled: false);   // recién nacida: aún sin OnEnable
            Assert.IsTrue(AddGene(newborn, acid), "la primera siempre cabe");

            var other = Gene("Coraza");
            var workers = NewAnts(3);
            foreach (var w in workers) Assert.IsTrue(AddGene(w, other), "el tope es solo del ácido");
        }

        [Test]
        public void LaQueYaLaTiene_NoVuelveAEntrar_PeroLaConserva()
        {
            var workers = NewAnts(3);
            Assert.IsTrue(AddGene(workers[0], acid));
            Assert.IsFalse(AddGene(workers[0], acid), "ya la tenía");
            Assert.IsTrue(workers[0].Genes.Contains(acid));
        }

        // ================= AYUDAS =================

        private static bool AddGene(Ant ant, GeneData gene) => ant.GetComponent<AntGenome>().AddGene(gene);

        private List<Ant> NewAnts(int n)
        {
            var list = new List<Ant>();
            for (int i = 0; i < n; i++) list.Add(NewAnt(queen: false));
            return list;
        }

        private Ant NewAnt(bool queen, bool enabled = true)
        {
            var go = new GameObject(queen ? "Reina (test)" : "Obrera (test)");
            created.Add(go);
            var ant = go.AddComponent<Ant>();
            typeof(Ant).GetField("isQueen", Private).SetValue(ant, queen);
            go.AddComponent<AntGenome>();
            if (enabled) Call(ant, "OnEnable");
            ants.Add(ant);
            return ant;
        }

        private GeneData Gene(string tag)
        {
            var g = ScriptableObject.CreateInstance<GeneData>();
            g.behaviorTag = tag;
            g.id = tag;
            assets.Add(g);
            return g;
        }

        private static object Call(object target, string method) =>
            target.GetType().GetMethod(method, Private | BindingFlags.Public).Invoke(target, null);
    }
}
