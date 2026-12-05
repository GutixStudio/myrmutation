using System.Collections.Generic;
using Myrmutation.Ants;
using Myrmutation.Combat;
using Myrmutation.Core;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Myrmutation.Tests
{
    /// <summary>
    /// B11 · EditMode (Window → General → Test Runner). Fuera de Play no hay Awake ni Update:
    /// el forcejeo se avanza a mano con Brawl.Tick y las heridas con AntInjury.Tick.
    /// </summary>
    public class CombatTests
    {
        private const float Dt = 0.1f;
        private readonly List<GameObject> created = new List<GameObject>();

        [SetUp]
        public void SetUp() => Brawl.Clear();

        [TearDown]
        public void TearDown()
        {
            Brawl.Clear();
            foreach (var go in created) if (go != null) Object.DestroyImmediate(go);
            created.Clear();
        }

        // ---------- Forcejeo ----------

        [Test]
        public void Forcejeo_DosContraUno_Termina()
        {
            var a1 = Fighter("Obrera 1", CombatSide.Colony, 6f, 1f);
            var a2 = Fighter("Obrera 2", CombatSide.Colony, 6f, 1f);
            var spider = Fighter("Araña", CombatSide.Invader, 10f, 1f);

            Brawl.Engage(a1, spider);
            Brawl.Engage(a2, spider);
            Brawl.Engage(spider, a1);

            float t = 0f;
            while (Brawl.Count > 0 && t < 60f) { Brawl.Tick(Dt); t += Dt; }

            Assert.AreEqual(0, Brawl.Count, "El forcejeo no ha terminado");
            Assert.IsTrue(spider.Health.IsDead, "La araña debería haber muerto (recibe 2 por segundo)");
            Assert.IsFalse(a1.Health.IsDead, "La obrera atacada debería seguir viva (6 de vida, recibe 1 por segundo)");
            Assert.Less(t, 10f);
        }

        [Test]
        public void Forcejeo_SoloGolpeaAlAlcance()
        {
            var a = Fighter("Obrera", CombatSide.Colony, 6f, 1f);
            var b = Fighter("Araña", CombatSide.Invader, 10f, 1f);
            b.transform.position = new Vector3(Brawl.Reach * 3f, 0f, 0f);

            Brawl.Engage(a, b);
            for (int i = 0; i < 30; i++) Brawl.Tick(Dt);
            Assert.AreEqual(10f, b.Health.Current, 1e-4f, "Lejos no debería hacer daño");

            b.transform.position = Vector3.zero;
            Brawl.Tick(Dt);
            Assert.AreEqual(9f, b.Health.Current, 1e-4f, "Al tocarse, golpe en el acto");
        }

        [Test]
        public void DamageTakenMultMedio_DuraElDoble()
        {
            int normal = HitsToKill(1f);
            int armored = HitsToKill(0.5f);
            Assert.AreEqual(10, normal);
            Assert.AreEqual(normal * 2, armored);
        }

        [Test]
        public void FirstHitMult_SoloElPrimerGolpe()
        {
            var a = Fighter("Ácida", CombatSide.Colony, 6f, 1f);
            a.firstHitMult = 3f;
            var b = Fighter("Araña", CombatSide.Invader, 20f, 1f);

            Brawl.Engage(a, b);
            Brawl.Tick(Dt);
            Assert.AreEqual(17f, b.Health.Current, 1e-4f, "Primer golpe x3");
            for (int i = 0; i < 11; i++) Brawl.Tick(Dt);   // algo más de 1 s: un golpe normal
            Assert.AreEqual(16f, b.Health.Current, 1e-4f, "Los siguientes, normales");
        }

        // ---------- Heridas ----------

        [Test]
        public void Herida_SeCuraDescansando()
        {
            var go = New("Obrera herida");
            var health = go.AddComponent<Health>();
            health.Configure(10f);
            var needs = go.AddComponent<FakeNeeds>();
            var injury = go.AddComponent<AntInjury>();

            health.TakeDamage(6f, null);   // 4/10: herida
            injury.Tick(Dt);
            Assert.IsTrue(injury.IsWounded);
            Assert.IsTrue(injury.NeedsRecovery, "Herida fuera de combate: tiene que descansar");

            for (int i = 0; i < 50; i++) injury.Tick(Dt);   // 5 s sin descansar
            Assert.AreEqual(4f, health.Current, 1e-4f, "Sin descansar no se cura");

            needs.resting = true;
            for (int i = 0; i < 300 && health.Current < health.Max; i++) injury.Tick(Dt);
            Assert.AreEqual(health.Max, health.Current, 1e-3f, "Descansando se cura del todo");
            Assert.IsFalse(injury.NeedsRecovery);
            Assert.IsFalse(injury.IsWounded);
        }

        // ---------- Auxiliares ----------

        private int HitsToKill(float takenMult)
        {
            Brawl.Clear();
            var a = Fighter("Atacante", CombatSide.Colony, 6f, 1f);
            var b = Fighter("Víctima", CombatSide.Invader, 10f, 1f);
            b.Health.Configure(10f, takenMult);

            int hits = 0;
            System.Action<ICombatant, ICombatant, float> count = (x, y, d) => hits++;
            Brawl.Hit += count;
            Brawl.Engage(a, b);
            for (int i = 0; i < 1000 && !b.Health.IsDead; i++) Brawl.Tick(Dt);
            Brawl.Hit -= count;
            return hits;
        }

        private FakeCombatant Fighter(string name, CombatSide side, float maxHealth, float strength)
        {
            var go = New(name);
            go.AddComponent<Health>().Configure(maxHealth);
            var c = go.AddComponent<FakeCombatant>();
            c.side = side;
            c.strength = strength;
            return c;
        }

        private GameObject New(string name)
        {
            var go = new GameObject(name + " (test)");
            created.Add(go);
            return go;
        }

        private class FakeCombatant : MonoBehaviour, ICombatant
        {
            public CombatSide side;
            public float strength = 1f;
            public float firstHitMult = 1f;

            public float Strength => strength;
            public float FirstHitMult => firstHitMult;
            public Health Health => GetComponent<Health>();
            public bool IsAlive => Health != null && !Health.IsDead;
            public CombatSide Side => side;
        }

        private class FakeNeeds : MonoBehaviour, IAntNeeds
        {
            public bool resting;
            public float Hunger01 => 0f;
            public float Energy01 => 1f;
            public bool IsHungry => false;
            public bool IsTired => false;
            public bool IsRested => true;
            public bool IsExhausted => false;
            public bool CanWork => true;
            public bool IsResting => resting;
        }
    }
}
