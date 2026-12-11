using Myrmutation.Infection;
using NUnit.Framework;

namespace Myrmutation.Tests
{
    /// <summary>D14 · Probabilidad de contagio del Ophiocordyceps (EditMode).</summary>
    public class InfectionTests
    {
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
    }
}
