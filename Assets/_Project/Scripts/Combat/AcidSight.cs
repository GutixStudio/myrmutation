using System;
using Myrmutation.Building;
using UnityEngine;

namespace Myrmutation.Combat
{
    /// <summary>
    /// C14 · Línea de visión de la Glándula ácida sobre el NestGrid: un segmento está libre si TODAS las casillas que
    /// atraviesa están abiertas (túnel, sala o superficie). Recorre las casillas una a una (algoritmo de rejilla), así que
    /// no se le escapa ni una esquina. El proyectil usa lo mismo para saber dónde choca con la tierra.
    /// Sin NestGrid en la escena (escenas de prueba) todo está abierto.
    /// </summary>
    public static class AcidSight
    {
        /// <summary>¿Están abiertas todas las casillas entre a y b?</summary>
        public static bool IsClear(Vector3 a, Vector3 b) => !FirstBlocked(a, b, out _, out _);

        /// <summary>Primera casilla cerrada del segmento a→b. t = fracción (0-1) del segmento en la que se entra en ella.</summary>
        public static bool FirstBlocked(Vector3 a, Vector3 b, out float t, out Vector3 hit)
        {
            var grid = NestGrid.Instance;
            if (grid == null) { t = 1f; hit = b; return false; }
            return FirstBlocked(a, b, grid.transform.position, grid.CellSize, c => NestGrid.IsOpen(grid.Get(c)), out t, out hit);
        }

        /// <summary>
        /// Lo mismo con la rejilla dada a mano (origin = esquina de la casilla (0,0)). Fuera de Play no hay NestGrid:
        /// los tests usan este.
        /// </summary>
        public static bool FirstBlocked(Vector3 a, Vector3 b, Vector3 origin, float cellSize, Func<Vector2Int, bool> isOpen,
                                        out float t, out Vector3 hit)
        {
            float inv = 1f / Mathf.Max(0.0001f, cellSize);
            var pa = new Vector2((a.x - origin.x) * inv, (a.y - origin.y) * inv);
            var pb = new Vector2((b.x - origin.x) * inv, (b.y - origin.y) * inv);

            int x = Mathf.FloorToInt(pa.x), y = Mathf.FloorToInt(pa.y);
            int endX = Mathf.FloorToInt(pb.x), endY = Mathf.FloorToInt(pb.y);
            float dx = pb.x - pa.x, dy = pb.y - pa.y;
            int stepX = dx >= 0f ? 1 : -1, stepY = dy >= 0f ? 1 : -1;

            float deltaX = Mathf.Abs(dx) > 1e-6f ? Mathf.Abs(1f / dx) : float.PositiveInfinity;
            float deltaY = Mathf.Abs(dy) > 1e-6f ? Mathf.Abs(1f / dy) : float.PositiveInfinity;
            float maxX = float.IsInfinity(deltaX) ? float.PositiveInfinity : (dx > 0f ? (x + 1 - pa.x) : (pa.x - x)) * deltaX;
            float maxY = float.IsInfinity(deltaY) ? float.PositiveInfinity : (dy > 0f ? (y + 1 - pa.y) : (pa.y - y)) * deltaY;

            float entry = 0f;
            int guard = Mathf.Abs(endX - x) + Mathf.Abs(endY - y) + 3;
            while (true)
            {
                if (!isOpen(new Vector2Int(x, y)))
                {
                    t = Mathf.Clamp01(entry);
                    hit = Vector3.Lerp(a, b, t);
                    return true;
                }
                if ((x == endX && y == endY) || guard-- <= 0) break;

                if (maxX < maxY) { entry = maxX; maxX += deltaX; x += stepX; }
                else { entry = maxY; maxY += deltaY; y += stepY; }
                if (entry > 1f) break;   // ya se ha salido del segmento
            }
            t = 1f;
            hit = b;
            return false;
        }
    }
}
