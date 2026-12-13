using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Myrmutation.Core;
using Myrmutation.Onboarding;
using UnityEngine;

namespace Myrmutation.Localization
{
    public enum Language { Es, En }

    /// <summary>
    /// E23 · Localización ES/EN. Todos los textos que ve el jugador salen de aquí.
    ///
    /// USO (lo único que hay que saber):
    ///   label.text = Loc.T("ui.hud.food");                              // texto fijo
    ///   Loc.T("log.feast.devoured", eater.Name, victim.Name);          // con parámetros: {0}, {1}… en la tabla
    ///   EventBus.Subscribe&lt;LanguageChanged&gt;(_ =&gt; Refresh());       // si pintas texto a mano, vuelve a pedirlo al cambiar
    ///   Para textos fijos de prefab: componente LocalizedText (pones la clave en el inspector y se actualiza solo).
    ///
    /// TABLA: Assets/_Project/Resources/Localization.csv, columnas key,es,en (UTF-8). Una fila por texto.
    ///   · Claves "area.cosa.detalle" en minúsculas: ui.*, log.*, gene.*, room.*, caste.*, tutorial.*…
    ///   · Parámetros con {0}, {1}… (string.Format). Cada idioma puede ordenarlos como quiera: "{1} devoured by {0}".
    ///     NUNCA componer frases con + : el orden de las palabras cambia entre idiomas.
    ///   · Comas, comillas o saltos de línea dentro del texto: el campo entre comillas ("…") y las comillas dobladas ("").
    ///   · Se admiten etiquetas de TextMeshPro (&lt;b&gt;…&lt;/b&gt;). Filas vacías o cuya clave empiece por # se ignoran.
    ///
    /// IDIOMA: el guardado (PlayerPrefs) si el jugador lo eligió en opciones (E25 llama a SetLanguage); si no, el del
    /// navegador (español, catalán o euskera → es; cualquier otro → en). El de por defecto no se guarda.
    ///
    /// SI FALTA ALGO no rompe: sin inglés se usa el español, sin clave se devuelve la propia clave (y avisa una vez en consola).
    /// </summary>
    public static class Loc
    {
        public const string PrefsKey = "myrmutation.language.v1";
        /// <summary>Nombre del TextAsset en Resources (Assets/_Project/Resources/Localization.csv).</summary>
        public const string TableResource = "Localization";

        private static Dictionary<string, string[]> table;   // clave → textos por idioma, en el orden del enum Language
        private static Language current;
        private static bool initialized;
        private static readonly HashSet<string> warned = new HashSet<string>();

        private static readonly int LanguageCount = Enum.GetValues(typeof(Language)).Length;

        // ---------- Consulta ----------

        /// <summary>Idioma actual.</summary>
        public static Language Current { get { EnsureInit(); return current; } }

        /// <summary>Código del idioma actual: "es" o "en".</summary>
        public static string CurrentCode => Code(Current);

        /// <summary>Texto de la clave en el idioma actual (si falta: español; si tampoco: la clave).</summary>
        public static string T(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            EnsureInit();
            if (!table.TryGetValue(key, out var row))
            {
                WarnOnce(key, $"[Loc] Falta la clave '{key}' en {TableResource}.csv");
                return key;
            }
            string text = row[(int)current];
            if (!string.IsNullOrEmpty(text)) return text;

            WarnOnce(key + "@" + Code(current), $"[Loc] La clave '{key}' no tiene texto en '{Code(current)}'; se usa el español.");
            text = row[(int)Language.Es];
            return string.IsNullOrEmpty(text) ? key : text;
        }

        /// <summary>Texto con parámetros: {0}, {1}… se sustituyen por args (números sin separador de miles, con punto decimal).</summary>
        public static string T(string key, params object[] args)
        {
            string text = T(key);
            if (args == null || args.Length == 0) return text;
            try { return string.Format(CultureInfo.InvariantCulture, text, args); }
            catch (FormatException)
            {
                WarnOnce(key + "#format", $"[Loc] El texto de '{key}' tiene llaves mal puestas o pide más parámetros de los que llegan ({args.Length}).");
                return text;
            }
        }

        /// <summary>¿Existe la clave en la tabla?</summary>
        public static bool Has(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            EnsureInit();
            return table.ContainsKey(key);
        }

        /// <summary>Todas las claves de la tabla.</summary>
        public static IEnumerable<string> AllKeys { get { EnsureInit(); return table.Keys; } }

        /// <summary>Texto crudo de una clave en un idioma concreto, sin respaldo (null si no hay). Para tests y herramientas.</summary>
        public static string Raw(string key, Language lang)
        {
            EnsureInit();
            if (key == null || !table.TryGetValue(key, out var row)) return null;
            return string.IsNullOrEmpty(row[(int)lang]) ? null : row[(int)lang];
        }

        // ---------- Cambio de idioma ----------

        /// <summary>
        /// Cambia el idioma, lo guarda (si save) y publica LanguageChanged. Lo llama el menú de opciones (E25).
        /// save = false solo para tests.
        /// </summary>
        public static void SetLanguage(Language lang, bool save = true)
        {
            EnsureInit();
            if (save)
            {
                PlayerPrefs.SetString(PrefsKey, Code(lang));
                PlayerPrefs.Save();   // en WebGL esto lo lleva a IndexedDB
            }
            if (lang == current) return;
            current = lang;
            EventBus.Publish(new LanguageChanged(Code(lang)));
        }

        public static string Code(Language lang) => lang == Language.En ? "en" : "es";

        /// <summary>Separador decimal del idioma actual: ',' en español, '.' en inglés.</summary>
        public static char DecimalSeparator => Current == Language.En ? '.' : ',';

        /// <summary>"día" / "días" (o "day" / "days") según n.</summary>
        public static string Days(int n) => T(n == 1 ? "common.day" : "common.days");

        public static bool TryParseCode(string code, out Language lang)
        {
            lang = Language.Es;
            if (string.IsNullOrEmpty(code)) return false;
            string c = code.Trim().ToLowerInvariant();
            if (c.StartsWith("es")) { lang = Language.Es; return true; }
            if (c.StartsWith("en")) { lang = Language.En; return true; }
            return false;
        }

        /// <summary>Idioma por defecto según el del sistema (en WebGL, Unity lo saca del navegador).</summary>
        public static Language DetectDefault(SystemLanguage system)
        {
            switch (system)
            {
                case SystemLanguage.Spanish:
                case SystemLanguage.Catalan:
                case SystemLanguage.Basque:
                    return Language.Es;
                default:
                    return Language.En;
            }
        }

        // ---------- Carga ----------

        /// <summary>Vuelve a leer la tabla de Resources y el idioma guardado.</summary>
        public static void Reload()
        {
            initialized = false;
            EnsureInit();
        }

        /// <summary>Carga la tabla desde un texto CSV (sustituye la actual). Para tests y herramientas; no toca el idioma.</summary>
        public static void LoadFromCsv(string csv)
        {
            if (!initialized) { current = LoadSavedOrDefault(); initialized = true; }
            table = BuildTable(csv);
            warned.Clear();
        }

        private static void EnsureInit()
        {
            if (initialized) return;
            initialized = true;
            warned.Clear();
            current = LoadSavedOrDefault();

            var asset = Resources.Load<TextAsset>(TableResource);
            if (asset == null)
            {
                Debug.LogWarning($"[Loc] No se encuentra Resources/{TableResource}.csv: todos los textos saldrán como su clave.");
                table = new Dictionary<string, string[]>();
                return;
            }
            table = BuildTable(asset.text);
        }

        private static Language LoadSavedOrDefault()
        {
            string saved = PlayerPrefs.GetString(PrefsKey, "");
            if (TryParseCode(saved, out var lang)) return lang;
            return DetectDefault(Application.systemLanguage);
        }

        private static Dictionary<string, string[]> BuildTable(string csv)
        {
            var result = new Dictionary<string, string[]>();
            var rows = ParseCsv(csv);
            if (rows.Count == 0) return result;

            // Cabecera: columnas por nombre (key, es, en); se puede añadir más columnas (p. ej. "notas") o reordenarlas.
            var header = rows[0];
            int keyCol = -1;
            var langCol = new int[LanguageCount];
            for (int l = 0; l < LanguageCount; l++) langCol[l] = -1;
            for (int c = 0; c < header.Count; c++)
            {
                string h = header[c].Trim().ToLowerInvariant();
                if (h == "key" || h == "clave") keyCol = c;
                else if (TryParseCode(h, out var lang) && h.Length == 2) langCol[(int)lang] = c;
            }
            if (keyCol < 0)
            {
                Debug.LogWarning($"[Loc] La primera fila de {TableResource}.csv debe ser la cabecera: key,es,en");
                return result;
            }

            for (int r = 1; r < rows.Count; r++)
            {
                var row = rows[r];
                string key = keyCol < row.Count ? row[keyCol].Trim() : "";
                if (key.Length == 0 || key[0] == '#') continue;

                var texts = new string[LanguageCount];
                for (int l = 0; l < LanguageCount; l++)
                {
                    int c = langCol[l];
                    texts[l] = c >= 0 && c < row.Count ? row[c] : "";
                }
                if (result.ContainsKey(key))
                {
                    Debug.LogWarning($"[Loc] Clave repetida en {TableResource}.csv: '{key}' (fila {r + 1}). Se queda la primera.");
                    continue;
                }
                result.Add(key, texts);
            }
            return result;
        }

        /// <summary>
        /// Lee CSV (RFC 4180): campos entre comillas con comas, saltos de línea y "" dentro. Admite BOM y separador ';'
        /// (Excel en español) si la cabecera lo usa. Devuelve las filas no vacías.
        /// </summary>
        public static List<List<string>> ParseCsv(string text)
        {
            var rows = new List<List<string>>();
            if (string.IsNullOrEmpty(text)) return rows;
            if (text[0] == '﻿') text = text.Substring(1);

            char sep = DetectSeparator(text);
            var row = new List<string>();
            var field = new StringBuilder();
            bool inQuotes = false;
            bool fieldStarted = false;

            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (inQuotes)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                        else inQuotes = false;
                    }
                    else if (ch != '\r') field.Append(ch);
                    continue;
                }

                if (ch == '"' && !fieldStarted) { inQuotes = true; fieldStarted = true; }
                else if (ch == sep) { row.Add(field.ToString()); field.Clear(); fieldStarted = false; }
                else if (ch == '\n') { EndRow(rows, row, field); row = new List<string>(); fieldStarted = false; }
                else if (ch != '\r') { field.Append(ch); fieldStarted = true; }
            }
            EndRow(rows, row, field);
            return rows;
        }

        private static void EndRow(List<List<string>> rows, List<string> row, StringBuilder field)
        {
            row.Add(field.ToString());
            field.Clear();
            bool empty = true;
            foreach (var f in row) if (f.Trim().Length > 0) { empty = false; break; }
            if (!empty) rows.Add(row);
        }

        private static char DetectSeparator(string text)
        {
            int end = text.IndexOf('\n');
            string first = end < 0 ? text : text.Substring(0, end);
            return first.IndexOf(';') >= 0 && first.IndexOf(',') < 0 ? ';' : ',';
        }

        private static void WarnOnce(string id, string message)
        {
            if (warned.Add(id)) Debug.LogWarning(message);
        }

        // ---------- Arranque ----------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            initialized = false;
            table = null;
            warned.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            EnsureInit();
            // Ganchos de áreas que ya tenían su propia tabla de textos. Las demás llaman a Loc.T directamente.
            TutorialTexts.Resolver = key => Has(key) ? T(key) : null;   // E22
        }
    }
}
