using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using Myrmutation.Building;
using NUnit.Framework;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace Myrmutation.Tests
{
    /// <summary>
    /// EditMode (Window → General → Test Runner). Unity no llama a Awake ni a OnEnable fuera de Play,
    /// así que se llaman por reflexión. Los túneles se pintan en la esquina inferior izquierda
    /// (x, y &lt; 30), que en el mapa inicial es tierra sin excavar (debajo de la Despensa y de su pared).
    /// </summary>
    public class GridNavigatorTests
    {
        private GameObject go;
        private NestGrid grid;
        private GridNavigator nav;
        private readonly List<Vector3> path = new List<Vector3>();

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("GridNavigator (test)");
            grid = go.AddComponent<NestGrid>();
            Call(grid, "Reset");   // RoomData de las salas iniciales
            Call(grid, "Awake");
            nav = go.AddComponent<GridNavigator>();
            Call(nav, "OnEnable");
        }

        [TearDown]
        public void TearDown()
        {
            Call(nav, "OnDisable");
            Object.DestroyImmediate(go);
            typeof(NestGrid).GetProperty("Instance").SetValue(null, null);
        }

        [Test]
        public void SalaEnObras_SoloSeAndaPorSuSuelo_YAlCancelarlaEsTunel()
        {
            var rect = new RectInt(6, 6, 21, 12);   // huella x 6–26, y 6–17
            Dig(new RectInt(3, 6, 27, 6));          // sus 6 filas de abajo y las dos zonas de acceso (x 3–5 y 27–29)
            Dig(new RectInt(27, 12, 3, 20));        // pozo desde la zona de acceso derecha
            nav.SetRoomPlan(rect, true);

            for (int x = 6; x <= 26; x++)
            {
                Assert.IsTrue(nav.IsNode(new Vector2Int(x, 7)), $"suelo ({x}, 7)");
                for (int y = 8; y <= 10; y++) Assert.IsFalse(nav.IsNode(new Vector2Int(x, y)), $"({x}, {y})");
            }

            Assert.IsTrue(nav.TryGetPath(At(28, 25), At(10, 10), path));
            Assert.AreEqual(nav.GroundPoint(new Vector2Int(10, 7)), path[path.Count - 1], "acaba en el suelo, debajo del destino");
            AssertOnRoomFloor(path);
            Assert.IsTrue(nav.TryGetPath(At(4, 7), At(28, 25), path), "de puerta a puerta y por el pozo");
            AssertOnRoomFloor(path);

            nav.SetRoomPlan(rect, false);
            Assert.IsTrue(nav.IsNode(new Vector2Int(10, 9)), "cancelada: lo excavado es túnel normal");
        }

        [Test]
        public void TunelDiagonalDelPincelDaRutaDeExtremoAExtremo()
        {
            Paint(new Vector2Int(6, 6), new Vector2Int(30, 30));
            Assert.IsTrue(nav.TryGetPath(At(6, 6), At(30, 30), path));
            Assert.Less(Vector3.Distance(path[path.Count - 1], At(30, 30)), 1f);
        }

        [Test]
        public void TensadoDeUnaDiagonalRectaDejaComoMucho3Puntos()
        {
            Paint(new Vector2Int(6, 6), new Vector2Int(30, 30));
            Assert.IsTrue(nav.TryGetPath(At(6, 6), At(30, 30), path, GridNavigator.PathStage.Pulled));
            Assert.LessOrEqual(path.Count, 3);
        }

        [Test]
        public void PuntosTensadosCaenEnNodos()
        {
            Paint(new Vector2Int(6, 6), new Vector2Int(20, 20));
            Paint(new Vector2Int(20, 20), new Vector2Int(32, 12));
            Assert.IsTrue(nav.TryGetPath(At(6, 6), At(32, 12), path, GridNavigator.PathStage.Pulled));
            foreach (var p in path) Assert.IsTrue(nav.IsNode(grid.WorldToCell(p)), $"{p} no cae en un nodo");
        }

        [Test]
        public void ChaikinEnUnaLLargaNoSeMeteEnTierra()
        {
            Paint(new Vector2Int(5, 6), new Vector2Int(32, 6));
            Paint(new Vector2Int(32, 6), new Vector2Int(32, 28));
            Assert.IsTrue(nav.TryGetPath(At(5, 6), At(32, 28), path, GridNavigator.PathStage.Smoothed));
            foreach (var p in path) Assert.IsTrue(NestGrid.IsOpen(grid.Get(grid.WorldToCell(p))), $"{p} cae en tierra");
        }

        [Test]
        public void SinUnionNoHayRutaYAlExcavarlaSi()
        {
            Paint(new Vector2Int(5, 10), new Vector2Int(14, 10));
            Paint(new Vector2Int(21, 10), new Vector2Int(30, 10));
            Assert.IsFalse(nav.TryGetPath(At(5, 10), At(30, 10), path));

            Paint(new Vector2Int(14, 10), new Vector2Int(21, 10));   // grid.Set → CellChanged → vacía la caché
            Assert.IsTrue(nav.TryGetPath(At(5, 10), At(30, 10), path));
        }

        [Test]
        public void ALaSalaSoloSeEntraPorSusPuertas()
        {
            // Sala 21 × 12 en x 5..25, y 5..16. Su fila de nodos es la y = 6.
            for (int y = 5; y <= 16; y++)
                for (int x = 5; x <= 25; x++)
                    grid.Set(new Vector2Int(x, y), CellType.Room);

            // Túnel que toca el techo de la sala: no es una puerta.
            Paint(new Vector2Int(15, 18), new Vector2Int(15, 30));
            Assert.IsFalse(nav.TryGetPath(At(15, 28), At(15, 6), path));

            // Zona de acceso de la puerta izquierda (x 2..4, y 5..7) unida al túnel.
            Paint(new Vector2Int(3, 6), new Vector2Int(3, 25));
            Paint(new Vector2Int(3, 25), new Vector2Int(15, 25));
            Assert.IsTrue(nav.TryGetPath(At(15, 28), At(15, 6), path, GridNavigator.PathStage.Pulled));
            foreach (var p in path)
            {
                Vector2Int c = grid.WorldToCell(p);
                if (grid.Get(c) == CellType.Room) Assert.AreEqual(6, c.y, $"{p} está en la sala fuera de su fila");
            }
        }

        [Test]
        public void SalaConTunelEnElTechoYSinPuertaUnida_NoEsAlcanzable()
        {
            // Sala 21 × 12 en x 5..25, y 5..16 (fila de nodos y = 6) y un pozo x 14..16 desde su techo hasta la hierba.
            foreach (var c in new RectInt(5, 5, 21, 12).allPositionsWithin) grid.Set(c, CellType.Room);
            foreach (var c in new RectInt(14, 17, 3, 61).allPositionsWithin) grid.Set(c, CellType.Dug);

            Assert.IsTrue(nav.Nearest(At(15, 40), out var shaftNode));
            Assert.IsTrue(nav.IsReachable(shaftNode), "el pozo conecta con la colonia por la hierba");
            Assert.IsFalse(nav.IsReachable(new Vector2Int(15, 6)), "la sala no se alcanza por el techo");
            Assert.IsFalse(nav.TryGetPath(At(15, 6), At(15, 40), path));
        }

        [Test]
        public void DosSalasQueCompartenZonaDeAccesoSeUnenPorElla()
        {
            // Salas 21 × 12 en x 3..23 y x 27..47 (y 3..14), separadas solo por la zona común x 24..26, y 3..5.
            // La fila de nodos de las dos es la y = 4.
            var a = new RectInt(3, 3, 21, 12);
            var b = new RectInt(27, 3, 21, 12);
            foreach (var room in new[] { a, b })
                foreach (var c in room.allPositionsWithin) grid.Set(c, CellType.Room);
            foreach (var c in new RectInt(24, 3, 3, 3).allPositionsWithin) grid.Set(c, CellType.Dug);

            Assert.IsTrue(nav.TryGetPath(At(13, 9), At(37, 9), path, GridNavigator.PathStage.Pulled));
            Assert.IsTrue(a.Contains(grid.WorldToCell(path[0])), "la ruta no sale de la sala A");
            Assert.IsTrue(b.Contains(grid.WorldToCell(path[path.Count - 1])), "la ruta no acaba en la sala B");
            foreach (var p in path)
            {
                Vector2Int c = grid.WorldToCell(p);
                if (grid.Get(c) == CellType.Room) Assert.AreEqual(4, c.y, $"{p} está en una sala fuera de su fila");
            }
        }

        [Test]
        public void MapaInicialLlegaALasTresSalasPorSuFilaCentral()
        {
            // Salas del mapa inicial (Guardería, Sala Real, Despensa): su fila de nodos es la de encima del suelo.
            var rooms = new[] { new RectInt(X(-25), 50, 21, 12), new RectInt(X(4), 39, 27, 15), new RectInt(X(-25), 33, 21, 12) };
            foreach (var room in rooms)
            {
                Vector3 inside = At((int)room.center.x, (int)room.center.y);
                Assert.IsTrue(nav.TryGetPath(At(X(0), 77), inside, path, GridNavigator.PathStage.Pulled), $"sin ruta a la sala {room}");
                foreach (var p in path)
                {
                    Vector2Int c = grid.WorldToCell(p);
                    if (grid.Get(c) == CellType.Room) Assert.AreEqual(room.y + 1, c.y, $"{p} está en la sala {room} fuera de su fila");
                }
                Assert.AreEqual(CellType.Room, grid.Get(grid.WorldToCell(path[path.Count - 1])), $"la ruta no acaba dentro de {room}");
            }
        }

        [Test]
        public void RutaQueLlegaBajandoPorUnPozoAcabaEnGroundPoint()
        {
            Paint(new Vector2Int(10, 30), new Vector2Int(10, 6));
            AssertEndsAtGroundPoint(At(10, 30), At(10, 8));
        }

        [Test]
        public void RutaQueLlegaEnDiagonalAcabaEnGroundPoint()
        {
            Paint(new Vector2Int(6, 6), new Vector2Int(30, 30));
            AssertEndsAtGroundPoint(At(6, 6), At(30, 30));
        }

        private void AssertEndsAtGroundPoint(Vector3 from, Vector3 to)
        {
            Assert.IsTrue(nav.Nearest(to, out var goal));
            Assert.IsTrue(nav.TryGetPath(from, to, path));
            Assert.Less(Vector3.Distance(path[path.Count - 1], nav.GroundPoint(goal)), 1e-5f);
        }

        [Test]
        public void NingunaRutaTienePuntosPegados()
        {
            Paint(new Vector2Int(6, 6), new Vector2Int(20, 20));
            Paint(new Vector2Int(20, 20), new Vector2Int(32, 12));
            var ends = new[] { At(6, 6), At(20, 20), At(32, 12), At(X(0), 77), At(X(0), 45), At(X(17), 46), At(X(-15), 38), At(X(-15), 55) };
            foreach (var a in ends)
                foreach (var b in ends)
                {
                    if (!nav.TryGetPath(a, b, path)) continue;
                    for (int i = 1; i < path.Count; i++)
                        Assert.GreaterOrEqual(Vector3.Distance(path[i - 1], path[i]), 0.05f - 1e-5f, $"{a} → {b}, puntos {i - 1} y {i}");
                }
        }

        [Test]
        public void NearestDesdeDentroDeLaTierraDevuelveUnNodo()
        {
            Assert.AreEqual(CellType.Solid, grid.Get(new Vector2Int(X(-26), 20)));
            Assert.IsTrue(nav.Nearest(At(X(-26), 20), out var node));
            Assert.IsTrue(nav.IsNode(node));
        }

        [Test]
        public void DesdeLosExtremosDelMapaAnchoSeLlegaAlPozo()
        {
            foreach (int x in new[] { 1, grid.Width - 2 })
            {
                // Desde la superficie del extremo hasta el pozo (fila 50, entre las salas de inicio).
                Assert.IsTrue(nav.TryGetPath(nav.GroundPoint(nav.SurfaceNode(x)), At(X(0), 50), path), $"superficie, columna {x}");
                // Desde el fondo de los extremos también hay nodo más cercano (el derecho está a más de 40 casillas de cualquier túnel).
                Assert.IsTrue(nav.Nearest(At(x, 0), out var node), $"fondo, columna {x}");
                Assert.IsTrue(nav.IsNode(node));
            }
        }

        [Test]
        public void DeLaSalaRealALasDosSalidasPorElCraterSinFlotarNiAtravesarElMonticulo()
        {
            var entrance = go.AddComponent<NestEntrance>();
            Call(entrance, "Reset");
            float cs = grid.CellSize;
            Vector3 origin = grid.transform.position;

            foreach (var exit in new[] { entrance.ExitLeft, entrance.ExitRight })
            {
                Assert.IsTrue(nav.TryGetPath(At(X(17), 40), exit, path), $"sin ruta a {exit}");
                Assert.Less(Vector3.Distance(path[path.Count - 1], exit), 1e-5f, "no acaba en la salida");
                bool crater = false;
                for (int i = 0; i < path.Count; i++)
                {
                    Vector2Int c = grid.WorldToCell(path[i]);
                    if (grid.Get(c) == CellType.Surface)
                    {
                        float above = (path[i].y - origin.y) / cs - grid.GroundHeightAt((path[i].x - origin.x) / cs);
                        Assert.That(above, Is.InRange(0f, 1f), $"{exit}: punto {i} {path[i]} a {above:F2} casillas del suelo");
                        crater |= grid.IsCraterColumn(c.x);
                    }
                    if (i == 0) continue;
                    // Ni los puntos ni los tramos entre ellos se meten en el montículo (ni en la tierra).
                    for (int s = 0; s <= 10; s++)
                    {
                        Vector3 p = Vector3.Lerp(path[i - 1], path[i], s / 10f);
                        Assert.AreNotEqual(CellType.Solid, grid.Get(grid.WorldToCell(p)), $"{exit}: tramo {i} atraviesa tierra en {p}");
                    }
                }
                Assert.IsTrue(crater, $"{exit}: la ruta no sale por el cráter");
            }
        }

        [Test]
        public void ElCraterEsLaLineaDeLaSuperficieYConectaConElPozo()
        {
            var entrance = go.AddComponent<NestEntrance>();
            Call(entrance, "Reset");
            Assert.IsTrue(nav.Nearest(entrance.Position, out var crater));
            Assert.AreEqual(nav.SurfaceNode(X(0)), crater);
            Assert.AreEqual(new Vector2Int(X(0), 79), crater, "sin montículo: la fila 78 más 1");
            Assert.IsTrue(nav.IsReachable(crater));
            Assert.IsTrue(nav.IsReachable(nav.SurfaceNode(1)) && nav.IsReachable(nav.SurfaceNode(grid.Width - 2)));
            Assert.IsFalse(nav.IsNode(new Vector2Int(0, 79)), "el borde del mapa no es nodo");
        }

        [Test]
        public void MedirNodosYTiempoDe30Busquedas()
        {
            int nodes = 0;
            for (int y = 0; y < grid.Height; y++)
                for (int x = 0; x < grid.Width; x++)
                    if (nav.IsNode(new Vector2Int(x, y))) nodes++;

            // Sin caché (la sobrecarga con etapa no la usa): de la Guardería al fondo de la Sala Real del mapa inicial.
            Vector3 from = At(22, 51), to = At(75, 40);
            var watch = Stopwatch.StartNew();
            bool found = true;
            for (int i = 0; i < 30; i++) found &= nav.TryGetPath(from, to, path, GridNavigator.PathStage.Lowered);
            watch.Stop();

            Debug.Log($"[A7] Nodos del mapa inicial: {nodes}. 30 A* de punta a punta: {watch.Elapsed.TotalMilliseconds:F1} ms " +
                      $"({watch.Elapsed.TotalMilliseconds / 30:F2} ms cada uno, ruta encontrada: {found}, {path.Count} puntos).");
        }

        // Pincel de radio 1,5 a lo largo de un segmento, solo sobre tierra (como el de A8).
        [Test]
        public void Tapon_AranaRodeaONoTieneRuta_YLaDeLaObreraNoCambia()
        {
            // A17 · Túnel de x 5 a 28 en y = 10 con un ensanche (x 8–17, y 7–13): el tapón va a lo estrecho.
            Paint(new Vector2Int(5, 10), new Vector2Int(28, 10));
            Dig(new RectInt(8, 7, 10, 7));
            Vector3 from = At(5, 10), to = At(28, 10);
            Assert.IsTrue(nav.TryGetPath(from, to, path));
            var worker = new List<Vector3>(path);

            var section = new List<Vector2Int>();
            Assert.IsTrue(nav.TryFindChoke(from, to, new List<Vector2Int>(), 4, out var choke, section));
            Assert.IsTrue(choke.x < 8 || choke.x > 17, $"el tapón ({choke}) tiene que ir a lo estrecho, no al ensanche");
            Assert.Contains(choke, section);

            int version = nav.InvaderBlockVersion;
            foreach (var c in section) nav.SetInvaderBlocked(c, true);
            Assert.Greater(nav.InvaderBlockVersion, version, "taponar cambia la versión (los invasores recalculan)");
            Assert.IsTrue(nav.IsInvaderBlocked(choke));

            // Un solo camino: la araña se queda sin ruta; la obrera, la misma de antes.
            Assert.IsFalse(nav.TryGetInvaderPath(from, to, path), "araña: el tapón corta el único túnel");
            Assert.IsTrue(nav.TryGetPath(from, to, path));
            CollectionAssert.AreEqual(worker, path, "obrera: su ruta no cambia");

            // Un rodeo por abajo (y = 24): la araña lo usa; la obrera sigue por el túnel corto.
            Paint(new Vector2Int(5, 10), new Vector2Int(5, 24));
            Paint(new Vector2Int(5, 24), new Vector2Int(28, 24));
            Paint(new Vector2Int(28, 24), new Vector2Int(28, 10));
            Assert.IsTrue(nav.TryGetInvaderPath(from, to, path), "araña: rodea");
            Assert.IsTrue(path.Exists(p => grid.WorldToCell(p).y >= 20), "araña: va por el rodeo");
            Assert.IsTrue(nav.TryGetPath(from, to, path));
            Assert.IsFalse(path.Exists(p => grid.WorldToCell(p).y >= 20), "obrera: no da el rodeo");

            // Al soltar, la araña vuelve a ir por el túnel corto.
            version = nav.InvaderBlockVersion;
            foreach (var c in section) nav.SetInvaderBlocked(c, false);
            Assert.Greater(nav.InvaderBlockVersion, version, "soltar cambia la versión");
            Assert.IsFalse(nav.HasInvaderBlocks);
            Assert.IsTrue(nav.TryGetInvaderPath(from, to, path));
            Assert.IsFalse(path.Exists(p => grid.WorldToCell(p).y >= 20), "araña: sin tapón, por el túnel corto");
        }

        [Test]
        public void Tapon_SeCuentan_DosTaponesEnUnaCasillaNecesitanDosSueltas()
        {
            Paint(new Vector2Int(5, 10), new Vector2Int(28, 10));
            var c = new Vector2Int(15, 10);
            nav.SetInvaderBlocked(c, true);
            nav.SetInvaderBlocked(c, true);
            nav.SetInvaderBlocked(c, false);
            Assert.IsTrue(nav.IsInvaderBlocked(c));
            Assert.IsFalse(nav.TryGetInvaderPath(At(5, 10), At(28, 10), path));
            nav.SetInvaderBlocked(c, false);
            nav.SetInvaderBlocked(c, false);   // de más: no pasa nada
            Assert.IsFalse(nav.IsInvaderBlocked(c));
            Assert.IsTrue(nav.TryGetInvaderPath(At(5, 10), At(28, 10), path));
        }

        private void Paint(Vector2Int a, Vector2Int b)
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(a, b) * 2f);
            for (int s = 0; s <= steps; s++)
            {
                Vector2 p = Vector2.Lerp(a, b, steps == 0 ? 0f : s / (float)steps);
                for (int dy = -2; dy <= 2; dy++)
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        var c = new Vector2Int(Mathf.RoundToInt(p.x) + dx, Mathf.RoundToInt(p.y) + dy);
                        if ((c - p).sqrMagnitude <= 2.25f && grid.Get(c) == CellType.Solid) grid.Set(c, CellType.Dug);
                    }
            }
        }

        private void Dig(RectInt r)
        {
            foreach (var c in r.allPositionsWithin) grid.Set(c, CellType.Dug);
        }

        // Ningún punto de la ruta, ni de sus tramos, cae dentro de una sala fuera de su fila del suelo.
        private void AssertOnRoomFloor(List<Vector3> route)
        {
            for (int i = 1; i < route.Count; i++)
                for (int s = 0; s <= 10; s++)
                {
                    Vector3 p = Vector3.Lerp(route[i - 1], route[i], s / 10f);
                    Assert.IsFalse(nav.OffRoomFloor(p, out _), $"tramo {i}, {p}");
                }
        }

        private Vector3 At(int x, int y) => grid.CellToWorld(new Vector2Int(x, y));

        // Columna del mapa inicial contada desde la del pozo: los tests siguen al pozo si cambia el ancho del mapa.
        private int X(int dx) => grid.MoundCenterX + dx;

        private static void Call(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    }
}
