using UnityEngine;

namespace Myrmutation.Core
{
    /// <summary>
    /// Base del pixel art (A13): 1 casilla (0,25 u) = 16 px de arte, así que 64 px por unidad.
    /// La lógica sigue en unidades continuas; solo el dibujo se ajusta a esta rejilla.
    /// </summary>
    public static class PixelArt
    {
        /// <summary>Píxeles de arte por unidad del mundo.</summary>
        public const int PPU = 64;

        /// <summary>Redondea x e y a la rejilla de 1/pixelsPerUnit (z no se toca).</summary>
        public static Vector3 Snap(Vector3 p, float pixelsPerUnit = PPU) =>
            new Vector3(Mathf.Round(p.x * pixelsPerUnit) / pixelsPerUnit, Mathf.Round(p.y * pixelsPerUnit) / pixelsPerUnit, p.z);
    }
}
