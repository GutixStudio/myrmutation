using System;
using System.Collections.Generic;
using UnityEngine;

namespace Myrmutation.Onboarding
{
    /// <summary>
    /// E22 · ¿Llega el túnel? Búsqueda por anchura, sin depender de la escena (se prueba con una rejilla de mentira):
    /// desde las casillas de partida (el nido) se avanza por las casillas por las que se puede pasar, y se mira si se
    /// alcanza alguna casilla de los destinos (las zonas de entrada de una sala). Se usa para no dar por bueno
    /// "cualquier túnel" en el paso de conectar la sala: tiene que unir el nido con su entrada.
    /// </summary>
    public static class TutorialReach
    {
        // Se reutilizan entre llamadas (se llama unas 3 veces por segundo): sin basura que luego recoja el GC en WebGL.
        private static bool[] seenBuffer = new bool[0];
        private static readonly Queue<Vector2Int> queue = new Queue<Vector2Int>();

        /// <summary>
        /// True si desde alguna de 'seeds' se llega a alguna casilla de 'targets' pasando solo por casillas con
        /// passable(c) cierto (se mueve en 8 direcciones, como el pincel de túneles). La rejilla va de (0,0) a
        /// (width-1, height-1): lo de fuera no cuenta.
        /// </summary>
        public static bool Reaches(int width, int height, IReadOnlyList<Vector2Int> seeds,
                                   Func<Vector2Int, bool> passable, IReadOnlyList<RectInt> targets)
        {
            if (width <= 0 || height <= 0 || seeds == null || passable == null || targets == null || targets.Count == 0)
                return false;

            int size = width * height;
            if (seenBuffer.Length < size) seenBuffer = new bool[size];
            else Array.Clear(seenBuffer, 0, size);
            var seen = seenBuffer;
            queue.Clear();
            foreach (var s in seeds)
            {
                if (!Inside(s, width, height) || seen[s.y * width + s.x]) continue;
                seen[s.y * width + s.x] = true;
                queue.Enqueue(s);
            }

            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                if (InAny(targets, c)) return true;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        var n = new Vector2Int(c.x + dx, c.y + dy);
                        if (!Inside(n, width, height) || seen[n.y * width + n.x]) continue;
                        seen[n.y * width + n.x] = true;   // se marca aunque no se pueda pasar: no se vuelve a preguntar
                        if (passable(n)) queue.Enqueue(n);
                    }
            }
            return false;
        }

        private static bool Inside(Vector2Int c, int width, int height) => c.x >= 0 && c.y >= 0 && c.x < width && c.y < height;

        private static bool InAny(IReadOnlyList<RectInt> rects, Vector2Int c)
        {
            for (int i = 0; i < rects.Count; i++)
                if (rects[i].Contains(c)) return true;
            return false;
        }
    }
}
