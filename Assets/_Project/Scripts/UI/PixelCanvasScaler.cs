using UnityEngine;
using UnityEngine.UI;

namespace Myrmutation.UI
{
    /// <summary>
    /// Base de la UI en pixel art (A13): pone el CanvasScaler en Constant Pixel Size con un factor entero
    /// (alto de pantalla / 270, entre 2 y 6), así cada píxel de la UI mide un número entero de píxeles de pantalla.
    /// Se recalcula al cambiar la resolución. Aún no se pone en ningún Canvas: los paneles actuales están pensados
    /// para Scale With Screen Size a 1920 × 1080 y se verían enormes.
    /// </summary>
    [RequireComponent(typeof(CanvasScaler))]
    public class PixelCanvasScaler : MonoBehaviour
    {
        [Tooltip("Alto de referencia de la UI en píxeles de arte")]
        [SerializeField] private int referenceHeight = 270;
        [SerializeField] private int minScale = 2;
        [SerializeField] private int maxScale = 6;

        private CanvasScaler scaler;
        private int lastHeight = -1;

        private void Awake()
        {
            scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        }

        private void Update()
        {
            if (Screen.height == lastHeight) return;
            lastHeight = Screen.height;
            scaler.scaleFactor = ScaleFor(Screen.height, referenceHeight, minScale, maxScale);
        }

        /// <summary>clamp(round(alto / referencia), min, max).</summary>
        public static int ScaleFor(int screenHeight, int referenceHeight, int min, int max) =>
            Mathf.Clamp(Mathf.RoundToInt(screenHeight / (float)referenceHeight), min, max);
    }
}
