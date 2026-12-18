using Myrmutation.Core;
using UnityEngine;

namespace Myrmutation.Colony
{
    /// <summary>
    /// B12 · Dibujos provisionales de las crías (huevo, larva y pupa) hasta que llegue el arte de F22.
    /// Pixel art hecho por código, con el pivote abajo en el centro para que se apoyen en el suelo.
    /// </summary>
    public static class BroodSprites
    {
        private static Sprite egg, larva, pupa;

        public static Sprite Get(BroodStage stage)
        {
            switch (stage)
            {
                case BroodStage.Larva: return larva != null ? larva : larva = Make(LarvaRows, "CriaLarvaProvisional");
                case BroodStage.Pupa:  return pupa != null ? pupa : pupa = Make(PupaRows, "CriaPupaProvisional");
                default:               return egg != null ? egg : egg = Make(EggRows, "CriaHuevoProvisional");
            }
        }

        // '.' transparente · 'o' contorno · 'w' relleno · 'h' brillo · 's' segmento · 'd' cabeza
        private static readonly string[] EggRows =
        {
            "..oo..",
            ".ohwo.",
            "ohwwwo",
            "owwwwo",
            "owwwwo",
            "owwwwo",
            ".owwo.",
            "..oo..",
        };

        private static readonly string[] LarvaRows =
        {
            "..ooooo...",
            ".ohwswswo.",
            "owwswswwdo",
            "owwswswwdo",
            ".oooooooo.",
        };

        private static readonly string[] PupaRows =
        {
            "..oo..",
            ".odwo.",
            "owwwwo",
            "osssso",
            "owwwwo",
            "osssso",
            "owwwwo",
            "osssso",
            ".owwo.",
            "..oo..",
        };

        private static Color ColorOf(char c, string name)
        {
            bool isPupa = name.Contains("Pupa");
            switch (c)
            {
                case 'o': return isPupa ? new Color(0.45f, 0.33f, 0.20f) : new Color(0.55f, 0.50f, 0.42f);
                case 'w': return isPupa ? new Color(0.82f, 0.70f, 0.50f) : new Color(0.96f, 0.94f, 0.86f);
                case 'h': return Color.white;
                case 's': return isPupa ? new Color(0.68f, 0.56f, 0.38f) : new Color(0.86f, 0.82f, 0.70f);
                case 'd': return isPupa ? new Color(0.58f, 0.45f, 0.28f) : new Color(0.78f, 0.60f, 0.38f);
                default:  return Color.clear;
            }
        }

        private static Sprite Make(string[] rows, string name)
        {
            int h = rows.Length, w = rows[0].Length;
            var tex = new Texture2D(w, h) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, h - 1 - y, ColorOf(rows[y][x], name));   // la fila 0 es la de arriba
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), PixelArt.PPU);
            sprite.name = name;
            return sprite;
        }
    }
}
