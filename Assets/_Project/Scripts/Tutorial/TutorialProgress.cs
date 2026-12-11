using System;
using System.Collections.Generic;
using UnityEngine;

namespace Myrmutation.Onboarding
{
    /// <summary>
    /// E22 · Lo que se guarda del tutorial entre partidas: qué pasos están hechos, si se saltó, cuántas partidas se han
    /// empezado y qué consejos sueltos ya se han visto. Va en PlayerPrefs (en WebGL, Unity lo lleva a IndexedDB), como el
    /// Mirmecodex, y se guarda al instante en cada cambio (en WebGL no se puede confiar en guardar al salir).
    ///
    /// La clase en sí no toca PlayerPrefs (se prueba con ToJson / FromJson). Lo guardado es Current, con Save y Reset.
    /// </summary>
    [Serializable]
    public class TutorialProgress
    {
        public const string PrefsKey = "myrmutation.tutorial.v1";

        public bool skipped;
        /// <summary>Partidas empezadas con el tutorial instalado (solo estadística).</summary>
        public int games;
        public List<string> chapters = new List<string>();
        public List<string> hints = new List<string>();

        // ---------- Pasos ----------
        public bool IsChapterDone(string id) => !string.IsNullOrEmpty(id) && chapters.Contains(id);

        /// <summary>Marca un paso como hecho. Devuelve true si era nuevo.</summary>
        public bool MarkChapter(string id)
        {
            if (string.IsNullOrEmpty(id) || chapters.Contains(id)) return false;
            chapters.Add(id);
            return true;
        }

        /// <summary>Todos los pasos de 'ids' hechos, o el tutorial saltado entero.</summary>
        public bool IsComplete(IEnumerable<string> ids)
        {
            if (skipped) return true;
            if (ids == null) return false;
            foreach (var id in ids)
                if (!chapters.Contains(id)) return false;
            return true;
        }

        /// <summary>
        /// Una partida nueva empieza de cero (la escena también), así que si la guía no se terminó ni se saltó, vuelve a
        /// empezar desde el primer paso: lo hecho en la partida anterior no cuenta. Devuelve true si borró algo.
        /// </summary>
        public bool BeginRun(IEnumerable<string> ids)
        {
            if (IsComplete(ids) || chapters.Count == 0) return false;
            chapters.Clear();
            return true;
        }

        // ---------- Consejos sueltos ----------
        public bool IsHintSeen(string id) => !string.IsNullOrEmpty(id) && hints.Contains(id);

        public bool MarkHint(string id)
        {
            if (string.IsNullOrEmpty(id) || hints.Contains(id)) return false;
            hints.Add(id);
            return true;
        }

        /// <summary>Los consejos sueltos salen cuando la guía ya no está: terminada o saltada. Mientras tanto manda la guía.</summary>
        public bool HintsEnabled(IEnumerable<string> ids) => IsComplete(ids);

        // ---------- JSON ----------
        public string ToJson() => JsonUtility.ToJson(this);

        /// <summary>Lee lo guardado. Con texto vacío o roto empieza de cero (nunca lanza).</summary>
        public static TutorialProgress FromJson(string json)
        {
            TutorialProgress p = null;
            if (!string.IsNullOrEmpty(json))
            {
                try { p = JsonUtility.FromJson<TutorialProgress>(json); }
                catch (Exception e) { Debug.LogWarning($"[Tutorial] No se pudo leer lo guardado; se empieza de cero. {e.Message}"); }
            }
            if (p == null) p = new TutorialProgress();
            if (p.chapters == null) p.chapters = new List<string>();
            if (p.hints == null) p.hints = new List<string>();
            if (p.games < 0) p.games = 0;
            return p;
        }

        // ================= LO GUARDADO (PlayerPrefs) =================

        private static TutorialProgress current;

        /// <summary>El progreso guardado (se lee una vez y se queda en memoria).</summary>
        public static TutorialProgress Current => current ?? (current = Load());

        public static TutorialProgress Load()
        {
            string json = "";
            try { json = PlayerPrefs.GetString(PrefsKey, ""); }
            catch (Exception e) { Debug.LogWarning($"[Tutorial] No se pudo leer PlayerPrefs: {e.Message}"); }
            return FromJson(json);
        }

        public static void Save()
        {
            try
            {
                PlayerPrefs.SetString(PrefsKey, Current.ToJson());
                PlayerPrefs.Save();   // en WebGL esto lleva los datos a IndexedDB
            }
            catch (Exception e) { Debug.LogWarning($"[Tutorial] No se pudo guardar: {e.Message}"); }
        }

        /// <summary>Olvida todo: el tutorial (y los consejos) vuelven a salir desde el principio. Es "Repetir tutorial".</summary>
        public static void Reset()
        {
            current = new TutorialProgress();
            Save();
        }

        // Sin recarga de dominio al entrar en Play, current se quedaría con lo de la sesión anterior.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => current = null;
    }
}
