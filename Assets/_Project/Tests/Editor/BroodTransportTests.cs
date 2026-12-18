using System.Collections.Generic;
using System.Reflection;
using Myrmutation.Ants;
using Myrmutation.Building;
using Myrmutation.Colony;
using Myrmutation.Core;
using Myrmutation.Core.Data;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Myrmutation.Tests
{
    /// <summary>
    /// EditMode. B12 · Crías físicas: el huevo que pone la reina lo lleva una obrera a la Guardería (BroodTransport).
    /// Sin navegador la ruta es una línea recta y fuera del modo Play las hormigas no andan solas: se las coloca a mano en
    /// su destino y se llama a Tick(dt). Awake/OnEnable se llaman a mano y Ant.All / Room.All se rellenan aquí.
    /// </summary>
    public class BroodTransportTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly List<GameObject> created = new List<GameObject>();
        private readonly List<Room> rooms = new List<Room>();
        private readonly List<ScriptableObject> assets = new List<ScriptableObject>();

        private Nursery nursery;
        private BroodTransport transport;
        private Room nurseryRoom;
        private Room storageRoom;
        private CasteData media;

        private static readonly Vector3 RoyalPos = Vector3.zero;
        private static readonly Vector3 NurseryPos = new Vector3(5f, 0f, 0f);

        [SetUp]
        public void SetUp()
        {
            Ant.All.Clear();
            Navigation.Current = null;   // línea recta
            Room.All.RemoveAll(r => r == null);   // salas que dejaron otros tests

            var go = New("Guardería (test)");
            nursery = go.AddComponent<Nursery>();
            Call(nursery, "Awake");                       // añade BroodTransport
            transport = go.GetComponent<BroodTransport>();
            Assert.IsNotNull(transport, "la Guardería se añade su transporte de huevos");
            Set(transport, "logEvents", false);
            Call(transport, "Awake");

            nurseryRoom = NewRoom(RoomType.Nursery, NurseryPos);
            storageRoom = NewRoom(RoomType.Storage, new Vector3(-5f, 0f, 0f));

            media = ScriptableObject.CreateInstance<CasteData>();
            media.caste = CasteType.Media;
            assets.Add(media);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var r in rooms) if (r != null) Call(r, "OnDisable");
            rooms.Clear();
            foreach (var go in created) if (go != null) Object.DestroyImmediate(go);
            created.Clear();
            foreach (var a in assets) if (a != null) Object.DestroyImmediate(a);
            assets.Clear();
            Ant.All.Clear();
        }

        // ================= QUIÉN LO LLEVA =================

        [Test]
        public void ConObreraEnLaGuarderia_LoLlevaElla_ASuPaso()
        {
            var worker = NewAnt(new Vector3(-1f, 0f, 0f), nurseryRoom);
            var free = NewAnt(new Vector3(0.1f, 0f, 0f));   // más cerca, pero sin sala
            var egg = LayEgg();

            Tick(0.1f);
            Assert.AreSame(worker, egg.Carrier, "va la de la Guardería aunque haya una libre más cerca");
            Assert.AreEqual(1f, egg.SpeedScale, 1e-5f, "a su paso");
            Assert.IsTrue(Brain(worker).IsSuspended, "mientras lo lleva, su cerebro no manda");
            Assert.IsFalse(Brain(free).IsSuspended, "la otra sigue a lo suyo");

            Arrive(worker);   // llega al huevo y lo coge
            Tick(0.1f);
            Assert.AreEqual(BroodTransport.EggPhase.Carrying, egg.Phase, "lo lleva encima");

            Arrive(worker);   // llega a la Guardería
            Tick(0.1f);
            AssertDelivered(1);
            Assert.IsFalse(Brain(worker).IsSuspended, "al dejarlo vuelve a lo suyo");
        }

        [Test]
        public void SinObrerasEnLaGuarderia_LoLlevaUnaLibre_MasDespacio()
        {
            var free = NewAnt(new Vector3(-1f, 0f, 0f));
            var egg = LayEgg();

            Tick(0.1f);
            Assert.AreSame(free, egg.Carrier, "sin obreras en la Guardería, una libre");
            Assert.Less(egg.SpeedScale, 1f, "más despacio");

            Arrive(free); Tick(0.1f);
            Arrive(free); Tick(0.1f);
            AssertDelivered(1);
        }

        [Test]
        public void ObreraDeOtraSala_NoLoLleva()
        {
            NewAnt(new Vector3(0.1f, 0f, 0f), storageRoom);
            var egg = LayEgg();

            Tick(0.6f);
            Assert.IsNull(egg.Carrier, "la de la Despensa sigue en lo suyo");
            Assert.AreEqual(BroodTransport.EggPhase.Waiting, egg.Phase, "el huevo espera en la Sala Real");
        }

        [Test]
        public void ConHambre_NoLoLleva()
        {
            var hungry = NewAnt(new Vector3(0.1f, 0f, 0f), nurseryRoom);
            hungry.GetComponent<AntNeeds>().SetHungerForTesting(0.9f);
            var egg = LayEgg();

            Tick(0.6f);
            Assert.IsNull(egg.Carrier, "primero tiene que comer");
        }

        [Test]
        public void SinNadieQueLoLleve_PasaSoloALaGuarderia_NuncaSeBloquea()
        {
            var egg = LayEgg();
            Tick(10f);
            Assert.AreEqual(BroodTransport.EggPhase.Waiting, egg.Phase, "al principio espera a una obrera");
            Assert.AreEqual(0, nursery.AllBrood.Count);

            Tick(100f);
            AssertDelivered(1);
        }

        // ================= MUERTE EN EL CAMINO =================

        [Test]
        public void MuereEnElCamino_ElHuevoCaeDondeEstabaYOtraLoRecoge()
        {
            var first = NewAnt(RoyalPos, nurseryRoom);
            var egg = LayEgg();
            Tick(0.1f);                                   // está al lado: lo coge ya
            Assert.AreEqual(BroodTransport.EggPhase.Carrying, egg.Phase);

            first.transform.position = new Vector3(2f, 0f, 0f);   // a medio camino
            Tick(0.1f);
            Ant.All.Remove(first);
            Object.DestroyImmediate(first.gameObject);
            Tick(0.1f);

            Assert.AreEqual(BroodTransport.EggPhase.Waiting, egg.Phase, "el huevo se cae");
            Assert.IsNotNull(egg.View, "y no se pierde");
            Assert.AreEqual(2f, egg.View.transform.position.x, 0.2f, "donde estaba la obrera");
            Assert.AreEqual(1, transport.InTransit);
            Assert.AreEqual(1, nursery.Incoming, "su hueco sigue reservado");

            var second = NewAnt(new Vector3(2.1f, 0f, 0f), nurseryRoom);
            Tick(0.6f);
            Assert.AreSame(second, egg.Carrier, "otra lo recoge");
            Arrive(second); Tick(0.1f);
            AssertDelivered(1);
        }

        [Test]
        public void ConVariosHuevosYObreras_NoSePierdeNinguno()
        {
            NewAnt(new Vector3(-1f, 0f, 0f), nurseryRoom);
            NewAnt(new Vector3(-2f, 0f, 0f));
            for (int i = 0; i < 3; i++) LayEgg();

            for (int step = 0; step < 30 && transport.InTransit > 0; step++)
            {
                Tick(0.6f);
                foreach (var e in transport.Eggs)
                    if (e.Carrier != null) Arrive(e.Carrier);
                Assert.AreEqual(3, nursery.AllBrood.Count + transport.InTransit, "ninguno desaparece por el camino");
            }
            AssertDelivered(3);
        }

        // ================= HUECOS DE LA GUARDERÍA =================

        [Test]
        public void LosHuevosEncargados_OcupanSuHuecoEnLaGuarderia()
        {
            for (int i = 0; i < nursery.Capacity; i++) nursery.Reserve();
            Assert.IsFalse(nursery.HasSpace, "encargados o de camino también cuentan");
            Assert.IsNotNull(nursery.AddEgg(media, reserved: true), "el que tenía hueco reservado entra");
            Assert.IsFalse(nursery.HasSpace);
            Assert.IsNull(nursery.AddEgg(), "uno sin reservar no cabe");
        }

        [Test]
        public void HuevoConCasta_NoEsperaComida()
        {
            var brood = nursery.AddEgg(media);
            Assert.IsTrue(brood.IsFed, "la casta se pagó al encargarlo");
            Assert.IsFalse(brood.NeedsFood);
        }

        // ================= AYUDAS =================

        private BroodTransport.Egg LayEgg()
        {
            nursery.Reserve();   // como Queen.OrderEgg
            transport.Lay(media, RoyalPos);
            var eggs = transport.Eggs;
            return eggs[eggs.Count - 1];
        }

        private void Tick(float dt) => Call(transport, "Tick", dt);

        // Fuera del modo Play no anda sola: la ponemos en su destino.
        private static void Arrive(Ant ant) => ant.transform.position = ant.GetComponent<AntActuator>().Destination;

        private void AssertDelivered(int count)
        {
            Assert.AreEqual(0, transport.InTransit, "no queda ningún huevo fuera");
            Assert.AreEqual(count, nursery.AllBrood.Count, "están en la Guardería");
            Assert.AreEqual(0, nursery.Incoming, "sin huecos reservados de más");
            foreach (var b in nursery.AllBrood) Assert.AreSame(media, b.Caste, "con la casta elegida");
        }

        private static IAntBrain Brain(Ant ant) => ant.GetComponent<IAntBrain>();

        private Ant NewAnt(Vector3 position, Room assigned = null)
        {
            var go = New("Ant (test)");
            go.transform.position = position;
            var ant = go.AddComponent<Ant>();
            go.AddComponent<AntBrain>();   // añade AntActuator, AntSensor y AntNeeds
            Call(ant, "Awake");
            Call(go.GetComponent<AntNeeds>(), "Awake");
            Call(go.GetComponent<AntActuator>(), "Awake");
            Call(go.GetComponent<AntSensor>(), "Awake");
            Call(go.GetComponent<AntBrain>(), "Awake");
            ant.Name = "Prueba";
            ant.AssignedRoom = assigned;
            Ant.All.Add(ant);
            return ant;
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
    }
}
