using System.Collections.Generic;
using UnityEngine;

namespace Myrmutation.Onboarding
{
    /// <summary>
    /// E22 · Dibujos del tutorial hechos por código: el busto de la Dra. Coleóptera y la flecha. Son PLACEHOLDERS hasta que
    /// haya arte (F21): cuando exista, basta con poner los sprites en Assets/_Project/Resources/Tutorial/ con estos nombres
    /// (importados como Sprite, Filter Mode Point) y se usan solos, sin tocar código:
    ///   · DraColeoptera  (busto, mira de frente; se enseña a unos 150 px de alto)
    ///   · Flecha         (apunta HACIA ABAJO; se gira sola hacia donde haga falta)
    /// </summary>
    public static class TutorialArt
    {
        public const string BustResource = "Tutorial/DraColeoptera";
        public const string ArrowResource = "Tutorial/Flecha";

        // Paleta de los dibujos de abajo ('.' = transparente).
        private static readonly Dictionary<char, Color32> Palette = new Dictionary<char, Color32>
        {
            { 'k', new Color32(0x2B, 0x1B, 0x12, 255) },   // contorno
            { 'g', new Color32(0x3F, 0x9B, 0x5B, 255) },   // caparazón
            { 'G', new Color32(0x7F, 0xD0, 0x8A, 255) },   // brillo del caparazón
            { 'd', new Color32(0x24, 0x66, 0x3C, 255) },   // sombra del caparazón
            { 'w', new Color32(0xF4, 0xF1, 0xEA, 255) },   // bata y ojos
            { 's', new Color32(0xC9, 0xC5, 0xBA, 255) },   // sombra de la bata
            { 'y', new Color32(0xF2, 0xC9, 0x4C, 255) },   // dorado
            { 'r', new Color32(0x8A, 0x5A, 0x2B, 255) },   // mandíbulas
        };

        // Escarabajo científico con gafas y bata, 28 x 28.
        private static readonly string[] BustRows =
        {
            "..kyyk................kyyk..",
            "...kkk................kkk...",
            "......k..............k......",
            ".......k..kkkkkkkk..k.......",
            "........kkGgggdgggkk........",
            ".......kGGGGGgdgggggk.......",
            "......kGGGGGGGdggggggk......",
            ".....kggGGGGGgdgggggggk.....",
            "....kggggkGgggdgggkggggk....",
            "....kggkkkkkggggkkkkkggk....",
            "....kgkkwwwkkggkkwwwkkgk....",
            "....kgkwwwwwkggkwwwwwkgk....",
            ".....kkwwwkwkkkkwwwkwkk.....",
            "....kgkwwkkwkggkwwkkwkdk....",
            "....kgkkwwwkkggkkwwwkkdk....",
            "....kggkkkkkggggkkkkkgdk....",
            ".....kgggkggggggggkggdk.....",
            "......kgggggggggggggdk......",
            ".......kgggggggggggdk.......",
            "........kkgrrggdrrkk........",
            ".......kkkkrkkkkkrkkk.......",
            "......kwwwwwsssswwwwwk......",
            ".....kwwwwwwsssswwwsssk.....",
            "...kkwwwwwwwsssswwwsssskk...",
            "..kwwwwwwwwwwsswwwwssssssk..",
            ".kwwwwwywwwwwsswwwwsssssssk.",
            "kwwwwwwywwwwwwwwwwwssssssssk",
            "wwwwwwwwwwwwwwwwwwwsssssssss"
        };

        // Flecha hacia abajo, 13 x 14.
        private static readonly string[] ArrowRows =
        {
            "...kkkkkkk...",
            "...kyyyyyk...",
            "...kyyyyyk...",
            "...kywyyyk...",
            "...kywyyyk...",
            "...kyyyyyk...",
            "kkkkyyyyykkkk",
            "kyyyyyyyyyyyk",
            ".kyyywyyyyyk.",
            "..kyywyyyyk..",
            "...kyyyyyk...",
            "....kyyyk....",
            ".....kyk.....",
            "......k......"
        };

        private static Sprite bust, arrow;

        public static Sprite Bust()
        {
            if (bust == null) bust = Resources.Load<Sprite>(BustResource);
            if (bust == null) bust = FromRows(BustRows, 100f);
            return bust;
        }

        public static Sprite Arrow()
        {
            if (arrow == null) arrow = Resources.Load<Sprite>(ArrowResource);
            if (arrow == null) arrow = FromRows(ArrowRows, 100f);
            return arrow;
        }

        /// <summary>Tamaño en píxeles del dibujo de la flecha (para escalarla en pantalla sin deformarla).</summary>
        public static Vector2 ArrowPixels()
        {
            var s = Arrow();
            return s != null ? s.rect.size : new Vector2(13f, 14f);
        }

        private static Sprite FromRows(string[] rows, float pixelsPerUnit)
        {
            int h = rows.Length;
            int w = rows[0].Length;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "TutorialArt",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontUnloadUnusedAsset,
            };
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    char c = x < rows[y].Length ? rows[y][x] : '.';
                    // La fila 0 del texto es la de arriba; en la textura, la de abajo.
                    pixels[(h - 1 - y) * w + x] = Palette.TryGetValue(c, out var color) ? color : new Color32(0, 0, 0, 0);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            var sprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), pixelsPerUnit);
            sprite.name = "TutorialArt";
            sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sprite;
        }
    }
}
