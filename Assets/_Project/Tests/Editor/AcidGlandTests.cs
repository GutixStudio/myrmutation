using System.Collections.Generic;
using System.Reflection;
using Myrmutation.Ants;
using Myrmutation.Building;
using Myrmutation.Combat;
using Myrmutation.Core;
using Myrmutation.Core.Data;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Myrmutation.Tests
{
    /// <summary>
    /// C14 · Glándula ácida. EditMode (Window → General → Test Runner). Fuera de Play no hay Awake ni Update: la recarga y el
    /// vuelo de la gota se avanzan a mano (AcidGland.Tick, AcidProjectile.Step).
    /// </summary>
    public class AcidGlandTests
    {
        private const float Cell = 0.25f;
        private readonly List<GameObject> created = new List<GameObject>();
        private readonly List<ICombatant> registered = new List<ICombatant>();
        private GameObject gridGo;

        [SetUp]
        public void SetUp() => Brawl.Clear();

        [TearDown]
        public void TearDown()
        {
            Brawl.Clear();
            foreach (var c in registered) Combatants.Unregister(c);
            registered.Clear();
            foreach (var go in created) if (go != null) Object.DestroyImmediate(go);
            created.Clear();
            if (gridGo != null)
            {
                Object.DestroyImmediate(gridGo);
                gridGo = null;
                typeof(NestGrid).GetProperty("Instance").SetValue(null, null);
            }
        }

        // ---------- Línea de visión (rejilla a mano) ----------

        [Test]
        public void Linea_TodoAbierto_EstaLibre()
        {
            bool blocked = AcidSight.FirstBlocked(new Vector3(0.1f, 0.1f), new Vector3(1.4f, 0.6f), Vector3.zero, Cell, c => true, out float t, out _);
            Assert.IsFalse(blocked);
            Assert.AreEqual(1f, t, 1e-5f);
        }

        [Test]
        public void Linea_UnaCasillaCerradaEnMedio_LaCorta()
        {
            // Pared en la columna 3 (x entre 0,75 y 1,0).
            bool blocked = AcidSight.FirstBlocked(new Vector3(0.1f, 0.1f), new Vector3(1.6f, 0.1f), Vector3.zero, Cell, c => c.x != 3, out float t, out Vector3 hit);
            Assert.IsTrue(blocked);
            Assert.AreEqual(0.75f, hit.x, 0.01f, "choca en el borde izquierdo de la pared");
            Assert.AreEqual((0.75f - 0.1f) / 1.5f, t, 0.01f);
        }

        [Test]
        public void Linea_EnDiagonal_NoSeSaltaUnaCasillaCerrada()
        {
            // Todo abierto salvo la casilla (2,2): la diagonal exacta de (0,0) a (4,4) pasa por ella.
            bool blocked = AcidSight.FirstBlocked(new Vector3(0.125f, 0.125f), new Vector3(0.875f, 0.875f), Vector3.zero, Cell, c => c != new Vector2Int(2, 2), out _, out _);
            Assert.IsTrue(blocked);
        }

        [Test]
        public void Linea_HaciaLaIzquierdaYAbajo_Tambien()
        {
            bool blocked = AcidSight.FirstBlocked(new Vector3(1.6f, 1.2f), new Vector3(0.1f, 0.2f), Vector3.zero, Cell, c => c.y != 2, out _, out Vector3 hit);
            Assert.IsTrue(blocked, "la fila 2 (y entre 0,5 y 0,75) está cerrada");
            Assert.GreaterOrEqual(hit.y, 0.74f);
        }

        [Test]
        public void Linea_EmpezarDentroDeLaTierra_ChocaEnElActo()
        {
            bool blocked = AcidSight.FirstBlocked(new Vector3(0.1f, 0.1f), new Vector3(1f, 0.1f), Vector3.zero, Cell, c => false, out float t, out _);
            Assert.IsTrue(blocked);
            Assert.AreEqual(0f, t, 1e-5f);
        }

        [Test]
        public void Linea_SobreElNestGrid_PasaPorElTunelYNoPorLaTierra()
        {
            var grid = NewGrid();
            for (int x = 10; x <= 14; x++) grid.Set(new Vector2Int(x, 60), CellType.Dug);

            Vector3 a = grid.CellToWorld(new Vector2Int(10, 60));
            Assert.IsTrue(AcidSight.IsClear(a, grid.CellToWorld(new Vector2Int(14, 60))), "por dentro del túnel");
            Assert.IsFalse(AcidSight.IsClear(a, grid.CellToWorld(new Vector2Int(17, 60))), "más allá del final del túnel hay tierra");
            Assert.IsFalse(AcidSight.IsClear(a, grid.CellToWorld(new Vector2Int(12, 62))), "en diagonal hacia arriba se sale a la tierra");
        }

        // ---------- Reglas del disparo ----------

        [Test]
        public void Reglas_SoloDisparaSiTodoCuadra()
        {
            const float min = 0.5f, max = 1.5f;
            Assert.AreEqual(AcidGland.Check.Ok, AcidGland.Evaluate(true, 0f, 1f, min, max, true));
            Assert.AreEqual(AcidGland.Check.NoGene, AcidGland.Evaluate(false, 0f, 1f, min, max, true));
            Assert.AreEqual(AcidGland.Check.Recharging, AcidGland.Evaluate(true, 2f, 1f, min, max, true));
            Assert.AreEqual(AcidGland.Check.TooClose, AcidGland.Evaluate(true, 0f, 0.3f, min, max, true));
            Assert.AreEqual(AcidGland.Check.TooFar, AcidGland.Evaluate(true, 0f, 1.6f, min, max, true));
            Assert.AreEqual(AcidGland.Check.NoLineOfSight, AcidGland.Evaluate(true, 0f, 1f, min, max, false));
        }

        [Test]
        public void Reglas_LosLimitesDelRangoCuentanComoDentro()
        {
            Assert.AreEqual(AcidGland.Check.Ok, AcidGland.Evaluate(true, 0f, 0.5f, 0.5f, 1.5f, true));
            Assert.AreEqual(AcidGland.Check.Ok, AcidGland.Evaluate(true, 0f, 1.5f, 0.5f, 1.5f, true));
        }

        // ---------- Puntería ----------

        [Test]
        public void Punteria_RivalQuieto_ApuntaAlRival()
        {
            Vector3 aim = AcidGland.PredictAim(Vector3.zero, new Vector3(1f, 0.4f), Vector3.zero, 5f);
            Assert.AreEqual(1f, aim.x, 1e-4f);
            Assert.AreEqual(0.4f, aim.y, 1e-4f);
        }

        [Test]
        public void Punteria_RivalQueSeMueve_ApuntaDondeVaAEstar()
        {
            Vector3 shooter = Vector3.zero, target = new Vector3(1.2f, 0f), vel = new Vector3(0f, 1.5f);
            Vector3 aim = AcidGland.PredictAim(shooter, target, vel, 5f);
            Assert.Greater(aim.y, 0.1f, "apunta por delante de la araña");

            // La gota tarda |aim|/5 s en llegar; en ese tiempo la araña tiene que estar en 'aim'.
            float t = (aim - shooter).magnitude / 5f;
            Vector3 spiderThen = target + vel * t;
            Assert.AreEqual(0f, (spiderThen - aim).magnitude, 0.01f);
        }

        [Test]
        public void Punteria_RivalMasRapidoQueLaGota_ApuntaDirecto()
        {
            // Se aleja a 8 u/s y la gota va a 5: no la alcanza nunca; no debe dar un punto absurdo.
            Vector3 aim = AcidGland.PredictAim(Vector3.zero, new Vector3(1f, 0f), new Vector3(8f, 0f), 5f);
            Assert.AreEqual(1f, aim.x, 1e-4f);
        }

        // ---------- La gota ----------

        [Test]
        public void Gota_DaAlEnemigoYHaceElDanoIndicado()
        {
            var shooter = Fighter("Obrera", CombatSide.Colony, 6f, new Vector3(0f, 0f));
            var spider = Fighter("Araña", CombatSide.Invader, 20f, new Vector3(1f, 0f));
            var p = AcidProjectile.Launch(shooter.transform.position, Vector3.right, 5f, 6f, 0.15f, 2f, shooter.gameObject, CombatSide.Colony);
            created.Add(p.gameObject);

            Run(p);

            Assert.AreEqual(AcidProjectile.Result.HitEnemy, p.Outcome);
            Assert.AreEqual(14f, spider.Health.Current, 1e-3f, "20 - 6");
        }

        [Test]
        public void Gota_QueNoPasaCercaDelRival_Falla()
        {
            var shooter = Fighter("Obrera", CombatSide.Colony, 6f, Vector3.zero);
            var spider = Fighter("Araña", CombatSide.Invader, 20f, new Vector3(1f, 0.5f));
            var p = AcidProjectile.Launch(Vector3.zero, Vector3.right, 5f, 6f, 0.15f, 2f, shooter.gameObject, CombatSide.Colony);
            created.Add(p.gameObject);

            Run(p);

            Assert.AreEqual(AcidProjectile.Result.Expired, p.Outcome);
            Assert.AreEqual(20f, spider.Health.Current, 1e-4f);
        }

        [Test]
        public void Gota_NoAtraviesaAlPrimerEnemigoNiGolpeaALosSuyos()
        {
            var ally = Fighter("Obrera amiga", CombatSide.Colony, 6f, new Vector3(0.5f, 0f));
            var first = Fighter("Araña 1", CombatSide.Invader, 20f, new Vector3(1f, 0f));
            var second = Fighter("Araña 2", CombatSide.Invader, 20f, new Vector3(1.4f, 0f));
            var p = AcidProjectile.Launch(Vector3.zero, Vector3.right, 5f, 6f, 0.15f, 2f, null, CombatSide.Colony);
            created.Add(p.gameObject);

            Run(p);

            Assert.AreEqual(14f, first.Health.Current, 1e-3f);
            Assert.AreEqual(20f, second.Health.Current, 1e-4f, "la gota se acaba en la primera");
            Assert.AreEqual(6f, ally.Health.Current, 1e-4f, "no daña a su propio bando");
        }

        [Test]
        public void Gota_PasaCercaDeUnEnemigoMuerto_NoHaceNada()
        {
            var spider = Fighter("Araña", CombatSide.Invader, 20f, new Vector3(1f, 0f));
            spider.Health.TakeDamage(100f, null);
            Assert.IsTrue(spider.Health.IsDead);
            var p = AcidProjectile.Launch(Vector3.zero, Vector3.right, 5f, 6f, 0.15f, 2f, null, CombatSide.Colony);
            created.Add(p.gameObject);

            Run(p);

            Assert.AreEqual(AcidProjectile.Result.Expired, p.Outcome);
        }

        [Test]
        public void Gota_ChocaConLaTierraYDesaparece()
        {
            var grid = NewGrid();
            for (int x = 10; x <= 14; x++) grid.Set(new Vector2Int(x, 60), CellType.Dug);   // túnel; la casilla 15 es tierra
            Vector3 start = grid.CellToWorld(new Vector2Int(10, 60));
            var spider = Fighter("Araña", CombatSide.Invader, 20f, grid.CellToWorld(new Vector2Int(18, 60)));   // detrás de la tierra
            var p = AcidProjectile.Launch(start, Vector3.right, 5f, 6f, 0.15f, 3f, null, CombatSide.Colony);
            created.Add(p.gameObject);

            Run(p);

            Assert.AreEqual(AcidProjectile.Result.HitGround, p.Outcome);
            float wallX = grid.CellToWorld(new Vector2Int(15, 60)).x - Cell * 0.5f;
            Assert.AreEqual(wallX, p.transform.position.x, 0.02f, "se queda en el borde de la tierra");
            Assert.AreEqual(20f, spider.Health.Current, 1e-4f, "la tierra la ha parado antes de llegar");
        }

        [Test]
        public void Gota_RespetaLaVelocidad()
        {
            var p = AcidProjectile.Launch(Vector3.zero, Vector3.right, 5f, 6f, 0.15f, 3f, null, CombatSide.Colony);
            created.Add(p.gameObject);
            p.Step(0.2f);
            Assert.AreEqual(1f, p.transform.position.x, 1e-4f, "5 u/s durante 0,2 s");
            Assert.IsTrue(p.IsFlying);
        }

        [Test]
        public void Gota_PausaYAceleracion_NoCambianElResultado()
        {
            // En pausa Time.deltaTime es 0: Step(0) no la mueve. Con ×3 los pasos son más largos, y aun así acierta.
            var spider = Fighter("Araña", CombatSide.Invader, 20f, new Vector3(1f, 0f));
            var p = AcidProjectile.Launch(Vector3.zero, Vector3.right, 5f, 6f, 0.15f, 2f, null, CombatSide.Colony);
            created.Add(p.gameObject);

            p.Step(0f);
            Assert.AreEqual(0f, p.transform.position.x, 1e-6f);

            for (int i = 0; i < 20 && p.IsFlying; i++) p.Step(0.05f);   // pasos de 0,25 u (×3 a 60 fps)
            Assert.AreEqual(AcidProjectile.Result.HitEnemy, p.Outcome, "no se salta a la araña entre un paso y otro");
        }

        // ---------- La glándula ----------

        [Test]
        public void Glandula_DisparaCuandoPuedeYLuegoRecarga()
        {
            var shooter = NewAnt(CasteType.Minor, withGene: true, strength: 2f);
            var gland = shooter.AddComponent<AcidGland>();
            var spider = Fighter("Araña", CombatSide.Invader, 30f, new Vector3(1f, 0f));
            shooter.transform.position = Vector3.zero;

            Assert.AreEqual(AcidGland.Check.Ok, gland.CanFireAt(spider));
            Assert.IsTrue(gland.TryFire(spider, out var p));
            created.Add(p.gameObject);
            Assert.AreEqual(2f * 3f, p.Damage, 1e-4f, "strength × 3");
            Assert.AreEqual(5f, gland.CooldownLeft, 1e-4f);

            Assert.IsFalse(gland.TryFire(spider), "recargando");
            Assert.AreEqual(AcidGland.Check.Recharging, gland.CanFireAt(spider));
            gland.Tick(4.9f);
            Assert.IsFalse(gland.TryFire(spider), "todavía faltan 0,1 s");
            gland.Tick(0.2f);
            Assert.IsTrue(gland.TryFire(spider, out var p2), "recargada");
            created.Add(p2.gameObject);
        }

        [Test]
        public void Glandula_ApuntaAlRivalYLaGotaLeDa()
        {
            var shooter = NewAnt(CasteType.Minor, withGene: true, strength: 1f);
            var gland = shooter.AddComponent<AcidGland>();
            var spider = Fighter("Araña", CombatSide.Invader, 30f, new Vector3(1f, 0.3f));
            shooter.transform.position = Vector3.zero;

            Assert.IsTrue(gland.TryFire(spider, out var p));
            created.Add(p.gameObject);
            Run(p);

            Assert.AreEqual(AcidProjectile.Result.HitEnemy, p.Outcome);
            Assert.AreEqual(27f, spider.Health.Current, 1e-3f, "30 - (1 × 3)");
        }

        [Test]
        public void Glandula_FueraDeRangoNoDispara()
        {
            var shooter = NewAnt(CasteType.Minor, withGene: true, strength: 1f);
            var gland = shooter.AddComponent<AcidGland>();
            shooter.transform.position = Vector3.zero;

            var tooClose = Fighter("Araña cerca", CombatSide.Invader, 30f, new Vector3(0.3f, 0f));   // 1,2 casillas
            Assert.AreEqual(AcidGland.Check.TooClose, gland.CanFireAt(tooClose));
            Assert.IsFalse(gland.TryFire(tooClose));

            var tooFar = Fighter("Araña lejos", CombatSide.Invader, 30f, new Vector3(2f, 0f));       // 8 casillas
            Assert.AreEqual(AcidGland.Check.TooFar, gland.CanFireAt(tooFar));
            Assert.IsFalse(gland.TryFire(tooFar));
        }

        [Test]
        public void Glandula_SinElGenNoDispara()
        {
            var shooter = NewAnt(CasteType.Minor, withGene: false, strength: 1f);
            var gland = shooter.AddComponent<AcidGland>();
            var spider = Fighter("Araña", CombatSide.Invader, 30f, new Vector3(1f, 0f));
            shooter.transform.position = Vector3.zero;

            Assert.AreEqual(AcidGland.Check.NoGene, gland.CanFireAt(spider));
            Assert.IsFalse(gland.TryFire(spider));
        }

        [Test]
        public void Glandula_SinLineaDeVisionNoDispara()
        {
            var grid = NewGrid();
            for (int x = 10; x <= 14; x++) grid.Set(new Vector2Int(x, 60), CellType.Dug);
            for (int y = 60; y <= 64; y++) grid.Set(new Vector2Int(14, y), CellType.Dug);   // el túnel gira hacia arriba

            var shooter = NewAnt(CasteType.Minor, withGene: true, strength: 1f);
            var gland = shooter.AddComponent<AcidGland>();
            shooter.transform.position = grid.CellToWorld(new Vector2Int(10, 60));
            // A 1 u de distancia pero detrás de la esquina: la línea recta cruza tierra.
            var spider = Fighter("Araña", CombatSide.Invader, 30f, grid.CellToWorld(new Vector2Int(14, 64)));

            Assert.AreEqual(AcidGland.Check.NoLineOfSight, gland.CanFireAt(spider));
            Assert.IsFalse(gland.TryFire(spider));
        }

        // ---------- Defensoras ----------

        [Test]
        public void Defensora_UnaMenorConElGenAcude_SinElGenHuye()
        {
            var conGen = NewAnt(CasteType.Minor, withGene: true, strength: 1f);
            var sinGen = NewAnt(CasteType.Minor, withGene: false, strength: 1f);
            Assert.IsTrue(conGen.GetComponent<AntCombatant>().IsDefender, "Menor con Glándula ácida");
            Assert.IsFalse(sinGen.GetComponent<AntCombatant>().IsDefender, "Menor sin gen");

            var media = NewAnt(CasteType.Media, withGene: true, strength: 1f);
            Assert.IsTrue(media.GetComponent<AntCombatant>().IsDefender, "Media con Glándula ácida");
        }

        // ================= Ayudas =================

        private static void Run(AcidProjectile p)
        {
            for (int i = 0; i < 400 && p.IsFlying; i++) p.Step(0.02f);
            Assert.IsFalse(p.IsFlying, "la gota no ha terminado");
        }

        private NestGrid NewGrid()
        {
            gridGo = new GameObject("NestGrid (test)");
            var grid = gridGo.AddComponent<NestGrid>();
            typeof(NestGrid).GetMethod("Reset", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(grid, null);
            typeof(NestGrid).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(grid, null);
            return grid;
        }

        /// <summary>Hormiga de prueba: Ant + Health + AntCombatant, con o sin el gen "Acido".</summary>
        private GameObject NewAnt(CasteType casteType, bool withGene, float strength)
        {
            var go = New("Hormiga");
            var health = go.AddComponent<Health>();
            health.Configure(10f);
            var ant = go.AddComponent<Ant>();
            var caste = ScriptableObject.CreateInstance<CasteData>();
            caste.caste = casteType;
            ant.Caste = caste;
            ant.Stats.strength = strength;
            if (withGene)
            {
                var gene = ScriptableObject.CreateInstance<GeneData>();
                gene.behaviorTag = AcidGland.Tag;
                ant.Genes.Add(gene);
            }
            var combatant = go.AddComponent<AntCombatant>();
            typeof(AntCombatant).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(combatant, null);
            Combatants.Register(combatant);
            registered.Add(combatant);
            return go;
        }

        private FakeCombatant Fighter(string name, CombatSide side, float maxHealth, Vector3 position)
        {
            var go = New(name);
            go.transform.position = position;
            go.AddComponent<Health>().Configure(maxHealth);
            var c = go.AddComponent<FakeCombatant>();
            c.side = side;
            Combatants.Register(c);
            registered.Add(c);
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
            public float Strength => 1f;
            public float FirstHitMult => 1f;
            public Health Health => GetComponent<Health>();
            public bool IsAlive => Health != null && !Health.IsDead;
            public CombatSide Side => side;
        }
    }
}
