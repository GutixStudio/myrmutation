using System.Collections.Generic;
using System.Reflection;
using Myrmutation.Ants;
using Myrmutation.Building;
using Myrmutation.Core;
using Myrmutation.Core.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Myrmutation.Tests
{
    /// <summary>
    /// EditMode. Sala de la cueva de Naroa en dos capas (Guardería): fondo detrás de las hormigas, frente translúcido
    /// delante, el dibujo bajado 24 px para que su suelo (fila 168) caiga en el de la huella (las hormigas no suben:
    /// floorOffsetPx = 0), el túnel de la puerta bajo la boca de la cueva y los toques siguen llegando a hormigas y salas.
    /// Festín, Jardín de hongos y Despensa: su propio dibujo de una capa, bajado 4 px (suelo en la fila 188) o, la Despensa,
    /// 28 px (suelo en la 164).
    /// El suelo subido con rampa (floorOffsetPx, rampCells) se sigue probando para otras salas, subiéndolo a mano.
    /// Mapa por defecto de NestGrid, con las x contadas desde la columna del pozo (X): Guardería en (X(−25), 50), 21 × 12; fila de
    /// nodos y = 51; puertas en x = X(−25) y X(−5).
    /// </summary>
    public class RoomCaveTests
    {
        private const string AntPrefab = "Assets/_Project/Prefabs/Ants/Ant.prefab";
        private const string ObreraRig = "Assets/_Project/Data/Ants/ObreraRig.asset";
        private const string CaveBack = "sala_cueva_fondo", CaveFront = "sala_cueva_frente";
        private static readonly string[] CaveRooms = { "Room_Nursery" };
        private const int OwnArtOffsetPx = 4, OwnArtFloorRowPx = 188;
        private const int StorageArtOffsetPx = 28, StorageFloorRowPx = 164;   // la Despensa no está bajada en el PNG
        // Sitio libre del mapa por defecto para poner una sala de 21 × 12 de prueba (columnas 45–65, filas 15–26).
        private static readonly Vector2Int TestOrigin = new Vector2Int(45, 15);
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

        private const int FloorRowPx = 168;   // fila del dibujo (desde arriba, de 192) en la que acaba el suelo visible
        private const int Row = 51;
        private int DoorLeft => X(-25);

        // Columna del mapa inicial contada desde la del pozo: los tests siguen al pozo si cambia el ancho del mapa.
        private int X(int dx) => grid.MoundCenterX + dx;

        private GameObject go;
        private NestGrid grid;
        private GridNavigator nav;
        private RoomSpawner spawner;
        private readonly List<Object> created = new List<Object>();

        private float Lift => 24f / PixelArt.PPU;

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("Cueva (test)");
            grid = go.AddComponent<NestGrid>();
            Call(grid, "Reset");
            Call(grid, "Awake");
            nav = go.AddComponent<GridNavigator>();
            Call(nav, "Awake");
            Call(nav, "OnEnable");
            spawner = go.AddComponent<RoomSpawner>();
            Call(spawner, "OnEnable");
            Call(spawner, "Start");   // salas del mapa inicial, con sus RoomData y prefabs de verdad
        }

        [TearDown]
        public void TearDown()
        {
            Call(spawner, "OnDisable");
            Call(nav, "OnDisable");
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
            foreach (var room in Object.FindObjectsByType<Room>(FindObjectsSortMode.None)) Object.DestroyImmediate(room.gameObject);
            Object.DestroyImmediate(go);
            Room.All.Clear();
            typeof(NestGrid).GetProperty("Instance").SetValue(null, null);
            Navigation.Current = null;
        }

        // Suelo de los túneles en la fila de nodos de la Guardería: el de su puerta, que no sube.
        private float BaseY => nav.GroundPoint(new Vector2Int(DoorLeft, Row)).y;
        private float CenterX(int x) => grid.CellToWorld(new Vector2Int(x, Row)).x;
        private Room Nursery => RoomSpawner.RoomAt(grid.CellToWorld(new Vector2Int(X(-15), 55)));

        // Las salas de la cueva no suben el suelo; para probar la rampa de otras salas, se sube a mano el de la Guardería.
        private void LiftNurseryFloor() => nav.SetRoomFloorLift(new RectInt(X(-25), 50, 21, 12), Lift);

        private Room RoomAtCell(int x, int y) => RoomSpawner.RoomAt(grid.CellToWorld(new Vector2Int(x, y)));

        [Test]
        public void RoomAt_UsaLaHuellaReal_SinRedondearABloques()
        {
            // Guardería en y = 50 (no es múltiplo de 3): filas 50–61, no 48–59.
            var nursery = RoomAtCell(X(-15), 55);
            Assert.IsNotNull(nursery, "hay Guardería");
            Assert.AreSame(nursery, RoomAtCell(X(-15), 60), "penúltima fila de arriba");
            Assert.AreSame(nursery, RoomAtCell(X(-15), 61), "última fila de arriba");
            Assert.IsNull(RoomAtCell(X(-15), 49), "la fila de debajo no es suya");
            Assert.IsNull(RoomAtCell(X(-15), 48), "dos filas debajo no es suya");
            Assert.IsNull(RoomAtCell(X(-15), 62), "la fila de encima no es suya");

            // Despensa en y = 33 (filas 33–44) y Sala Real en y = 39 (27 × 15, filas 39–53): siguen igual.
            var storage = RoomAtCell(X(-15), 38);
            Assert.IsNotNull(storage, "hay Despensa");
            Assert.AreSame(storage, RoomAtCell(X(-15), 33), "Despensa, primera fila");
            Assert.AreSame(storage, RoomAtCell(X(-15), 44), "Despensa, última fila");
            Assert.IsNull(RoomAtCell(X(-15), 45), "encima de la Despensa");
            var royal = RoomAtCell(X(17), 45);
            Assert.IsNotNull(royal, "hay Sala Real");
            Assert.AreSame(royal, RoomAtCell(X(17), 39), "Sala Real, primera fila");
            Assert.AreSame(royal, RoomAtCell(X(17), 53), "Sala Real, última fila");
            Assert.IsNull(RoomAtCell(X(17), 54), "encima de la Sala Real");
        }

        [Test]
        public void Prefabs_FondoDetras_FrenteDelanteTranslucidoYSinCollider_ConservanSusHijos()
        {
            foreach (var name in CaveRooms)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/Rooms/{name}.prefab");
                var data = AssetDatabase.LoadAssetAtPath<RoomData>($"Assets/_Project/Data/Rooms/{name}.asset");
                Assert.AreEqual(0, data.floorOffsetPx, $"{name}: el suelo no sube (baja el dibujo)");
                Assert.AreEqual(CaveBack, data.sprite.name, $"{name}: RoomData.sprite");
                var art = prefab.transform.Find("Art").GetComponent<SpriteRenderer>();
                var front = prefab.transform.Find("Front").GetComponent<SpriteRenderer>();
                Assert.AreEqual(CaveBack, art.sprite.name, name);
                Assert.AreEqual(CaveFront, front.sprite.name, name);
                Assert.AreEqual(0.65f, front.color.a, 1e-4f, $"{name}: frente al 65 %");
                foreach (var sr in new[] { art, front })
                {
                    Assert.AreEqual(Vector3.one, sr.transform.localScale, $"{name}/{sr.name}: 1 px = 1 px");
                    Assert.AreEqual(new Vector2(0f, -Lift), (Vector2)(sr.bounds.min - prefab.transform.position),
                        $"{name}/{sr.name}: en la huella, bajado 24 px (la fila 168 en el borde de abajo)");
                    Assert.AreEqual(new Vector2(21 * 0.25f, 12 * 0.25f), (Vector2)sr.bounds.size, $"{name}/{sr.name}: 21 × 12");
                }
                Assert.Greater(art.sortingOrder, -10, "fondo encima de los túneles");
                Assert.Less(art.sortingOrder, 10, "fondo debajo de las hormigas");
                Assert.Greater(front.sortingOrder, 60, "frente encima de hormigas (10–59), arañas (60) y su cadáver (59)");
                Assert.Less(front.sortingOrder, 99, "frente debajo de MutationVisual (99/100), iconos de sala (150), burbuja (200) y modo Construcción (300)");
                Assert.AreEqual(0, prefab.GetComponentsInChildren<Collider2D>(true).Length, $"{name}: nada que intercepte toques");
                foreach (var child in new[] { "WorkPoint", "DoorLeft", "DoorRight" }) Assert.IsNotNull(prefab.transform.Find(child), $"{name}/{child}");
                Assert.IsNotNull(prefab.GetComponent<Room>(), name);
                // Lo que sobresale por debajo de la huella cae en el anillo de pared, que no se excava: no tapa túneles.
                Assert.GreaterOrEqual(art.bounds.min.y - prefab.transform.position.y, -NestGrid.RoomWallThickness * 0.25f,
                    $"{name}: el dibujo no pasa del anillo de pared");
            }
            var royal = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Rooms/Room_Royal.prefab");
            Assert.IsNull(royal.transform.Find("Front"), "la Sala Real no lleva la cueva");
            Assert.AreEqual(0, AssetDatabase.LoadAssetAtPath<RoomData>("Assets/_Project/Data/Rooms/Room_Royal.asset").floorOffsetPx, "Sala Real: suelo a 0");
        }

        [TestCase("Room_Feast", "room_feast", OwnArtOffsetPx)]
        [TestCase("Room_Fungus", "room_fungus", OwnArtOffsetPx)]
        [TestCase("Room_Storage", "room_storage", StorageArtOffsetPx)]
        public void Prefabs_SalasConDibujoPropio_DeUnaCapa_Bajadas(string name, string sprite, int offsetPx)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/Rooms/{name}.prefab");
            var data = AssetDatabase.LoadAssetAtPath<RoomData>($"Assets/_Project/Data/Rooms/{name}.asset");
            Assert.AreEqual(0, data.floorOffsetPx, $"{name}: el suelo no sube (baja el dibujo)");
            Assert.AreEqual(offsetPx, data.artOffsetPx, $"{name}: artOffsetPx");
            Assert.AreEqual(sprite, data.sprite.name, $"{name}: RoomData.sprite");
            var art = prefab.transform.Find("Art").GetComponent<SpriteRenderer>();
            Assert.AreEqual(sprite, art.sprite.name, name);
            Assert.IsNull(prefab.transform.Find("Front"), $"{name}: sin capa delantera");
            Assert.AreEqual(1, prefab.GetComponentsInChildren<SpriteRenderer>(true).Length, $"{name}: una sola capa");
            Assert.AreEqual(Vector3.one, art.transform.localScale, $"{name}: 1 px = 1 px");
            Assert.AreEqual(new Vector2(0f, -offsetPx / (float)PixelArt.PPU), (Vector2)(art.bounds.min - prefab.transform.position),
                $"{name}: en la huella, bajado {offsetPx} px (su suelo dibujado en el borde de abajo)");
            Assert.AreEqual(new Vector2(21 * 0.25f, 12 * 0.25f), (Vector2)art.bounds.size, $"{name}: 21 × 12");
            Assert.GreaterOrEqual(art.bounds.min.y - prefab.transform.position.y, -NestGrid.RoomWallThickness * 0.25f,
                $"{name}: el dibujo no pasa del anillo de pared");
            Assert.Greater(art.sortingOrder, -10, "encima de los túneles");
            Assert.Less(art.sortingOrder, 10, "debajo de las hormigas");
            Assert.AreEqual(0, prefab.GetComponentsInChildren<Collider2D>(true).Length, $"{name}: nada que intercepte toques");
            foreach (var child in new[] { "WorkPoint", "DoorLeft", "DoorRight" }) Assert.IsNotNull(prefab.transform.Find(child), $"{name}/{child}");
            Assert.IsNotNull(prefab.GetComponent<Room>(), name);
            foreach (var cave in CaveRooms)
                Assert.AreEqual(24, AssetDatabase.LoadAssetAtPath<RoomData>($"Assets/_Project/Data/Rooms/{cave}.asset").artOffsetPx, $"{cave}: artOffsetPx");
        }

        // Festín, Hongos y Despensa excavados en TestOrigin con un túnel en cada zona de acceso: de un túnel al otro, cruzando la
        // sala por sus dos puertas, la ruta va llana a la altura del túnel.
        [TestCase("Room_Feast")]
        [TestCase("Room_Fungus")]
        [TestCase("Room_Storage")]
        public void Puertas_ConectanConElTunel_Llano(string name)
        {
            var room = SpawnAtTestOrigin(name);
            int row = TestOrigin.y + 1, left = TestOrigin.x, right = TestOrigin.x + 20;
            foreach (var c in new RectInt(left - 3, TestOrigin.y, 3, 3).allPositionsWithin) grid.Set(c, CellType.Dug);
            foreach (var c in new RectInt(right + 1, TestOrigin.y, 3, 3).allPositionsWithin) grid.Set(c, CellType.Dug);

            float tunnel = nav.GroundPoint(new Vector2Int(left - 2, row)).y;
            Assert.AreEqual(tunnel, room.WorkPosition.y, 1e-4f, "WorkPosition a la altura del túnel");
            var path = new List<Vector3>();
            Assert.IsTrue(nav.TryGetPath(grid.CellToWorld(new Vector2Int(left - 2, row)), nav.GroundPoint(new Vector2Int(right + 2, row)), path),
                "del túnel izquierdo al derecho, por las dos puertas");
            foreach (var p in path) Assert.AreEqual(tunnel, p.y, 1e-4f, $"{p}: llano, sin rampa");
            Assert.Greater(path[path.Count - 1].x, CenterX(right), "llega al túnel derecho");
        }

        private Room SpawnAtTestOrigin(string name)
        {
            var data = AssetDatabase.LoadAssetAtPath<RoomData>($"Assets/_Project/Data/Rooms/{name}.asset");
            foreach (var c in new RectInt(TestOrigin, data.footprint).allPositionsWithin) grid.Set(c, CellType.Room);
            return spawner.Spawn(data, TestOrigin, false);
        }

        // AntSpread decide si una hormiga está en la puerta comparando su altura con la de WorkPosition (que sube con el suelo)
        // con una tolerancia fija: el túnel junto a la puerta se queda abajo, así que el suelo no puede subir más que eso.
        [Test]
        public void FloorOffset_NoPasaDeLaToleranciaDePuertaDeAntSpread()
        {
            float tolerance = (float)typeof(AntSpread).GetField("FloorTolerance", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            foreach (string guid in AssetDatabase.FindAssets("t:RoomData", new[] { "Assets/_Project/Data/Rooms" }))
            {
                var data = AssetDatabase.LoadAssetAtPath<RoomData>(AssetDatabase.GUIDToAssetPath(guid));
                float lift = data.floorOffsetPx / (float)PixelArt.PPU;
                Assert.LessOrEqual(lift, tolerance,
                    $"{data.name}: floorOffsetPx = {data.floorOffsetPx} px ({lift:0.###} u) supera la tolerancia de altura de AntSpread " +
                    $"({tolerance} u). AntSpread.IsInDoorway e IsInside comparan la altura de la hormiga con la de WorkPosition, que sube " +
                    "con el suelo, mientras el túnel de la puerta se queda abajo: las hormigas paradas en la puerta dejarían de apartarse. " +
                    "Baja floorOffsetPx o sube AntSpread.FloorTolerance (área B).");
            }
        }

        // Con el dibujo bajado, la cueva no sube el suelo: WorkPosition y toda la fila de nodos a la altura de los túneles, y una
        // ruta del túnel al centro de la sala va llana, sin rampa.
        [Test]
        public void Suelo_SinSubir_NiRampa_EnLasSalasDeLaCueva()
        {
            Assert.IsNotNull(Nursery, "Guardería del mapa inicial");
            Assert.AreEqual(BaseY, Nursery.WorkPosition.y, 1e-4f, "WorkPosition a la altura de los túneles");
            for (int x = DoorLeft; x <= X(-5); x++)
                Assert.AreEqual(BaseY, nav.GroundPoint(new Vector2Int(x, Row)).y, 1e-4f, $"x = {x}: sin subir");

            foreach (var c in new RectInt(X(-28), 50, 3, 3).allPositionsWithin) grid.Set(c, CellType.Dug);   // zona de acceso
            var path = new List<Vector3>();
            Assert.IsTrue(nav.TryGetPath(grid.CellToWorld(new Vector2Int(X(-27), Row)), Nursery.WorkPosition, path));
            foreach (var p in path) Assert.AreEqual(BaseY, p.y, 1e-4f, $"{p}: llano, sin rampa");

            // Mapa inicial: bajo la Guardería (y 50) y la Despensa (y 33) las 2 filas del anillo están sin excavar.
            foreach (int y0 in new[] { 50, 33 })
                for (int y = y0 - NestGrid.RoomWallThickness; y < y0; y++)
                    for (int x = X(-25); x <= X(-5); x++)
                        Assert.AreEqual(CellType.Solid, grid.Get(new Vector2Int(x, y)), $"anillo bajo la sala ({x}, {y})");

            var royal = RoomSpawner.RoomAt(grid.CellToWorld(new Vector2Int(X(17), 45)));
            Assert.AreEqual(RoomType.Royal, royal.Data.type);
            var royalNode = new Vector2Int(X(17), 40);
            Assert.AreEqual((grid.CellToWorld(royalNode) + Vector3.down * 0.2f).y, nav.GroundPoint(royalNode).y, 1e-4f, "Sala Real sin subir");
        }

        // Los pies de la obrera (fila opaca más baja de las patas de delante, en los 4 fotogramas del rig) en el suelo de la huella,
        // que con el dibujo bajado es la fila 168 del dibujo en la cueva, la 188 en el Festín y Hongos y la 164 en la Despensa.
        [TestCase("Room_Nursery", FloorRowPx)]
        [TestCase("Room_Feast", OwnArtFloorRowPx)]
        [TestCase("Room_Fungus", OwnArtFloorRowPx)]
        [TestCase("Room_Storage", StorageFloorRowPx)]
        public void Pies_EnElSueloDeLaHuella_YEnLaFilaDelSueloDibujado_EnLosCuatroFotogramas(string name, int floorRowPx)
        {
            var room = name == "Room_Nursery" ? Nursery : SpawnAtTestOrigin(name);
            var ant = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AntPrefab));
            created.Add(ant);
            ant.transform.position = room.WorkPosition;
            var visual = ant.GetComponent<AntVisual>();
            typeof(AntVisual).GetField("workerRig", Flags).SetValue(visual, AssetDatabase.LoadAssetAtPath<AntRig>(ObreraRig));
            Call(visual, "Awake");
            Call(visual, "Start");
            Call(visual, "LateUpdate");
            Assert.IsNotNull(visual.Rig, "la obrera usa ObreraRig");

            float floor = room.transform.position.y;   // borde de abajo de la huella
            float artTop = room.transform.Find("Art").GetComponent<SpriteRenderer>().bounds.max.y;
            var legs = ant.transform.Find("Visual/Layers/Legs").GetComponent<SpriteRenderer>();
            var lowest = typeof(PixelArtTests).GetMethod("LowestOpaqueRow", BindingFlags.Static | BindingFlags.NonPublic);
            var frames = (Sprite[])typeof(AntVisual).GetField("legFrames", Flags).GetValue(visual);
            Assert.AreEqual(4, frames.Length, "4 fotogramas del rig");
            foreach (var frame in frames)
            {
                float canvasBottom = legs.transform.position.y - frame.pivot.y / PixelArt.PPU;
                float feet = canvasBottom + (int)lowest.Invoke(null, new object[] { frame }) / (float)PixelArt.PPU;
                Assert.AreEqual(0f, (feet - floor) * PixelArt.PPU, 0.5f, $"{frame.name}: px sobre el suelo de la huella");
                Assert.AreEqual(floorRowPx, (artTop - feet) * PixelArt.PPU, 0.5f, $"{frame.name}: fila del dibujo de la sala");
            }
        }

        // Sala con el suelo subido (no las de la cueva; la Guardería, subida a mano). De un túnel a la puerta izquierda y dentro:
        // abajo hasta la puerta, rampa lineal en 2 casillas y llano arriba. Sin saltos: ningún tramo más empinado que la rampa,
        // nunca baja, ni por debajo del suelo del túnel ni por encima del de la sala.
        [Test]
        public void SueloSubido_RutaEnRampaDe2CasillasDesdeLaPuerta_SinSaltos()
        {
            LiftNurseryFloor();
            foreach (var c in new RectInt(X(-28), 50, 3, 3).allPositionsWithin) grid.Set(c, CellType.Dug);   // zona de acceso
            var goal = new Vector2Int(X(-15), Row);
            var path = new List<Vector3>();
            Assert.IsTrue(nav.TryGetPath(grid.CellToWorld(new Vector2Int(X(-27), Row)), nav.GroundPoint(goal), path));
            Assert.Less(Vector3.Distance(path[path.Count - 1], nav.GroundPoint(goal)), 1e-5f, "acaba en GroundPoint, subido");

            float slope = Lift / (2 * grid.CellSize), eps = 1e-4f;
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 a = path[i - 1], b = path[i];
                Assert.GreaterOrEqual(b.y, a.y - eps, $"tramo {i}: no baja");
                Assert.LessOrEqual(b.y - a.y, Mathf.Abs(b.x - a.x) * slope + eps, $"tramo {i}: ni un salto ni más empinado que la rampa");
                Assert.GreaterOrEqual(b.y, BaseY - eps, $"punto {i}: no por debajo del túnel");
                Assert.LessOrEqual(b.y, BaseY + Lift + eps, $"punto {i}: no por encima de la sala");
            }
            Assert.AreEqual(BaseY, HeightAt(path, CenterX(DoorLeft)), 2f / PixelArt.PPU, "en la puerta, abajo (la esquina de la rampa queda redondeada ~1 px)");
            Assert.AreEqual(BaseY + Lift / 2f, HeightAt(path, CenterX(DoorLeft + 1)), 1f / PixelArt.PPU, "a 1 casilla, a media rampa");
            Assert.AreEqual(BaseY + Lift, HeightAt(path, CenterX(DoorLeft + 2)), 1f / PixelArt.PPU, "a 2 casillas, arriba (esquina redondeada)");
            for (int x = DoorLeft + 3; x <= goal.x; x++)
                Assert.AreEqual(BaseY + Lift, HeightAt(path, CenterX(x)), 1e-3f, $"x = {x}: arriba, llano");

            // Ninguna hormiga que la recorra cuenta como fuera del suelo (no la recolocaría GridNavigator).
            for (int i = 1; i < path.Count; i++)
                for (int s = 0; s <= 10; s++)
                {
                    Vector3 p = Vector3.Lerp(path[i - 1], path[i], s / 10f);
                    Assert.IsFalse(nav.OffRoomFloor(p, out _), $"tramo {i}, {p}");
                }
        }

        // Regla del pixel art: la hormiga va recta en la rampa de la sala (y en cualquier cuesta); solo gira en los pozos verticales.
        [Test]
        public void Rampa_LaHormigaVaRecta_SoloGiraEnLosPozos()
        {
            LiftNurseryFloor();
            foreach (var c in new RectInt(X(-28), 50, 3, 3).allPositionsWithin) grid.Set(c, CellType.Dug);
            var path = new List<Vector3>();
            Assert.IsTrue(nav.TryGetPath(grid.CellToWorld(new Vector2Int(X(-27), Row)), nav.GroundPoint(new Vector2Int(X(-15), Row)), path));

            var ant = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AntPrefab));
            created.Add(ant);
            var actuator = ant.GetComponent<AntActuator>();
            Call(actuator, "Awake");
            var face = typeof(AntActuator).GetMethod("Face", Flags);
            var target = typeof(AntActuator).GetField("targetAngle", Flags);
            var visual = ant.transform.Find("Visual");
            int ramp = 0;
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 d = path[i] - path[i - 1];
                if (Mathf.Abs(d.y) > 1e-4f) ramp++;
                face.Invoke(actuator, new object[] { d });
                Assert.AreEqual(0f, (float)target.GetValue(actuator), $"tramo {i} ({d}): recta");
            }
            Assert.Greater(ramp, 0, "la ruta tiene tramos en cuesta (la rampa)");
            ant.transform.position = path[0];
            actuator.MoveAlong(path.ToArray());
            for (int f = 0; f < 50; f++) Call(actuator, "Update");
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, visual.localEulerAngles.z), 1e-3f, "el dibujo no gira en la rampa");

            face.Invoke(actuator, new object[] { Vector3.up });
            Assert.AreEqual(90f, Mathf.Abs((float)target.GetValue(actuator)), 1e-3f, "en un pozo vertical sí gira, a 90°");
            face.Invoke(actuator, new object[] { new Vector3(0.1f, -1f, 0f) });
            Assert.AreEqual(90f, Mathf.Abs((float)target.GetValue(actuator)), 1e-3f, "casi vertical (6°): pozo, a 90° justos");
        }

        // Puerta derecha de la Guardería (x = X(−5)) con el túnel al pozo (x X(−4)..X(−2), y 50–52): para el dibujo, la puerta y la casilla
        // de dentro junto a ella son túnel (sigue por debajo de la cueva hasta su boca), pero siguen siendo Room y la navegación no cambia.
        [Test]
        public void Puerta_ElTunelSigueBajoLaCueva_SoloEnElDibujo()
        {
            var nodesBefore = new List<bool>();
            for (int y = 50; y <= 53; y++)
                for (int x = X(-9); x <= X(-5); x++) nodesBefore.Add(nav.IsNode(new Vector2Int(x, y)));

            var renderer = go.AddComponent<NestRenderer>();
            typeof(NestRenderer).GetField("nest", Flags).SetValue(renderer, grid);
            var isHollow = typeof(NestRenderer).GetMethod("IsHollow", Flags);
            bool Hollow(int x, int y) => (bool)isHollow.Invoke(renderer, new object[] { x, y });
            for (int y = 50; y <= 52; y++)
            {
                Assert.IsTrue(Hollow(X(-5), y), $"puerta ({X(-5)}, {y})");
                Assert.IsTrue(Hollow(X(-6), y), $"1 casilla dentro ({X(-6)}, {y})");
                Assert.IsFalse(Hollow(X(-7), y), $"2 casillas dentro ({X(-7)}, {y}): ya no");
            }
            Assert.IsFalse(Hollow(X(-6), 53), "encima de las 3 filas de la puerta, no");
            Assert.IsFalse(Hollow(X(-24), 51), "puerta izquierda sin túnel, no");

            for (int x = X(-7); x <= X(-5); x++) Assert.AreEqual(CellType.Room, grid.Get(new Vector2Int(x, 51)), "sigue siendo Room");
            int i = 0;
            for (int y = 50; y <= 53; y++)
                for (int x = X(-9); x <= X(-5); x++, i++)
                    Assert.AreEqual(nodesBefore[i], nav.IsNode(new Vector2Int(x, y)), $"nodo ({x}, {y}) sin cambios");
            Assert.IsTrue(nav.IsNode(new Vector2Int(X(-6), Row)) && !nav.IsNode(new Vector2Int(X(-6), 50)) && !nav.IsNode(new Vector2Int(X(-6), 52)),
                "en la sala solo se anda por su fila de suelo");
        }

        [Test]
        public void OffRoomFloor_YRoomDug_LlevanAlSueloSubido()
        {
            LiftNurseryFloor();
            Vector3 lifted = nav.GroundPoint(new Vector2Int(X(-16), Row));
            Assert.IsFalse(nav.OffRoomFloor(lifted, out _), "en el suelo dibujado");
            Assert.IsTrue(nav.OffRoomFloor(new Vector3(lifted.x, BaseY, 0f), out var floor), "a la altura de antes, fuera del suelo");
            Assert.AreEqual(lifted.y, floor.y, 1e-4f, "lo devuelve al suelo dibujado");
            Assert.IsFalse(nav.OffRoomFloor(new Vector3(CenterX(DoorLeft + 1), BaseY + Lift / 2f, 0f), out _), "en la rampa");
            Assert.IsTrue(nav.Nearest(lifted, out var node) && node == new Vector2Int(X(-16), Row), "Nearest del suelo subido es su nodo");

            // Sala recién excavada con suelo dibujado: la hormiga que estaba dentro, a la altura del borde de abajo, sube a él.
            var rect = new RectInt(X(14), 60, 21, 12);
            foreach (var c in rect.allPositionsWithin) grid.Set(c, CellType.Room);   // como TryFinishRoom
            var data = ScriptableObject.CreateInstance<RoomData>();
            created.Add(data);
            data.footprint = new Vector2Int(21, 12);
            data.floorOffsetPx = 24;
            data.prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Rooms/Room_Nursery.prefab");
            var ant = new GameObject("Ant (test)").AddComponent<Ant>();
            created.Add(ant.gameObject);
            Vector3 before = nav.GroundPoint(new Vector2Int(X(24), 61));
            ant.transform.position = before;
            Ant.All.Add(ant);   // fuera del modo Play no se llama a su OnEnable
            Room room = null;
            System.Action<RoomBuilt> onBuilt = e => room = e.Room;
            EventBus.Subscribe(onBuilt);
            try { EventBus.Publish(new RoomDug(data, rect.position)); }
            finally { Ant.All.Remove(ant); EventBus.Unsubscribe(onBuilt); }

            Assert.AreEqual(before.y + Lift, ant.transform.position.y, 1e-4f, "subida al suelo dibujado");
            Assert.AreEqual(nav.GroundPoint(new Vector2Int(X(24), 61)).y, room.WorkPosition.y, 1e-4f, "WorkPosition en el suelo dibujado");
            Assert.AreSame(room, RoomSpawner.RoomAt(ant.transform.position), "RoomAt sigue dando la sala");
        }

        // Toques con el frente encima: AntSelection y RoomPanelUI eligen por posición (sin colliders), así que tocar la hormiga la
        // encuentra y tocar la sala lejos de hormigas da la sala sin hormigas debajo (RoomPanelUI abre su panel).
        [Test]
        public void Toques_LaHormigaSeSelecciona_YLaSalaFueraDeHormigasAbreSuPanel()
        {
            var room = Nursery;
            Assert.AreEqual(0, room.GetComponentsInChildren<Collider2D>(true).Length, "el frente no intercepta toques");
            var front = room.transform.Find("Front").GetComponent<SpriteRenderer>();

            var ant = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AntPrefab));
            created.Add(ant);
            ant.transform.position = room.WorkPosition;
            var visual = ant.GetComponent<AntVisual>();
            Call(visual, "Awake");
            Call(visual, "Start");
            var selectionGo = new GameObject("Selección (test)");
            created.Add(selectionGo);
            var selection = selectionGo.AddComponent<AntSelection>();

            Ant.All.Add(ant.GetComponent<Ant>());
            try
            {
                Vector2 onAnt = ant.transform.Find("Visual").position;
                Assert.IsTrue(front.bounds.Contains(new Vector3(onAnt.x, onAnt.y, front.bounds.center.z)), "la hormiga está bajo el frente");
                CollectionAssert.Contains(selection.AntsAt(onAnt), ant.GetComponent<Ant>(), "tocar la hormiga la selecciona");

                Vector2 onRoom = grid.CellToWorld(new Vector2Int(X(-10), 58));
                Assert.AreEqual(0, selection.AntsAt(onRoom).Count, "lejos de la hormiga");
                Assert.AreSame(room, RoomSpawner.RoomAt(onRoom), "tocar la sala da la sala");
            }
            finally { Ant.All.Remove(ant.GetComponent<Ant>()); }
        }

        // Altura de la ruta en una x (interpolando en el tramo que la contiene).
        private static float HeightAt(List<Vector3> path, float x)
        {
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 a = path[i - 1], b = path[i];
                if ((x - a.x) * (x - b.x) > 0f) continue;
                return Mathf.Abs(b.x - a.x) < 1e-6f ? Mathf.Max(a.y, b.y) : Mathf.Lerp(a.y, b.y, (x - a.x) / (b.x - a.x));
            }
            Assert.Fail($"la ruta no pasa por x = {x}");
            return 0f;
        }

        private static void Call(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(target, null);
    }
}
