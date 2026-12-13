using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using Myrmutation.Core;
using Myrmutation.Localization;
using Myrmutation.Onboarding;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Myrmutation.Tests
{
    /// <summary>E23 · Localización: lectura del CSV, respaldos, parámetros, cambio de idioma y la tabla real (EditMode).</summary>
    public class LocTests
    {
        private const string Sample =
            "key,es,en\n" +
            "a.simple,Hola,Hello\n" +
            "a.comma,\"Uno, dos\",\"One, two\"\n" +
            "a.quotes,\"Dijo \"\"hola\"\"\",\"Said \"\"hi\"\"\"\n" +
            "a.multi,\"Línea 1\nLínea 2\",\"Line 1\nLine 2\"\n" +
            "a.args,{0} ha devorado a {1},{1} was devoured by {0}\n" +
            "a.noen,Solo español,\n" +
            "# comentario,x,y\n" +
            "\n";

        [SetUp]
        public void SetUp()
        {
            Loc.LoadFromCsv(Sample);
            Loc.SetLanguage(Language.Es, save: false);
        }

        [TearDown]
        public void TearDown() => Loc.Reload();

        // ---------- Lectura del CSV ----------

        [Test]
        public void Csv_ComasComillasYSaltosDeLinea()
        {
            Assert.AreEqual("Uno, dos", Loc.T("a.comma"));
            Assert.AreEqual("Dijo \"hola\"", Loc.T("a.quotes"));
            Assert.AreEqual("Línea 1\nLínea 2", Loc.T("a.multi"));
        }

        [Test]
        public void Csv_IgnoraComentariosYFilasVacias()
        {
            Assert.IsFalse(Loc.Has("# comentario"));
            Assert.IsFalse(Loc.Has(""));
        }

        [Test]
        public void Csv_PuntoYComaBomYColumnasReordenadas()
        {
            Loc.LoadFromCsv("﻿en;notas;key;es\r\nHello;saludo;a.simple;Hola\r\n");
            Assert.AreEqual("Hola", Loc.T("a.simple"));
            Loc.SetLanguage(Language.En, save: false);
            Assert.AreEqual("Hello", Loc.T("a.simple"));
        }

        [Test]
        public void Csv_ClaveRepetida_SeQuedaLaPrimera()
        {
            LogAssert.Expect(LogType.Warning, new Regex("Clave repetida"));
            Loc.LoadFromCsv("key,es,en\nk,uno,one\nk,dos,two\n");
            Assert.AreEqual("uno", Loc.T("k"));
        }

        // ---------- Respaldos ----------

        [Test]
        public void SinIngles_UsaEspanol()
        {
            Loc.SetLanguage(Language.En, save: false);
            LogAssert.Expect(LogType.Warning, new Regex("a.noen"));
            Assert.AreEqual("Solo español", Loc.T("a.noen"));
        }

        [Test]
        public void SinClave_DevuelveLaClave()
        {
            LogAssert.Expect(LogType.Warning, new Regex("no.existe"));
            Assert.AreEqual("no.existe", Loc.T("no.existe"));
            Assert.AreEqual("", Loc.T(null));
        }

        // ---------- Parámetros ----------

        [Test]
        public void Parametros_CadaIdiomaConSuOrden()
        {
            Assert.AreEqual("Lía ha devorado a Tom", Loc.T("a.args", "Lía", "Tom"));
            Loc.SetLanguage(Language.En, save: false);
            Assert.AreEqual("Tom was devoured by Lía", Loc.T("a.args", "Lía", "Tom"));
        }

        [Test]
        public void Parametros_NumerosSinCulturaLocal()
        {
            Loc.LoadFromCsv("key,es,en\nn,{0} comida,{0} food\n");
            Assert.AreEqual("1.5 comida", Loc.T("n", 1.5f));
        }

        [Test]
        public void Parametros_LlavesMalPuestas_NoRompe()
        {
            Loc.LoadFromCsv("key,es,en\nbad,Faltan {1},Missing {1}\n");
            LogAssert.Expect(LogType.Warning, new Regex("llaves"));
            Assert.AreEqual("Faltan {1}", Loc.T("bad", "x"));
        }

        // ---------- Idioma ----------

        [Test]
        public void CambiarIdioma_PublicaLanguageChanged()
        {
            string received = null;
            System.Action<LanguageChanged> handler = e => received = e.Code;
            EventBus.Subscribe(handler);
            try
            {
                Loc.SetLanguage(Language.En, save: false);
                Assert.AreEqual("en", received);
                Assert.AreEqual("Hello", Loc.T("a.simple"));

                received = null;
                Loc.SetLanguage(Language.En, save: false);   // mismo idioma: no avisa otra vez
                Assert.IsNull(received);
            }
            finally { EventBus.Unsubscribe(handler); }
        }

        [Test]
        public void IdiomaPorDefecto_SegunElSistema()
        {
            Assert.AreEqual(Language.Es, Loc.DetectDefault(SystemLanguage.Spanish));
            Assert.AreEqual(Language.Es, Loc.DetectDefault(SystemLanguage.Catalan));
            Assert.AreEqual(Language.En, Loc.DetectDefault(SystemLanguage.English));
            Assert.AreEqual(Language.En, Loc.DetectDefault(SystemLanguage.French));
        }

        [Test]
        public void Codigos()
        {
            Assert.IsTrue(Loc.TryParseCode("en-GB", out var l) && l == Language.En);
            Assert.IsTrue(Loc.TryParseCode("ES", out l) && l == Language.Es);
            Assert.IsFalse(Loc.TryParseCode("fr", out _));
        }

        // ---------- La tabla real (Resources/Localization.csv) ----------

        private static readonly Regex Placeholder = new Regex(@"\{(\d+)[^}]*\}");

        private static HashSet<string> Placeholders(string text)
        {
            var set = new HashSet<string>();
            foreach (Match m in Placeholder.Matches(text ?? "")) set.Add(m.Groups[1].Value);
            return set;
        }

        [Test]
        public void TablaReal_TodasLasFilasEnLosDosIdiomasYConLosMismosParametros()
        {
            Loc.Reload();
            Assert.IsNotNull(Resources.Load<TextAsset>(Loc.TableResource), "Falta Assets/_Project/Resources/Localization.csv");
            foreach (var key in Loc.AllKeys)
            {
                string es = Loc.Raw(key, Language.Es), en = Loc.Raw(key, Language.En);
                Assert.IsNotNull(es, $"'{key}' sin español");
                Assert.IsNotNull(en, $"'{key}' sin inglés");
                CollectionAssert.AreEquivalent(Placeholders(es), Placeholders(en), $"'{key}': los {{n}} no coinciden entre es y en");
            }
        }

        [Test]
        public void TablaReal_TieneTodoElTutorialYCabeEnElGlobo()
        {
            Loc.Reload();
            foreach (var f in typeof(TutorialTexts.Keys).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (!f.IsLiteral || f.FieldType != typeof(string)) continue;
                string key = (string)f.GetRawConstantValue();
                Assert.IsTrue(Loc.Has(key), $"Falta '{key}' en Localization.csv");
                Assert.LessOrEqual(TutorialTexts.VisibleLength(Loc.Raw(key, Language.En)), TutorialTexts.MaxVisibleLength,
                    $"'{key}' en inglés no cabe en el globo");
            }
        }
    }
}
