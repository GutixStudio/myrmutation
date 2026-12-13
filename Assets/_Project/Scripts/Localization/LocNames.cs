using Myrmutation.Core;
using Myrmutation.Core.Data;
using Myrmutation.Expedition;
using Myrmutation.Genetics;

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
    }
}
