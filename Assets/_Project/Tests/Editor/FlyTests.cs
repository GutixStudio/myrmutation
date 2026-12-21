using System.Collections.Generic;
using System.Reflection;
using Myrmutation.Ants;
using Myrmutation.Building;
using Myrmutation.Colony;
using Myrmutation.Combat;
using Myrmutation.Core;
using Myrmutation.Core.Data;
using Myrmutation.Expedition;
using Myrmutation.Flies;
using Myrmutation.Genetics;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Myrmutation.Tests
{
    /// <summary>
    /// D15 · Mosca parásita. EditMode (Window → General → Test Runner). Fuera de Play no hay Awake, OnEnable ni Update: se
    /// llaman a mano y el tiempo se avanza con Fly.Tick, Nursery.Tick y Brawl.Tick. Sin NestGrid ni navegador, la mosca vuela
    /// en línea recta.
    /// </summary>
    public class FlyTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly List<GameObject> created = new List<GameObject>();
        private readonly List<ICombatant> registered = new List<ICombatant>();
        private readonly List<Fly> flies = new List<Fly>();
        private readonly List<Room> rooms = new List<Room>();
        private readonly List<ScriptableObject> assets = new List<ScriptableObject>();
        private readonly List<Object> art = new List<Object>();   // texturas y sprites de FakeFrames

        [SetUp]
        public void SetUp()
        {
            Brawl.Clear();
            Ant.All.Clear();
            Navigation.Current = null;
            Room.All.RemoveAll(r => r == null);
            Fly.All.RemoveAll(f => f == null);
        }

        [TearDown]
        public void TearDown()
        {
            Brawl.Clear();
            foreach (var f in flies) if (f != null) Call(f, "OnDisable");
            flies.Clear();
            foreach (var r in rooms) if (r != null) Call(r, "OnDisable");
            rooms.Clear();
            foreach (var c in registered) Combatants.Unregister(c);
            registered.Clear();
            foreach (var go in created) if (go != null) Object.DestroyImmediate(go);
            created.Clear();
            foreach (var a in assets) if (a != null) Object.DestroyImmediate(a);
            assets.Clear();
            foreach (var a in art) if (a != null) Object.DestroyImmediate(a);
            art.Clear();
            Ant.All.Clear();
            typeof(ResourceManager).GetProperty("Instance").SetValue(null, null);
        }

        // ================= CUÁNDO =================

        [Test]
        public void Dias_NoCaenEnLosTresPrimerosNiEnInviernoNiCercaDeLasArañas_YEstanSeparados()
        {
            var spiders = new List<int> { 5, 11 };
            for (int seed = 0; seed < 200; seed++)
            {
                var days = FlyEvent.PickDays(new System.Random(seed), 2, 4, 15, 3, spiders, 1);
                Assert.GreaterOrEqual(days.Count, 1, $"seed {seed}: al menos una mosca");
                Assert.LessOrEqual(days.Count, 2);
                foreach (var d in days)
                {
                    Assert.GreaterOrEqual(d, 4, "nunca en los 3 primeros días");
                    Assert.LessOrEqual(d, 15, "nunca en invierno (empieza el día 16)");
                    foreach (var s in spiders) Assert.Greater(Mathf.Abs(d - s), 1, $"seed {seed}: día {d} pegado a la invasión del {s}");
                }
                if (days.Count == 2) Assert.GreaterOrEqual(days[1] - days[0], 3, "separadas");
            }
        }

        [Test]
        public void Dias_SiNoCabenTodos_SalenMenos()
        {
            var days = FlyEvent.PickDays(new System.Random(1), 5, 4, 6, 3, null, 1);
            Assert.AreEqual(1, days.Count, "en tres días con 3 de separación solo cabe uno");
        }

        // ================= RECORRIDO =================

        [Test]
        public void Recorrido_VisitaDe3A5Salas_ConLaGuarderiaSiempre_YSoloLaGuarderiaDejaHuevos()
        {
            var all = new List<Room>
            {
                NewRoom(RoomType.Royal, new Vector3(0, 0)), NewRoom(RoomType.Nursery, new Vector3(2, 0)),
                NewRoom(RoomType.Storage, new Vector3(4, 0)), NewRoom(RoomType.Feast, new Vector3(6, 0)),
                NewRoom(RoomType.FungusGarden, new Vector3(8, 0)),
            };

            for (int seed = 0; seed < 100; seed++)
            {
                var stops = FlyEvent.BuildItinerary(new System.Random(seed), all, 3, 5, true, 3f, 4f, 1, 2);
                Assert.GreaterOrEqual(stops.Count, 3);
                Assert.LessOrEqual(stops.Count, 5);
                var seen = new HashSet<Room>();
                int nurseries = 0;
                foreach (var st in stops)
                {
                    Assert.IsTrue(seen.Add(st.Room), "no repite sala");
                    if (st.Room.Data.type == RoomType.Nursery)
                    {
                        nurseries++;
                        Assert.AreEqual(4f, st.Seconds, 1e-5f, "en la Guardería se posa ~4 s");
                        Assert.GreaterOrEqual(st.Eggs, 1);
                        Assert.LessOrEqual(st.Eggs, 2);
                    }
                    else
                    {
                        Assert.AreEqual(3f, st.Seconds, 1e-5f);
                        Assert.AreEqual(0, st.Eggs, "solo la Guardería recibe huevos");
                    }
                }
                Assert.AreEqual(1, nurseries, "la Guardería siempre está");
            }
        }

        [Test]
        public void Recorrido_ConPocasSalas_VisitaLasQueHay_YSinNingunaEsVacio()
        {
            var two = new List<Room> { NewRoom(RoomType.Royal, Vector3.zero), NewRoom(RoomType.Storage, Vector3.right) };
            Assert.AreEqual(2, FlyEvent.BuildItinerary(new System.Random(3), two, 3, 5, true, 3f, 4f, 1, 2).Count);
            Assert.AreEqual(0, FlyEvent.BuildItinerary(new System.Random(3), new List<Room>(), 3, 5, true, 3f, 4f, 1, 2).Count);
        }

        // ================= VUELO =================

        [Test]
        public void Vuelo_EntraVisitaPosaYSeVa()
        {
            var fly = NewFly(new Vector3(0f, 3f));
            var stops = new List<Fly.Stop> { StopAt(new Vector3(2f, 0f), 2f, eggs: 2), StopAt(new Vector3(4f, -1f), 1f) };
            int touched = 0, eggs = 0;
            bool escaped = false;
            fly.TouchedDown += (f, r) => touched++;
            fly.EggLaid += (f, r) => eggs++;
            fly.Escaped += f => escaped = true;

            fly.Begin(new Vector3(0f, 3f), Vector3.zero, stops);
            Assert.AreEqual(Fly.FlyState.Entering, fly.State);
            Assert.IsTrue(fly.IsAirborne);

            Assert.IsTrue(TickUntil(fly, () => fly.State == Fly.FlyState.Landed), "baja y llega a la primera parada");
            Assert.AreEqual(1, touched);
            Assert.IsFalse(fly.IsAirborne, "posada");
            Assert.AreEqual(0, eggs, "los huevos van repartidos en la estancia, no al posarse");

            Assert.IsTrue(TickUntil(fly, () => touched == 2), "visita la segunda");
            Assert.AreEqual(2, eggs, "dejó sus 2 huevos en la primera");
            Assert.IsTrue(TickUntil(fly, () => escaped), "tras la última, se va por el pozo");
            Assert.AreEqual(Fly.FlyState.Gone, fly.State);
        }

        [Test]
        public void Vuelo_SinParadas_EntraYSeVa()
        {
            var fly = NewFly(new Vector3(0f, 3f));
            bool escaped = false;
            fly.Escaped += f => escaped = true;
            fly.Begin(new Vector3(0f, 3f), Vector3.zero, new List<Fly.Stop>());
            Assert.IsTrue(TickUntil(fly, () => escaped));
        }

        [Test]
        public void Vuelo_NuncaAtraviesaLaTierra()
        {
            // Abierto solo por debajo de y = 1: sube lo que puede y, si no cabe, se queda en el suelo.
            System.Func<Vector3, bool> low = p => p.y < 1f;
            var up = Fly.Displace(new Vector3(0f, 0.9f), 0.5f, low);
            Assert.GreaterOrEqual(up.y, 0.9f);
            Assert.Less(up.y, 1f, "no entra en la tierra");
            Assert.AreEqual(new Vector3(0f, 0.9f), Fly.Displace(new Vector3(0f, 0.9f), 0.5f, p => false), "todo cerrado: en el suelo");
            Assert.AreEqual(0.4f, Fly.Displace(Vector3.zero, 0.4f, null).y, 1e-5f, "sin rejilla, sube lo pedido");
        }

        [Test]
        public void Vuelo_ElVaivenOscilaSinBajarDelSuelo()
        {
            var fly = NewFly(Vector3.zero);
            fly.Begin(new Vector3(0f, 3f), new Vector3(0f, 3f), new List<Fly.Stop> { StopAt(new Vector3(40f, 3f), 1f) });
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < 100; i++)
            {
                fly.Tick(0.05f);
                float lift = fly.transform.position.y - fly.BasePosition.y;
                min = Mathf.Min(min, lift);
                max = Mathf.Max(max, lift);
            }
            Assert.GreaterOrEqual(min, 0f, "nunca por debajo del suelo");
            Assert.Greater(max - min, 0.03f, "sube y baja");
        }

        // ================= COMBATE =================

        [Test]
        public void Volando_SoloLaGlandulaAcidaLaCuentaComoEnemigo_YNoSePuedeForcejear()
        {
            var fly = NewFly(Vector3.zero);
            fly.Begin(new Vector3(0f, 3f), Vector3.zero, new List<Fly.Stop> { StopAt(Vector3.zero, 30f) });
            Assert.IsTrue(fly.IsAirborne);

            var acid = NewAnt(CasteType.Minor, withAcid: true, strength: 1f).GetComponent<AntCombatant>();
            var major = NewAnt(CasteType.Major, withAcid: false, strength: 2f).GetComponent<AntCombatant>();
            var worker = NewAnt(CasteType.Minor, withAcid: false, strength: 1f).GetComponent<AntCombatant>();

            Assert.IsTrue(Foes.IsFoe(acid, fly), "la ácida le puede escupir en el aire");
            Assert.IsFalse(Foes.IsFoe(major, fly), "una Mayor no la alcanza volando");
            Assert.IsFalse(Foes.IsFoe(worker, fly), "a una obrera no le asusta");
            Assert.IsFalse(fly.CanBeBrawled);
            Assert.IsFalse(fly.Mark(), "volando no se puede marcar");
        }

        [Test]
        public void Posada_SoloLaMarcaLaHaceObjetivo_YSoloDeLasDefensoras()
        {
            var fly = LandedFly(Vector3.zero);
            var major = NewAnt(CasteType.Major, withAcid: false, strength: 2f).GetComponent<AntCombatant>();
            var worker = NewAnt(CasteType.Minor, withAcid: false, strength: 1f).GetComponent<AntCombatant>();

            Assert.IsTrue(fly.CanBeBrawled, "posada es vulnerable");
            Assert.IsFalse(Foes.IsFoe(major, fly), "sin marcar, nadie la ataca");

            Assert.IsTrue(fly.Mark());
            Assert.IsTrue(fly.Marked);
            Assert.IsTrue(Foes.IsFoe(major, fly), "las Mayores la atacan");
            Assert.IsFalse(Foes.IsFoe(worker, fly), "las obreras no son defensoras: no acuden ni huyen");
        }

        [Test]
        public void LaMarca_SeQuitaAlDespegar()
        {
            var fly = LandedFly(Vector3.zero, seconds: 1f);
            fly.Mark();
            Assert.IsTrue(TickUntil(fly, () => fly.State == Fly.FlyState.Leaving));
            Assert.IsFalse(fly.Marked);
        }

        [Test]
        public void Sensor_ElEnemigoMasCercanoSaltaALaMoscaQueNoCuenta()
        {
            var fly = NewFly(new Vector3(1f, 0.5f));
            fly.Begin(new Vector3(1f, 0.5f), new Vector3(1f, 0.5f), new List<Fly.Stop> { StopAt(new Vector3(50f, 0.5f), 30f) });
            Tick(fly, 0.1f);   // ya en el aire, rumbo a su parada
            Assert.IsTrue(fly.IsAirborne);
            var spider = Fighter("Araña", CombatSide.Invader, 15f, new Vector3(2f, 0f));
            var major = NewAnt(CasteType.Major, withAcid: false, strength: 2f).GetComponent<AntCombatant>();
            var acid = NewAnt(CasteType.Minor, withAcid: true, strength: 1f).GetComponent<AntCombatant>();
            major.transform.position = Vector3.zero;
            acid.transform.position = Vector3.zero;

            Assert.AreSame(spider, Foes.NearestEnemy(major, 5f), "la Mayor ignora a la mosca (más cerca) y ve a la araña");
            Assert.AreSame(fly, Foes.NearestEnemy(acid, 5f), "la ácida sí ve a la mosca");
        }

        [Test]
        public void Forcejeo_NoAlcanzaALaQueVuela_YPosadaSi()
        {
            var fly = NewFly(Vector3.zero);
            fly.Begin(new Vector3(0f, 3f), Vector3.zero, new List<Fly.Stop> { StopAt(Vector3.zero, 30f) });
            var attacker = Fighter("Mayor", CombatSide.Colony, 10f, fly.transform.position, strength: 1f);

            Brawl.Engage(attacker, fly);
            Assert.IsNull(Brawl.TargetOf(attacker), "volando, no se engancha");
            Brawl.Tick(2f);
            Assert.AreEqual(6f, fly.Health.Current, 1e-4f, "vida 6");

            Assert.IsTrue(TickUntil(fly, () => fly.State == Fly.FlyState.Landed));
            Tick(fly, 0.6f);   // acaba de apoyarse en el suelo
            attacker.transform.position = fly.transform.position;
            Brawl.Engage(attacker, fly);
            Assert.AreSame(fly, Brawl.TargetOf(attacker), "posada, sí");
        }

        [Test]
        public void UnGolpeFlojo_NoLaEspanta_PeroConMenosDeUnTerciodeVidaHuye_YYaNoSeVuelveAPosar()
        {
            var fly = LandedFly(Vector3.zero, seconds: 30f);
            var attacker = Fighter("Mayor", CombatSide.Colony, 10f, fly.transform.position, strength: 1f);
            bool killed = false;
            fly.Killed += (f, k) => killed = true;

            Brawl.Engage(attacker, fly);
            Brawl.Tick(0.01f);   // primer golpe: 1 de 6

            Assert.IsFalse(killed);
            Assert.AreEqual(5f, fly.Health.Current, 1e-4f);
            Assert.AreEqual(Fly.FlyState.Landed, fly.State, "un golpe flojo no la espanta: sigue posada");
            Assert.IsFalse(fly.Hurt);

            // Un golpe por segundo: 4, 3, 2 (aún no: no es menos de 2) y 1 (ya sí).
            for (int i = 0; i < 10 && fly.State == Fly.FlyState.Landed; i++) Brawl.Tick(1.01f);

            Assert.IsFalse(killed);
            Assert.AreEqual(1f, fly.Health.Current, 1e-4f);
            Assert.AreEqual(Fly.FlyState.Leaving, fly.State, "con menos de 1/3 de vida huye del hormiguero");
            Assert.IsTrue(fly.Hurt);
            Assert.IsTrue(fly.IsAirborne);

            Brawl.Tick(3f);
            Assert.AreEqual(1f, fly.Health.Current, 1e-4f, "ya en el aire, el forcejeo no la toca");
            Assert.IsNull(Brawl.TargetOf(attacker));
        }

        [Test]
        public void UnGolpeQueLaMata_DejaDeExistir_YAvisaDeQuienFue()
        {
            var fly = LandedFly(Vector3.zero, seconds: 30f);
            var attacker = Fighter("Mayor", CombatSide.Colony, 10f, fly.transform.position, strength: 6f);
            GameObject killer = null;
            fly.Killed += (f, k) => killer = k;

            fly.Mark();
            Brawl.Engage(attacker, fly);
            Brawl.Tick(0.01f);

            Assert.AreSame(attacker.gameObject, killer);
            Assert.IsFalse(fly.IsAlive);
            Assert.AreEqual(Fly.FlyState.Gone, fly.State);
        }

        [Test]
        public void ElAcido_LeHaceSiempreDosDeDanio_UnaGotaLaHiere_YTresLaMatan()
        {
            var fly = NewFly(new Vector3(1f, 0f));
            fly.Begin(new Vector3(1f, 0f), new Vector3(1f, 0f), new List<Fly.Stop> { StopAt(new Vector3(50f, 0f), 30f) });
            fly.Tick(0.01f);   // en el aire, a 4 casillas de la hormiga
            var shooter = NewAnt(CasteType.Minor, withAcid: true, strength: 1f);
            shooter.transform.position = Vector3.zero;
            var gland = shooter.AddComponent<AcidGland>();

            Assert.IsTrue(gland.TryFire(fly, out var drop), "la mosca vuela a 4 casillas, con la línea libre");
            created.Add(drop.gameObject);
            for (int i = 0; i < 400 && drop.IsFlying; i++) drop.Step(0.02f);
            Assert.AreEqual(AcidProjectile.Result.HitEnemy, drop.Outcome);
            Assert.AreEqual(3f, drop.Damage, 1e-4f, "la hormiga dispara fuerza × 3...");
            Assert.AreEqual(4f, fly.Health.Current, 1e-4f, "...pero a la mosca solo le quita 2 de sus 6");
            Assert.IsTrue(fly.IsAlive);
            Assert.IsFalse(fly.Hurt, "con 4 de 6 sigue su recorrido: la primera gota abre y las demás la rematan");

            fly.Health.TakeDamage(fly.AcidDamage, shooter);
            Assert.AreEqual(2f, fly.Health.Current, 1e-4f);
            Assert.IsFalse(fly.Hurt, "con 2 de 6 (justo un tercio) aún no huye");

            fly.Health.TakeDamage(fly.AcidDamage, shooter);
            Assert.IsFalse(fly.IsAlive, "tres gotas la matan");
        }

        [Test]
        public void ConMenosDeUnTerciodeVida_HuyeAunqueNoSePosara()
        {
            var fly = NewFly(new Vector3(1f, 0f));
            fly.Begin(new Vector3(1f, 0f), new Vector3(1f, 0f), new List<Fly.Stop> { StopAt(new Vector3(50f, 0f), 30f) });
            fly.Tick(0.01f);

            fly.Health.TakeDamage(4.5f, null);   // 1,5 de 6

            Assert.IsTrue(fly.Hurt);
            Assert.AreEqual(Fly.FlyState.Leaving, fly.State);
        }

        [Test]
        public void ElAcido_ALasDemasLesHaceSuDanioDeSiempre()
        {
            var target = Fighter("Araña", CombatSide.Invader, 15f, new Vector3(1f, 0f));
            var shooter = NewAnt(CasteType.Minor, withAcid: true, strength: 1f);
            shooter.transform.position = Vector3.zero;
            var gland = shooter.AddComponent<AcidGland>();

            Assert.IsTrue(gland.TryFire(target, out var drop));
            created.Add(drop.gameObject);
            for (int i = 0; i < 400 && drop.IsFlying; i++) drop.Step(0.02f);
            Assert.AreEqual(12f, target.Health.Current, 1e-4f, "fuerza 1 × 3 = 3 de daño, como antes de la mosca");
        }

        [Test]
        public void UnaAcidaQueYaPersigueALaMosca_NoLaSueltaAlAlejarse_PeroNoLaVigilaDesdeLejos()
        {
            var antGo = NewAnt(CasteType.Minor, withAcid: true, strength: 1f);
            antGo.transform.position = Vector3.zero;
            var brain = AddBrain(antGo);

            // La mosca vuela a 8 u: fuera de los 4 u del radio de alerta.
            var fly = NewFly(new Vector3(8f, 0f));
            fly.Begin(new Vector3(8f, 0f), new Vector3(8f, 0f), new List<Fly.Stop> { StopAt(new Vector3(50f, 0f), 30f) });
            fly.Tick(0.01f);
            Assert.IsTrue(fly.IsAirborne);

            Assert.IsNull(ChooseCombat(brain), "sin haberla visto, a 8 u no reacciona: sigue con lo suyo");

            SetBrain(brain, BrainGoal.Fight, fly);   // ya la perseguía
            Assert.AreEqual(BrainGoal.Fight, ChooseCombat(brain), "ya la persigue: no vuelve a la Guardería aunque se aleje");

            fly.Health.TakeDamage(999f, null);       // muerta: ya no hay a quién perseguir
            Assert.IsNull(ChooseCombat(brain), "y si muere, vuelve a lo suyo");
        }

        [Test]
        public void UnaHormigaSinAcido_NoPersigueALaMosca_AunqueYaEstuvieraPeleando()
        {
            var antGo = NewAnt(CasteType.Major, withAcid: false, strength: 2f);
            antGo.transform.position = Vector3.zero;
            var brain = AddBrain(antGo);
            var fly = NewFly(new Vector3(8f, 0f));
            fly.Begin(new Vector3(8f, 0f), new Vector3(8f, 0f), new List<Fly.Stop> { StopAt(new Vector3(50f, 0f), 30f) });
            fly.Tick(0.01f);

            SetBrain(brain, BrainGoal.Fight, fly);
            Assert.IsNull(ChooseCombat(brain), "volando no es enemiga de una Mayor: no la persigue");
        }

        [Test]
        public void LandedAt_SoloConLaMoscaPosadaBajoElDedo()
        {
            var fly = LandedFly(new Vector3(2f, 0f));
            Tick(fly, 0.6f);
            Assert.IsTrue(Fly.LandedAt(new Vector2(2f, 0.1f)));
            Assert.IsFalse(Fly.LandedAt(new Vector2(2f, 2f)));
        }

        // ================= HUEVO FALSO =================

        [Test]
        public void HuevoFalso_OcupaSitio_YConCasteNoPideComida()
        {
            var nursery = NewNursery(out var media);
            Assert.IsNull(nursery.AddFakeEgg(null), "sin casta no crecería solo");
            for (int i = 0; i < nursery.Capacity; i++) Assert.IsNotNull(nursery.AddFakeEgg(media));
            Assert.IsFalse(nursery.HasSpace, "ocupan sitio como una cría más");
            Assert.IsNull(nursery.AddFakeEgg(media), "llena: ese huevo no se pone");
            foreach (var b in nursery.AllBrood) Assert.IsTrue(b.Fake);
        }

        [Test]
        public void HuevoFalso_CreceComoUnaCria_Come_YAlFinalSaleUnaMosca()
        {
            var nursery = NewNursery(out var media);
            var rm = NewResources();
            var egg = nursery.AddFakeEgg(media);
            int hatched = 0;
            Brood hatchedBrood = null;
            System.Action<Brood> handler = b => { hatched++; hatchedBrood = b; };
            Nursery.FakeHatched += handler;
            try
            {
                int food = rm.Get(ResourceType.Food);
                Assert.AreEqual(2f, nursery.FakeSlowdown, "tarda el doble");
                nursery.Tick(nursery.EggSeconds + 0.1f);
                Assert.AreEqual(BroodStage.Egg, egg.Stage, "a los 10 s (lo de un huevo de verdad) aún no ha eclosionado");
                nursery.Tick(nursery.EggSeconds);
                Assert.AreEqual(BroodStage.Larva, egg.Stage, "el huevo pasa a larva a los 20 s");
                Assert.AreEqual(food - media.foodCostToRaise, rm.Get(ResourceType.Food), "la larva falsa come lo que costaría criar su casta");
                Assert.IsFalse(egg.NeedsFood, "crece sola");

                nursery.Tick(20.1f);
                Assert.AreEqual(BroodStage.Pupa, egg.Stage);
                Assert.AreEqual(0, hatched);
                Assert.AreEqual(1, nursery.AllBrood.Count);

                nursery.Tick(10.1f);
                Assert.AreEqual(0, hatched, "la pupa también tarda el doble");
                nursery.Tick(10.1f);
                Assert.AreEqual(1, hatched, "al acabar la pupa sale una mosca, no una hormiga");
                Assert.AreSame(egg, hatchedBrood);
                Assert.AreEqual(0, nursery.AllBrood.Count, "y deja el hueco libre");
            }
            finally { Nursery.FakeHatched -= handler; }
        }

        [Test]
        public void HuevoFalso_ConPocaComida_SoloSeLlevaLoQueQueda_YNoSeBloquea()
        {
            var nursery = NewNursery(out var media);
            var rm = NewResources();
            rm.Add(ResourceType.Food, -(rm.Get(ResourceType.Food) - 2));   // quedan 2
            var egg = nursery.AddFakeEgg(media);

            nursery.Tick(nursery.EggSeconds * nursery.FakeSlowdown + 0.1f);

            Assert.AreEqual(0, rm.Get(ResourceType.Food), "se lleva los 2 que había");
            Assert.AreEqual(BroodStage.Larva, egg.Stage);
        }

        [Test]
        public void Tirar_UnaCria_LaQuita_YLaSegundaVezNoHaceNada()
        {
            var nursery = NewNursery(out var media);
            var egg = nursery.AddFakeEgg(media);
            Assert.IsTrue(nursery.Discard(egg));
            Assert.AreEqual(0, nursery.AllBrood.Count, "desaparece");
            Assert.IsFalse(nursery.Discard(egg));
            Assert.IsFalse(nursery.Discard(null));

            var real = nursery.AddEgg(media);
            Assert.IsNotNull(real);
            Assert.IsTrue(nursery.Discard(real), "también se puede tirar una de verdad (y se pierde lo invertido)");
        }

        [Test]
        public void LaMosca_DejaLosHuevosEnLaGuarderia_ConCastaAlAzar()
        {
            var nursery = NewNursery(out var media);
            var ev = nursery.GetComponent<FlyEvent>();
            Assert.IsNotNull(ev, "la Guardería añade sola el evento");

            Call(ev, "OnEggLaid", null, null);
            Assert.AreEqual(1, nursery.AllBrood.Count);
            Assert.IsTrue(nursery.AllBrood[0].Fake);
            Assert.AreSame(media, nursery.AllBrood[0].Caste);
        }

        // ================= PISTA, DIBUJO Y TOQUE =================

        [Test]
        public void Dibujo_ElHuevoFalsoEsMasAlargadoYDeOtroTono()
        {
            var normal = BroodSprites.Get(BroodStage.Egg);
            var fake = BroodSprites.Get(BroodStage.Egg, true);
            Assert.Greater(fake.rect.height, normal.rect.height, "más alargado");

            var tn = normal.texture.GetPixel(2, 3);
            var tf = fake.texture.GetPixel(2, 3);
            Assert.AreNotEqual(tn, tf, "otro tono");
            Assert.AreNotSame(BroodSprites.Get(BroodStage.Pupa), BroodSprites.Get(BroodStage.Pupa, true));
            Assert.AreNotSame(BroodSprites.Get(BroodStage.Larva), BroodSprites.Get(BroodStage.Larva, true));
        }

        [Test]
        public void Toque_AUnaCriaPreguntaPorEsaCria_YFueraDeElLasNoPregunta()
        {
            var nursery = NewNursery(out var media);
            var transport = nursery.GetComponent<BroodTransport>();
            var egg = nursery.AddFakeEgg(media);
            var real = nursery.AddEgg(media);
            Call(transport, "Tick", 0.1f);   // dibuja las crías

            var tap = New("Toque (test)").AddComponent<FakeBroodTap>();
            Assert.IsTrue(transport.TryGetBroodPosition(egg, out var pFake));
            Assert.IsTrue(transport.TryGetBroodPosition(real, out var pReal));
            Assert.AreSame(egg, tap.BroodAt(pFake), "toca la falsa");
            Assert.AreSame(real, tap.BroodAt(pReal), "la pregunta es la misma con una de verdad");
            Assert.IsNull(tap.BroodAt((Vector2)pFake + new Vector2(5f, 5f)), "lejos de las crías");
        }

        [Test]
        public void Toque_ConUnaMoscaPosadaEncima_MandaLaMosca_NoSePregunta()
        {
            var nursery = NewNursery(out var media);
            var transport = nursery.GetComponent<BroodTransport>();
            var egg = nursery.AddFakeEgg(media);
            Call(transport, "Tick", 0.1f);
            transport.TryGetBroodPosition(egg, out var p);

            var fly = LandedFly(p, seconds: 30f);
            var tap = New("Toque (test)").AddComponent<FakeBroodTap>();
            Tick(fly, 0.6f);
            Assert.IsNull(tap.BroodAt(p), "bajo el dedo hay una mosca posada");
        }

        [Test]
        public void Toque_LaPreguntaDependeDeLaFase()
        {
            Assert.AreEqual("nursery.discard.egg", FakeBroodTap.KeyFor(BroodStage.Egg));
            Assert.AreEqual("nursery.discard.larva", FakeBroodTap.KeyFor(BroodStage.Larva));
            Assert.AreEqual("nursery.discard.pupa", FakeBroodTap.KeyFor(BroodStage.Pupa));
        }

        // ================= CADÁVER → FESTÍN =================

        [Test]
        public void Presa_LaMoscaDaTresDeBiomasa_YLasDemasLaNormal()
        {
            var rm = NewResources();
            var feast = New("Festín (test)").AddComponent<FeastSystem>();
            var eater = NewAnt(CasteType.Minor, withAcid: false, strength: 1f);
            eater.AddComponent<AntGenome>();
            var ant = eater.GetComponent<Ant>();

            int before = rm.Get(ResourceType.Biomass);
            Assert.IsTrue(feast.DevourPrey(ant, new Prey { displayName = "Mosca", biomass = 3 }, out _, out _));
            Assert.AreEqual(before + 3, rm.Get(ResourceType.Biomass), "mosca: biomasa 3");

            before = rm.Get(ResourceType.Biomass);
            Assert.IsTrue(feast.DevourPrey(ant, new Prey { displayName = "Araña" }, out _, out _));
            Assert.AreEqual(before + 5, rm.Get(ResourceType.Biomass), "sin valor propio: la normal del Festín");
        }

        // ================= RESIDENTES (las que nacen de un huevo falso) =================

        [Test]
        public void Residente_ComeAntesDePoner_NoSeVa_YPideOtraRonda()
        {
            var fly = NewFly(Vector3.zero);
            var log = new List<string>();
            int rounds = 0;
            bool escaped = false;
            fly.Fed += (f, r) => log.Add("come");
            fly.EggLaid += (f, r) => log.Add("pone");
            fly.Escaped += f => escaped = true;
            fly.RoundFinished += f => { rounds++; f.NewRound(new List<Fly.Stop> { StopAt(new Vector3(1f, 0f), 5f, eggs: 1, eats: 2) }); };

            fly.BeginResident(Vector3.zero, new Vector3(0f, 3f), Vector3.zero,
                              new List<Fly.Stop> { StopAt(new Vector3(1f, 0f), 5f, eggs: 1, eats: 2) });
            Assert.IsTrue(fly.Resident);

            Assert.IsTrue(TickUntil(fly, () => rounds >= 2), "acaba la ronda y empieza otra");
            Assert.GreaterOrEqual(log.Count, 6);
            Assert.AreEqual("come,come,pone", string.Join(",", log.GetRange(0, 3)), "primero come y luego pone");
            Assert.IsFalse(escaped, "no se va");
            Assert.AreNotEqual(Fly.FlyState.Gone, fly.State);
        }

        [Test]
        public void Residente_SinRonda_EsperaYVuelveAPedirla_SinIrse()
        {
            var fly = NewFly(Vector3.zero);
            int asked = 0;
            bool escaped = false;
            fly.RoundFinished += f => asked++;
            fly.Escaped += f => escaped = true;

            fly.BeginResident(Vector3.zero, new Vector3(0f, 3f), Vector3.zero, new List<Fly.Stop>());
            Tick(fly, 1f);
            Assert.AreEqual(1, asked, "pide ronda nada más empezar");
            Tick(fly, 2f);
            Assert.AreEqual(2, asked, "y vuelve a pedirla cada 2 s, sin gastar una petición por fotograma");
            Assert.IsFalse(escaped);
        }

        [Test]
        public void Residente_SiLaHieren_HuyePorElPozo()
        {
            var fly = NewFly(Vector3.zero);
            bool escaped = false;
            fly.Escaped += f => escaped = true;
            fly.BeginResident(Vector3.zero, new Vector3(0f, 3f), Vector3.zero,
                              new List<Fly.Stop> { StopAt(new Vector3(1f, 0f), 30f, eats: 1) });
            Assert.IsTrue(TickUntil(fly, () => fly.State == Fly.FlyState.Landed));

            fly.Health.TakeDamage(1f, null);
            Assert.AreEqual(Fly.FlyState.Landed, fly.State, "un rasguño no la echa");

            fly.Health.TakeDamage(4f, null);   // le queda 1 de 6

            Assert.AreEqual(Fly.FlyState.Leaving, fly.State);
            Assert.IsTrue(fly.Hurt);
            Assert.IsTrue(TickUntil(fly, () => escaped), "una residente herida sí se va del nido");
        }

        [Test]
        public void Residente_PosadaSigueSiendoVulnerable_SoloSiLaMarcan()
        {
            var fly = NewFly(Vector3.zero);
            fly.BeginResident(Vector3.zero, new Vector3(0f, 3f), Vector3.zero,
                              new List<Fly.Stop> { StopAt(new Vector3(1f, 0f), 30f, eats: 1) });
            Assert.IsTrue(TickUntil(fly, () => fly.State == Fly.FlyState.Landed));
            var mayor = NewAnt(CasteType.Major, withAcid: false, strength: 2f).GetComponent<AntCombatant>();

            Assert.IsFalse(fly.IsFoeFor(mayor), "sin marcar, nadie la ataca");
            Assert.IsTrue(fly.Mark());
            Assert.IsTrue(fly.IsFoeFor(mayor), "marcada, la atacan las defensoras");
        }

        [Test]
        public void RondaResidente_GuarderiaConBocadosYHuevos_LuegoDescansaEnOtras()
        {
            var all = new List<Room>
            {
                NewRoom(RoomType.Royal, new Vector3(0, 0)), NewRoom(RoomType.Nursery, new Vector3(2, 0)),
                NewRoom(RoomType.Storage, new Vector3(4, 0)), NewRoom(RoomType.Feast, new Vector3(6, 0)),
            };

            for (int seed = 0; seed < 100; seed++)
            {
                var stops = FlyEvent.BuildResidentRound(new System.Random(seed), all, 2, 3, 1, 2, 2.5f, 1, 2, 6f);
                Assert.GreaterOrEqual(stops.Count, 2);
                Assert.LessOrEqual(stops.Count, 3);

                var first = stops[0];
                Assert.AreEqual(RoomType.Nursery, first.Room.Data.type, "empieza en la Guardería");
                Assert.GreaterOrEqual(first.Eats, 2);
                Assert.LessOrEqual(first.Eats, 3);
                Assert.GreaterOrEqual(first.Eggs, 1);
                Assert.LessOrEqual(first.Eggs, 2);
                Assert.AreEqual((first.Eats + first.Eggs + 1) * 2.5f, first.Seconds, 1e-4f, "2,5 s por bocado o huevo");

                var seen = new HashSet<Room>();
                for (int i = 1; i < stops.Count; i++)
                {
                    Assert.AreNotEqual(RoomType.Nursery, stops[i].Room.Data.type, "descansa en otras salas");
                    Assert.AreEqual(0, stops[i].Eats);
                    Assert.AreEqual(0, stops[i].Eggs);
                    Assert.AreEqual(6f, stops[i].Seconds, 1e-5f);
                    Assert.IsTrue(seen.Add(stops[i].Room), "no repite sala");
                }
            }
        }

        [Test]
        public void RondaResidente_SoloGuarderia_DescansaEnElla_YSinSalasEsVacia()
        {
            var only = new List<Room> { NewRoom(RoomType.Nursery, Vector3.zero) };
            var stops = FlyEvent.BuildResidentRound(new System.Random(1), only, 2, 3, 1, 2, 2.5f, 1, 2, 6f);
            Assert.AreEqual(2, stops.Count);
            Assert.AreEqual(0, stops[1].Eats, "el descanso no come: así no se zampa las crías sin parar");
            Assert.AreEqual(6f, stops[1].Seconds, 1e-5f);

            Assert.AreEqual(0, FlyEvent.BuildResidentRound(new System.Random(1), new List<Room>(), 2, 3, 1, 2, 2.5f, 1, 2, 6f).Count);

            var noNursery = new List<Room> { NewRoom(RoomType.Storage, Vector3.zero) };
            var rest = FlyEvent.BuildResidentRound(new System.Random(1), noNursery, 2, 3, 1, 2, 2.5f, 1, 2, 6f);
            Assert.AreEqual(1, rest.Count, "sin Guardería solo descansa");
            Assert.AreEqual(0, rest[0].Eats);
        }

        [Test]
        public void Devorar_SoloHuevosYLarvasDeVerdad()
        {
            var nursery = NewNursery(out var media);
            var egg = nursery.AddEgg(media);
            var fake = nursery.AddFakeEgg(media);
            var pupa = nursery.AddEgg(media);
            pupa.Stage = BroodStage.Pupa;

            Assert.IsFalse(nursery.Devour(fake), "las suyas no");
            Assert.IsFalse(nursery.Devour(pupa), "la pupa no");
            Assert.IsFalse(nursery.Devour(null));
            Assert.IsTrue(nursery.Devour(egg));
            Assert.IsFalse(nursery.Devour(egg), "ya no está");
            Assert.AreEqual(2, nursery.AllBrood.Count);
        }

        [Test]
        public void LaMosca_SeComeUnaCriaDeVerdadAlAzar_NuncaUnaFalsaNiUnaPupa()
        {
            var nursery = NewNursery(out var media);
            var ev = nursery.GetComponent<FlyEvent>();
            var fake = nursery.AddFakeEgg(media);
            var pupa = nursery.AddEgg(media);
            pupa.Stage = BroodStage.Pupa;
            nursery.AddEgg(media);
            nursery.AddEgg(media);

            Call(ev, "OnFlyFed", null, null);
            Call(ev, "OnFlyFed", null, null);
            Assert.AreEqual(2, nursery.AllBrood.Count, "se comió los dos de verdad");
            Assert.Contains(fake, new List<Brood>(nursery.AllBrood));
            Assert.Contains(pupa, new List<Brood>(nursery.AllBrood));

            Call(ev, "OnFlyFed", null, null);
            Assert.AreEqual(2, nursery.AllBrood.Count, "sin nada que comer, no hace nada");
        }

        [Test]
        public void LaResidente_NoPoneMasHuevosConElTopeLleno_PeroLaVisitanteSi()
        {
            var nursery = NewNursery(out var media);
            var ev = nursery.GetComponent<FlyEvent>();   // tope por defecto: 3 entre moscas residentes y crías falsas
            var resident = NewFly(Vector3.zero);
            resident.BeginResident(Vector3.zero, new Vector3(0f, 3f), Vector3.zero, new List<Fly.Stop>());
            nursery.AddFakeEgg(media);
            nursery.AddFakeEgg(media);   // 1 mosca + 2 falsos = 3

            Call(ev, "OnEggLaid", resident, null);
            Assert.AreEqual(2, nursery.AllBrood.Count, "tope: no pone");

            var visitor = NewFly(new Vector3(0f, 3f));
            visitor.Begin(new Vector3(0f, 3f), Vector3.zero, new List<Fly.Stop>());
            Call(ev, "OnEggLaid", visitor, null);
            Assert.AreEqual(3, nursery.AllBrood.Count, "los huevos de la visitante no cuentan para el tope");

            nursery.Discard(nursery.AllBrood[0]);
            nursery.Discard(nursery.AllBrood[0]);   // queda 1 falso + la mosca = 2, por debajo del tope
            Call(ev, "OnEggLaid", resident, null);
            Assert.AreEqual(2, nursery.AllBrood.Count, "con hueco bajo el tope, vuelve a poner");
        }

        // ================= ANIMACIONES =================

        [Test]
        public void Frame_EnBucleVuelveAlPrincipio_YSinBucleSeQuedaEnElUltimo()
        {
            Assert.AreEqual(0, Fly.Frame(8, 12f, 0f, true));
            Assert.AreEqual(7, Fly.Frame(8, 12f, 7.5f / 12f, true));
            Assert.AreEqual(0, Fly.Frame(8, 12f, 8.5f / 12f, true), "volar es un bucle");
            Assert.AreEqual(8, Fly.Frame(9, 12f, 8.5f / 12f, false));
            Assert.AreEqual(8, Fly.Frame(9, 12f, 5f, false), "la muerte se queda en el último");
            Assert.AreEqual(-1, Fly.Frame(0, 12f, 1f, true), "sin fotogramas");
        }

        [Test]
        public void Volteo_ElDibujoMiraALaIzquierda_HaciaLaDerechaSeVoltea()
        {
            var fly = NewFly(Vector3.zero);
            var sr = fly.GetComponent<SpriteRenderer>();
            fly.Begin(Vector3.zero, new Vector3(5f, 0f), new List<Fly.Stop>());
            fly.Tick(0.1f);
            Assert.IsTrue(sr.flipX, "hacia la derecha");
            fly.Begin(Vector3.zero, new Vector3(-5f, 0f), new List<Fly.Stop>());
            fly.Tick(0.1f);
            Assert.IsFalse(sr.flipX, "hacia la izquierda, como el dibujo");
        }

        [Test]
        public void Poner_SeVeUnaVezAlDejarElHuevo_YVuelveAPosada()
        {
            var fly = NewFly(new Vector3(0f, 3f));
            var landed = FakeFrames(4);
            var lay = FakeFrames(6);
            Set(fly, "landedFrames", landed);
            Set(fly, "layFrames", lay);
            bool laid = false;
            fly.EggLaid += (f, r) => laid = true;
            fly.Begin(new Vector3(0f, 3f), Vector3.zero, new List<Fly.Stop> { StopAt(Vector3.zero, 30f, eggs: 1) });

            Assert.IsTrue(TickUntil(fly, () => fly.State == Fly.FlyState.Landed));
            Assert.Contains(fly.CurrentSprite, landed, "posada");
            Assert.IsTrue(TickUntil(fly, () => laid, dt: 0.01f));
            Assert.AreSame(lay[0], fly.CurrentSprite, "al dejar el huevo empieza a poner");
            Tick(fly, 6f / 10f + 0.05f);
            Assert.Contains(fly.CurrentSprite, landed, "acabada la puesta, vuelve a posada");
        }

        [Test]
        public void Muerte_RevientaConSusFotogramas_YAlAcabarDesaparece()
        {
            var fly = LandedFly(Vector3.zero);
            var death = FakeFrames(9);
            Set(fly, "deathFrames", death);
            bool killed = false;
            fly.Killed += (f, k) => killed = true;

            fly.Health.TakeDamage(99f, null);
            Assert.IsTrue(killed);
            Assert.IsFalse(fly.IsAlive);
            Assert.IsTrue(fly.Dying);
            Assert.AreSame(death[0], fly.CurrentSprite);
            fly.Tick(4.5f / 12f);
            Assert.AreSame(death[4], fly.CurrentSprite);
            fly.Tick(5f / 12f);
            Assert.IsFalse(fly.Dying, "9 fotogramas a 12 fps: al acabar desaparece");
        }

        [Test]
        public void Muerte_SinFotogramas_DesapareceEnElActo()
        {
            var fly = LandedFly(Vector3.zero);
            fly.Health.TakeDamage(99f, null);
            Assert.IsFalse(fly.Dying);
            Assert.AreEqual(Fly.FlyState.Gone, fly.State);
        }

        // ================= AYUDAS =================

        private Sprite[] FakeFrames(int count)
        {
            var tex = new Texture2D(2, 2);
            art.Add(tex);
            var frames = new Sprite[count];
            for (int i = 0; i < count; i++) art.Add(frames[i] = Sprite.Create(tex, new Rect(0, 0, 2, 2), Vector2.zero));
            return frames;
        }

        private Fly NewFly(Vector3 position)
        {
            var go = New("Mosca (test)");
            go.transform.position = position;
            var fly = go.AddComponent<Fly>();   // añade su Health
            Call(fly, "Awake");
            Call(fly, "OnEnable");
            flies.Add(fly);
            registered.Add(fly);
            return fly;
        }

        /// <summary>Una mosca que entra y se posa en 'at' (ya apoyada en el suelo), con 'seconds' de estancia.</summary>
        private Fly LandedFly(Vector3 at, float seconds = 30f)
        {
            var fly = NewFly(at + Vector3.up * 3f);
            fly.Begin(at + Vector3.up * 3f, at, new List<Fly.Stop> { StopAt(at, seconds) });
            Assert.IsTrue(TickUntil(fly, () => fly.State == Fly.FlyState.Landed), "no ha llegado a posarse");
            return fly;
        }

        private AntBrain AddBrain(GameObject antGo)
        {
            var brain = antGo.AddComponent<AntBrain>();   // añade AntActuator, AntSensor y AntNeeds
            Call(antGo.GetComponent<AntNeeds>(), "Awake");
            Call(antGo.GetComponent<AntActuator>(), "Awake");
            Call(antGo.GetComponent<AntSensor>(), "Awake");
            Call(brain, "Awake");
            return brain;
        }

        private static void SetBrain(AntBrain brain, BrainGoal goal, ICombatant foe)
        {
            typeof(AntBrain).GetProperty("Goal").SetValue(brain, goal);
            typeof(AntBrain).GetField("foe", Private).SetValue(brain, foe);
        }

        private static BrainGoal? ChooseCombat(AntBrain brain) =>
            (BrainGoal?)typeof(AntBrain).GetMethod("ChooseCombatGoal", Private).Invoke(brain, null);

        private static Fly.Stop StopAt(Vector3 position, float seconds = 3f, int eggs = 0, int eats = 0) =>
            new Fly.Stop { Position = position, Seconds = seconds, Eggs = eggs, Eats = eats };

        private static bool TickUntil(Fly fly, System.Func<bool> done, float dt = 0.05f, int max = 5000)
        {
            for (int i = 0; i < max; i++)
            {
                if (done()) return true;
                fly.Tick(dt);
            }
            return done();
        }

        private static void Tick(Fly fly, float seconds)
        {
            for (float t = 0f; t < seconds; t += 0.05f) fly.Tick(0.05f);
        }

        private Room NewRoom(RoomType type, Vector3 position)
        {
            var data = ScriptableObject.CreateInstance<RoomData>();
            data.type = type;
            assets.Add(data);
            var go = New($"Sala {type} (test)");
            go.transform.position = position;
            var room = go.AddComponent<Room>();
            room.Data = data;
            Call(room, "OnEnable");
            room.CompleteBuild();
            rooms.Add(room);
            return room;
        }

        private Nursery NewNursery(out CasteData media)
        {
            var go = New("Guardería (test)");
            var nursery = go.AddComponent<Nursery>();
            Call(nursery, "Awake");   // añade BroodTransport y FlyEvent
            var transport = go.GetComponent<BroodTransport>();
            Set(transport, "logEvents", false);
            Call(transport, "Awake");

            media = ScriptableObject.CreateInstance<CasteData>();
            media.caste = CasteType.Media;
            media.foodCostToRaise = 6;
            assets.Add(media);
            Set(nursery, "castes", new List<CasteData> { media });
            return nursery;
        }

        private ResourceManager NewResources()
        {
            var rm = New("Recursos (test)").AddComponent<ResourceManager>();
            Call(rm, "Awake");
            return rm;
        }

        /// <summary>Hormiga de prueba: Ant + Health + AntCombatant, con o sin el gen Glándula ácida.</summary>
        private GameObject NewAnt(CasteType casteType, bool withAcid, float strength)
        {
            var go = New("Hormiga (test)");
            var health = go.AddComponent<Health>();
            health.Configure(10f);
            var ant = go.AddComponent<Ant>();
            var caste = ScriptableObject.CreateInstance<CasteData>();
            caste.caste = casteType;
            assets.Add(caste);
            ant.Caste = caste;
            ant.Stats.strength = strength;
            if (withAcid)
            {
                var gene = ScriptableObject.CreateInstance<GeneData>();
                gene.behaviorTag = AcidGland.Tag;
                assets.Add(gene);
                ant.Genes.Add(gene);
            }
            var combatant = go.AddComponent<AntCombatant>();
            Call(combatant, "Awake");
            Combatants.Register(combatant);
            registered.Add(combatant);
            return go;
        }

        private FakeCombatant Fighter(string name, CombatSide side, float maxHealth, Vector3 position, float strength = 1f)
        {
            var go = New(name);
            go.transform.position = position;
            go.AddComponent<Health>().Configure(maxHealth);
            var c = go.AddComponent<FakeCombatant>();
            c.side = side;
            c.strength = strength;
            Combatants.Register(c);
            registered.Add(c);
            return c;
        }

        private GameObject New(string name)
        {
            var go = new GameObject(name);
            created.Add(go);
            return go;
        }

        private static object Call(object target, string method, params object[] args) =>
            target.GetType().GetMethod(method, Private | BindingFlags.Public).Invoke(target, args.Length == 0 ? null : args);

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, Private).SetValue(target, value);

        private class FakeCombatant : MonoBehaviour, ICombatant
        {
            public CombatSide side;
            public float strength = 1f;
            public float Strength => strength;
            public float FirstHitMult => 1f;
            public Health Health => GetComponent<Health>();
            public bool IsAlive => Health != null && !Health.IsDead;
            public CombatSide Side => side;
        }
    }
}
