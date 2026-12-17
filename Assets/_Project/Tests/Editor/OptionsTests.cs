using System.Reflection;
using Myrmutation.Localization;
using Myrmutation.Options;
using NUnit.Framework;

namespace Myrmutation.Tests
{
    /// <summary>E25 · Pausa y opciones: volúmenes guardados y textos en la tabla de idiomas (EditMode, sin escena).</summary>
    public class OptionsTests
    {
        [TearDown]
        public void TearDown() => Loc.Reload();

        // ---------- Volúmenes ----------

        [Test]
        public void Volumen_PorDefectoEs80()
        {
            var data = new SoundSettingsData();
            Assert.AreEqual(SoundSettingsData.DefaultVolume, data.music, 0.0001f);
            Assert.AreEqual(SoundSettingsData.DefaultVolume, data.sfx, 0.0001f);
            Assert.AreEqual(0.8f, SoundSettingsData.DefaultVolume, 0.0001f);
        }

        [Test]
        public void Volumen_IdaYVueltaPorJson()
        {
            var data = new SoundSettingsData { music = 0.25f, sfx = 0.6f };
            var back = SoundSettingsData.FromJson(data.ToJson());
            Assert.AreEqual(0.25f, back.music, 0.0001f);
            Assert.AreEqual(0.6f, back.sfx, 0.0001f);
        }

        [Test]
        public void Volumen_FueraDeRangoSeRecorta()
        {
            var back = SoundSettingsData.FromJson("{\"music\":5,\"sfx\":-2}");
            Assert.AreEqual(1f, back.music, 0.0001f);
            Assert.AreEqual(0f, back.sfx, 0.0001f);
        }

        [Test]
        public void Volumen_ConCeroSeRespeta()
        {
            // Silenciar es una elección: no se confunde con "sin guardar".
            var back = SoundSettingsData.FromJson("{\"music\":0,\"sfx\":0}");
            Assert.AreEqual(0f, back.music, 0.0001f);
            Assert.AreEqual(0f, back.sfx, 0.0001f);
        }

        [Test]
        public void Volumen_NoNumeroVuelveAlPorDefecto()
        {
            Assert.AreEqual(SoundSettingsData.DefaultVolume, SoundSettingsData.Clamp(float.NaN), 0.0001f);
        }

        [Test]
        public void Volumen_JsonVacioORoto_UsaLosPorDefecto()
        {
            foreach (var bad in new[] { null, "", "esto no es json", "{ \"music\": " })
            {
                var data = SoundSettingsData.FromJson(bad);
                Assert.IsNotNull(data);
                Assert.AreEqual(SoundSettingsData.DefaultVolume, data.music, 0.0001f, $"con '{bad}'");
                Assert.AreEqual(SoundSettingsData.DefaultVolume, data.sfx, 0.0001f, $"con '{bad}'");
            }
        }

        // ---------- Textos ----------

        [Test]
        public void Textos_TodasLasClavesEstanEnLaTablaEnLosDosIdiomas()
        {
            Loc.Reload();
            int checkedKeys = 0;
            foreach (var f in typeof(OptionsKeys).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (!f.IsLiteral || f.FieldType != typeof(string)) continue;
                string key = (string)f.GetRawConstantValue();
                Assert.IsTrue(Loc.Has(key), $"Falta '{key}' en Localization.csv");
                Assert.IsFalse(string.IsNullOrWhiteSpace(Loc.Raw(key, Language.Es)), $"'{key}' sin español");
                Assert.IsFalse(string.IsNullOrWhiteSpace(Loc.Raw(key, Language.En)), $"'{key}' sin inglés");
                checkedKeys++;
            }
            Assert.Greater(checkedKeys, 15, "se esperaban todas las claves de OptionsKeys");
        }

        [Test]
        public void Textos_ElPorcentajeLlevaSuNumero()
        {
            Loc.Reload();
            StringAssert.Contains("{0}", Loc.Raw(OptionsKeys.OptionsPercent, Language.Es));
            StringAssert.Contains("{0}", Loc.Raw(OptionsKeys.OptionsPercent, Language.En));
        }
    }
}
