using System.Collections.Generic;
using Myrmutation.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Myrmutation.Onboarding
{
    /// <summary>
    /// E22 · Encuentra lo que la flecha del tutorial tiene que señalar (botones del HUD, salas, hormigas) sin necesitar
    /// referencias en la escena: busca por nombre de objeto y se acuerda del resultado (rebusca cada 0,4 s, no cada frame).
    /// Si algo no existe o no está activo, devuelve null / sin objetivo: el tutorial sigue, solo sin flecha.
    ///
    /// Nombres que busca (los de Game.unity y sus prefabs): BuildButton, ConfirmButton, RoomButton, GhostConfirmButton,
    /// NurseryTab, NurseryBar, MinorButton, MediaButton, MajorButton, ExpeditionTab, SendButton, FoodText, HudDetail y las
    /// tarjetas RoomCard(Clone) de la lista de salas. Si alguien los renombra, el tutorial lo avisa en la consola (una vez).
    /// </summary>
    public static class TutorialTargets
    {
        private struct Entry
        {
            public Component Comp;
            public float NextScan;
        }

        private const float RescanSeconds = 0.4f;

        private static readonly Dictionary<string, Entry> cache = new Dictionary<string, Entry>();
        private static readonly HashSet<string> warned = new HashSet<string>();
        private static readonly Vector3[] corners = new Vector3[4];

        /// <summary>Olvida lo buscado (al empezar la partida).</summary>
        public static void ClearCache()
        {
            cache.Clear();
            warned.Clear();
        }

        // ================= BUSCAR =================

        /// <summary>Componente T activo cuyo objeto se llama 'objectName'. Null si no hay.</summary>
        public static T Find<T>(string objectName) where T : Component
        {
            string key = typeof(T).Name + ":" + objectName;
            cache.TryGetValue(key, out var entry);
            if (entry.Comp != null && entry.Comp.gameObject.activeInHierarchy) return entry.Comp as T;
            if (Time.unscaledTime < entry.NextScan) return null;

            T found = null;
            foreach (var c in Object.FindObjectsByType<T>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (c.name == objectName) { found = c; break; }
            }
            cache[key] = new Entry { Comp = found, NextScan = Time.unscaledTime + RescanSeconds };
            return found;
        }

        /// <summary>
        /// Botón activo cuyo nombre empieza por 'namePrefix' y que lleva el texto 'textContains' (tarjetas de la lista de salas).
        /// Si ninguno lleva ese texto, el primero con ese nombre. Null si no hay ninguno.
        /// </summary>
        public static Button FindCard(string namePrefix, string textContains)
        {
            string key = "card:" + namePrefix + ":" + textContains;
            cache.TryGetValue(key, out var entry);
            if (entry.Comp != null && entry.Comp.gameObject.activeInHierarchy) return entry.Comp as Button;
            if (Time.unscaledTime < entry.NextScan) return null;

            Button first = null, match = null;
            foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!b.name.StartsWith(namePrefix)) continue;
                if (first == null) first = b;
                if (string.IsNullOrEmpty(textContains)) continue;
                foreach (var t in b.GetComponentsInChildren<TMP_Text>(false))
                {
                    if (t.text != null && t.text.Contains(textContains)) { match = b; break; }
                }
                if (match != null) break;
            }
            var chosen = match != null ? match : first;
            cache[key] = new Entry { Comp = chosen, NextScan = Time.unscaledTime + RescanSeconds };
            return chosen;
        }

        /// <summary>Botón activo con ese texto en su etiqueta (p. ej. "Devorar"). Null si no hay.</summary>
        public static Button FindByLabel(string label)
        {
            string key = "label:" + label;
            cache.TryGetValue(key, out var entry);
            if (entry.Comp != null && entry.Comp.gameObject.activeInHierarchy) return entry.Comp as Button;
            if (Time.unscaledTime < entry.NextScan) return null;

            Button found = null;
            foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var t = b.GetComponentInChildren<TMP_Text>(false);
                if (t != null && t.text != null && t.text.Trim() == label) { found = b; break; }
            }
            cache[key] = new Entry { Comp = found, NextScan = Time.unscaledTime + RescanSeconds };
            return found;
        }

        /// <summary>Avisa una sola vez por consola de que no se encuentra algo que el tutorial quería señalar.</summary>
        public static void WarnMissing(string what)
        {
            if (warned.Add(what)) Debug.LogWarning($"[Tutorial] No encuentro '{what}' en la escena: el paso sigue, pero sin flecha. ¿Lo han renombrado?");
        }

        // ================= OBJETIVOS =================

        /// <summary>El rectángulo en pantalla de un elemento de la UI. Sin objetivo si no está activo.</summary>
        public static TutorialTarget Of(Component component)
        {
            if (component == null) return default;
            var rt = component.transform as RectTransform;
            if (rt == null || !rt.gameObject.activeInHierarchy) return default;

            var canvas = rt.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            rt.GetWorldCorners(corners);
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
            Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            return TutorialTarget.FromRect(Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y)));
        }

        /// <summary>El rectángulo que abarca varios elementos de la UI (los que no estén activos se ignoran).</summary>
        public static TutorialTarget Union(params Component[] components)
        {
            bool any = false;
            float xMin = 0f, yMin = 0f, xMax = 0f, yMax = 0f;
            foreach (var c in components)
            {
                var t = Of(c);
                if (!t.Valid) continue;
                var r = t.ScreenRect;
                if (!any) { xMin = r.xMin; yMin = r.yMin; xMax = r.xMax; yMax = r.yMax; any = true; }
                else
                {
                    xMin = Mathf.Min(xMin, r.xMin); yMin = Mathf.Min(yMin, r.yMin);
                    xMax = Mathf.Max(xMax, r.xMax); yMax = Mathf.Max(yMax, r.yMax);
                }
            }
            return any ? TutorialTarget.FromRect(Rect.MinMaxRect(xMin, yMin, xMax, yMax)) : default;
        }

        /// <summary>Un punto del mundo (con un margen en píxeles alrededor). Sin objetivo si no hay cámara o está detrás de ella.</summary>
        public static TutorialTarget AtWorld(Vector3 world, float radiusPixels = 56f)
        {
            var cam = Camera.main;
            if (cam == null) return default;
            Vector3 s = cam.WorldToScreenPoint(world);
            if (s.z < 0f) return default;
            return TutorialTarget.FromRect(new Rect(s.x - radiusPixels, s.y - radiusPixels, radiusPixels * 2f, radiusPixels * 2f));
        }

        /// <summary>Una sala (donde entran a trabajar las hormigas). Sin objetivo si no existe.</summary>
        public static TutorialTarget AtRoom(Room room) =>
            room == null ? default : AtWorld(room.WorkPosition, 110f);

        /// <summary>Una hormiga viva. Sin objetivo si no existe o ha muerto.</summary>
        public static TutorialTarget AtAnt(Ant ant) =>
            ant == null || !ant.IsAlive ? default : AtWorld(ant.transform.position, 56f);
    }
}
