using Myrmutation.Core;
using UnityEngine;

namespace Myrmutation.Flies
{
    /// <summary>
    /// D15 · Dibujos provisionales de la mosca hasta que llegue el arte: pixel art hecho por código, mirando a la derecha,
    /// con las alas arriba, abajo y plegadas (posada). Misma escala que las hormigas (PixelArt.PPU).
    /// </summary>
    public static class FlyArt
    {
        private static Sprite up, down, landed;

        public static Sprite WingsUp => up != null ? up : up = Make(UpRows, "MoscaAlasArribaProvisional");
        public static Sprite WingsDown => down != null ? down : down = Make(DownRows, "MoscaAlasAbajoProvisional");
        public static Sprite Landed => landed != null ? landed : landed = Make(LandedRows, "MoscaPosadaProvisional");

        // '.' transparente · 'k' cuerpo · 'g' brillo del cuerpo · 'r' ojo · 'w' ala · 'l' pata
        private static readonly string[] UpRows =
        {
            "....wwww..........",
            "...wwwwww.........",
            "...wwwwww.........",
            "....wwww.kk.......",
            "...kkkkkkkkgk.....",
            "..kkkkkkkkkkkkrr..",
            "..kkkkkkkkkkkkrr..",
            "...kkkkkkkkkkk....",
            ".....l..l..l......",
            "....l...l...l.....",
        };

        private static readonly string[] DownRows =
        {
            "..................",
            "..................",
            "..................",
            "..........kk......",
            "...kkkkkkkkgk.....",
            "..kkkkkkkkkkkkrr..",
            "..kkkkkkkkkkkkrr..",
            "..wwkkkkkkkkkk....",
            ".wwwwwkl..l.l.....",
            "..wwwww.l..l......",
        };

        private static readonly string[] LandedRows =
        {
            "..................",
            "..................",
            "..................",
            "..................",
            "..................",
            "....wwwwwwww......",
            "...kwwwwwwwwkgrr..",
            "..kkkkkkkkkkkkrr..",
            "...kl..kl..kl.....",
            "..l...l...l.......",
        };

        private static Color ColorOf(char c)
        {
            switch (c)
            {
                case 'k': return new Color(0.16f, 0.17f, 0.20f);
                case 'g': return new Color(0.30f, 0.40f, 0.46f);
                case 'r': return new Color(0.78f, 0.15f, 0.12f);
                case 'w': return new Color(0.86f, 0.93f, 0.99f, 0.75f);
                case 'l': return new Color(0.09f, 0.09f, 0.11f);
                default:  return Color.clear;
            }
        }

        private static Sprite Make(string[] rows, string name)
        {
            int h = rows.Length, w = rows[0].Length;
            var tex = new Texture2D(w, h) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, h - 1 - y, ColorOf(rows[y][x]));   // la fila 0 es la de arriba
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), PixelArt.PPU);
            sprite.name = name;
            return sprite;
        }
    }
}
