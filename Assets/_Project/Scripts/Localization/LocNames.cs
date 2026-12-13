using System.Collections.Generic;
using Myrmutation.Colony;
using Myrmutation.Core;
using Myrmutation.Core.Data;
using Myrmutation.Expedition;
using Myrmutation.Genetics;
using UnityEngine;
using UnityEngine.SceneManagement;
using Myrmutation.Localization;

namespace Myrmutation.Localization
{
    /// <summary>
    /// E23 · Nombres y textos de los datos (genes, salas, castas, presas) en el idioma actual.
    /// Los assets siguen guardando el español (displayName, description…) y eso se usa de respaldo y como identidad
    /// (el Mirmecodex identifica la presa por su displayName en español: NO cambiarlo por el traducido).
    ///
    /// Claves en Localization.csv:
    ///   gene.&lt;id&gt;.name / .desc / .effect / .origin      (id del GeneData)
    ///   room.&lt;tipo&gt;.name / .desc                         (RoomType en minúsculas: royal, nursery, storage, fungusgarden, feast)
    ///   caste.&lt;casta&gt;.name                               (CasteType en minúsculas: minor, media, major)
    ///   prey.&lt;especie&gt;.name                              (Mirmecodex.SpeciesKey(displayName): el español en minúsculas)
    /// Si falta la clave se devuelve el texto del asset, así un gen nuevo funciona aunque nadie lo haya traducido aún.
    /// </summary>
    public static class LocNames
    {
        // ---------- Genes ----------
        public static string LocName(this GeneData g) => g == null ? "" : Or(GeneKey(g, "name"), string.IsNullOrEmpty(g.displayName) ? g.name : g.displayName);
        public static string LocDesc(this GeneData g) => g == null ? "" : Or(GeneKey(g, "desc"), g.description);
        public static string LocEffect(this GeneData g) => g == null ? "" : Or(GeneKey(g, "effect"), g.shortEffect);
        public static string LocOrigin(this GeneData g) => g == null ? "" : Or(GeneKey(g, "origin"), g.origin);

        private static string GeneKey(GeneData g, string field) => $"gene.{Mirmecodex.GeneKey(g)}.{field}";

        // ---------- Salas ----------
        public static string LocName(this RoomData r) => r == null ? "" : Or(RoomKey(r.type, "name"), r.displayName);
        public static string LocDesc(this RoomData r) => r == null ? "" : Or(RoomKey(r.type, "desc"), r.description);
        public static string LocName(this RoomType t) => Or(RoomKey(t, "name"), t.ToString());

        private static string RoomKey(RoomType t, string field) => $"room.{t.ToString().ToLowerInvariant()}.{field}";

        // ---------- Castas ----------
        public static string LocName(this CasteData c) =>
            c == null ? "" : Or(CasteKey(c.caste), string.IsNullOrEmpty(c.displayName) ? c.caste.ToString() : c.displayName);
        public static string LocName(this CasteType t) => Or(CasteKey(t), t.ToString());

        private static string CasteKey(CasteType t) => $"caste.{t.ToString().ToLowerInvariant()}.name";

        // ---------- Presas ----------
        public static string LocName(this Prey p) => p == null ? "" : Or($"prey.{Mirmecodex.SpeciesKey(p.displayName)}.name", p.displayName);

        private static string Or(string key, string fallback) => Loc.Has(key) ? Loc.T(key) : (fallback ?? "");

        // ---------- Nombres de hormiga (antname.<español en minúsculas>) ----------
        // La lista (Resources/AntNames) y las hormigas de la escena están en español. La Guardería pide la lista ya
        // traducida (AntNamePool) y las hormigas que ya existen se renombran al cargar la escena y al cambiar de idioma.
        // Un nombre que no esté en la tabla se queda como está. Las entradas viejas del registro conservan el nombre de entonces.

        /// <summary>La lista de nombres en el idioma actual.</summary>
        public static IList<string> AntNamePool(IList<string> pool)
        {
            if (pool == null) return null;
            var result = new List<string>(pool.Count);
            foreach (var n in pool) result.Add(AntName(n));
            return result;
        }

        /// <summary>Un nombre de hormiga (en cualquiera de los dos idiomas, con o sin "II", "III"…) en el idioma actual.</summary>
        public static string AntName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return name;
            SplitRoman(name.Trim(), out string baseName, out string suffix);
            if (!AntNameKeys().TryGetValue(baseName.ToLowerInvariant(), out string key)) return name;
            return Loc.T(key) + suffix;
        }

        private static Dictionary<string, string> antNameKeys;   // nombre (es o en, minúsculas) → clave

        private static Dictionary<string, string> AntNameKeys()
        {
            if (antNameKeys != null) return antNameKeys;
            antNameKeys = new Dictionary<string, string>();
            foreach (var key in Loc.AllKeys)
            {
                if (!key.StartsWith("antname.")) continue;
                foreach (Language lang in System.Enum.GetValues(typeof(Language)))
                {
                    string n = Loc.Raw(key, lang);
                    if (!string.IsNullOrEmpty(n) && !antNameKeys.ContainsKey(n.ToLowerInvariant())) antNameKeys.Add(n.ToLowerInvariant(), key);
                }
            }
            return antNameKeys;
        }

        private static void SplitRoman(string name, out string baseName, out string suffix)
        {
            baseName = name; suffix = "";
            int space = name.LastIndexOf(' ');
            if (space <= 0 || space == name.Length - 1) return;
            string tail = name.Substring(space + 1);
            foreach (char c in tail) if ("IVXLCDM".IndexOf(c) < 0) return;
            baseName = name.Substring(0, space);
            suffix = name.Substring(space);
        }

        private static void RenameLivingAnts()
        {
            foreach (var a in Ant.All)
            {
                if (a == null) continue;
                string renamed = AntName(a.Name);
                if (renamed == a.Name) continue;
                a.Name = renamed;
                AntNames.MarkUsed(renamed);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => antNameKeys = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EventBus.Unsubscribe<LanguageChanged>(OnLanguageChanged);
            EventBus.Subscribe<LanguageChanged>(OnLanguageChanged);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => RenameLivingAnts();

        private static void OnLanguageChanged(LanguageChanged e) => RenameLivingAnts();
    }
}
