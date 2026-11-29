using UnityEngine;

namespace Myrmutation.UI
{
    /// <summary>
    /// Ajusta este RectTransform (raíz de la UI, hijo directo de un Canvas a pantalla completa) a Screen.safeArea:
    /// la muesca y el indicador de inicio del iPhone quedan fuera. Se recalcula al cambiar la resolución o el safe area.
    /// Limitación: en WebGL (Safari, iframe de itch) Screen.safeArea suele devolver la pantalla entera (ver decisiones.md).
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform rt;
        private Rect lastSafe;
        private Vector2Int lastScreen;

        private void Update()
        {
            var screen = new Vector2Int(Screen.width, Screen.height);
            var safe = Screen.safeArea;
            if (safe == lastSafe && screen == lastScreen) return;
            lastSafe = safe;
            lastScreen = screen;
            Fit(safe, screen);
        }

        /// <summary>Ajusta las anclas al rectángulo seguro 'safe' de una pantalla de tamaño 'screen' (en píxeles).</summary>
        public void Fit(Rect safe, Vector2 screen)
        {
            if (rt == null) rt = (RectTransform)transform;
            Anchors(safe, screen, out var min, out var max);
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        /// <summary>Anclas (0..1) del rectángulo seguro dentro de la pantalla.</summary>
        public static void Anchors(Rect safe, Vector2 screen, out Vector2 min, out Vector2 max)
        {
            if (screen.x <= 0f || screen.y <= 0f) { min = Vector2.zero; max = Vector2.one; return; }
            min = new Vector2(Mathf.Clamp01(safe.xMin / screen.x), Mathf.Clamp01(safe.yMin / screen.y));
            max = new Vector2(Mathf.Clamp01(safe.xMax / screen.x), Mathf.Clamp01(safe.yMax / screen.y));
        }
    }
}
