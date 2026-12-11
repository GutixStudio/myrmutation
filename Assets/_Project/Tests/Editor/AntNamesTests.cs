using System.Collections.Generic;
using Myrmutation.Colony;
using NUnit.Framework;

namespace Myrmutation.Tests
{
    /// <summary>Nombres únicos en la partida (Nursery.NextName → AntNames). EditMode.</summary>
    public class AntNamesTests
    {
        private static IList<string> DefaultNames()
        {
            var list = AntNameList.Default;
            Assert.IsNotNull(list, "Falta Assets/_Project/Resources/AntNames.asset");
            return list.Names;
        }

        [Test]
        public void ListaPorDefecto_TieneAlMenos40NombresDistintos()
        {
            var distinct = new HashSet<string>();
            foreach (var n in DefaultNames()) if (!string.IsNullOrWhiteSpace(n)) distinct.Add(n.Trim());
            Assert.GreaterOrEqual(distinct.Count, 40);
        }

        [Test]
        public void SesentaNacimientosSeguidos_SinNombresRepetidos()
        {
            AntNames.ResetUsed();
            var pool = DefaultNames();
            var given = new HashSet<string>();
            for (int i = 0; i < 60; i++)
            {
                string name = AntNames.Next(pool);
                Assert.IsTrue(given.Add(name), $"Nombre repetido en el nacimiento {i + 1}: {name}");
            }
            Assert.AreEqual(60, given.Count);
            AntNames.ResetUsed();
        }

        [Test]
        public void MientrasQuedenLibres_NoUsaNumeros()
        {
            var pool = DefaultNames();
            var alive = new HashSet<string>();
            var rng = new System.Random(7);
            int free = new HashSet<string>(pool).Count;
            for (int i = 0; i < free; i++)
            {
                string name = AntNames.Pick(pool, alive, rng);
                Assert.IsFalse(name.EndsWith(" II"), $"{name}: aún quedaban nombres libres");
                alive.Add(name);
            }
        }

        [Test]
        public void TodosEnUso_AnadeNumeroRomano()
        {
            var pool = new[] { "Pizca" };
            var alive = new HashSet<string> { "Pizca" };
            Assert.AreEqual("Pizca II", AntNames.Pick(pool, alive));
            alive.Add("Pizca II");
            Assert.AreEqual("Pizca III", AntNames.Pick(pool, alive));
        }

        [Test]
        public void NombreDeHormigaMuerta_NoSeRepite_SaleConNumero()
        {
            AntNames.ResetUsed();
            var pool = new[] { "Milica" };
            Assert.AreEqual("Milica", AntNames.Next(pool));      // nace Milica (y muere: ya no está viva)
            Assert.AreEqual("Milica II", AntNames.Next(pool));   // la siguiente no puede llamarse Milica
            Assert.AreEqual("Milica III", AntNames.Next(pool));
            AntNames.ResetUsed();
        }

        [Test]
        public void PrimeroSeGastanLosNombresSinUsar()
        {
            AntNames.ResetUsed();
            var pool = new[] { "Milica", "Pizca" };
            var first = new HashSet<string> { AntNames.Next(pool), AntNames.Next(pool) };
            CollectionAssert.AreEquivalent(new[] { "Milica", "Pizca" }, first);
            StringAssert.EndsWith(" II", AntNames.Next(pool));
            AntNames.ResetUsed();
        }

        [Test]
        public void PartidaNueva_VaciaElRegistro()
        {
            AntNames.MarkUsed("Milica");
            AntNames.ResetUsed();
            Assert.AreEqual("Milica", AntNames.Next(new[] { "Milica" }));
            AntNames.ResetUsed();
        }

        [Test]
        public void NumerosRomanos()
        {
            Assert.AreEqual("II", AntNames.ToRoman(2));
            Assert.AreEqual("IV", AntNames.ToRoman(4));
            Assert.AreEqual("IX", AntNames.ToRoman(9));
            Assert.AreEqual("XIV", AntNames.ToRoman(14));
            Assert.AreEqual("XL", AntNames.ToRoman(40));
        }

        [Test]
        public void ListaVacia_UsaElNombrePorDefecto()
        {
            Assert.AreEqual(AntNames.Fallback, AntNames.Pick(new string[0], new HashSet<string>()));
        }
    }
}
