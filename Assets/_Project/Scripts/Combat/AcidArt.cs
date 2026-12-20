using UnityEngine;

namespace Myrmutation.Combat
{
    /// <summary>
    /// C14 · Arte PROVISIONAL de la Glándula ácida, dibujado por código hasta que llegue el arte real:
    /// una gota de 4 × 4 píxeles y una salpicadura de 3 fotogramas (8 × 8). Pixel art: sin suavizado.
    /// Cuando haya sprites de verdad, basta con cambiar estas dos propiedades para que devuelvan los suyos.
    /// </summary>
    public static class AcidArt
    {
        /// <summary>Píxeles por unidad: la gota (4 px) mide 0,125 u y la salpicadura (8 px) 0,25 u, una casilla.</summary>
        public const float PixelsPerUnit = 32f;
        public const int DropSize = 4;
        public const int SplashSize = 8;
        public const int SplashFrameCount = 3;

        private static readonly Color32 Acid = new Color32(150, 215, 60, 255);
        private static readonly Color32 Light = new Color32(215, 250, 130, 255);
        private static readonly Color32 Faint = new Color32(150, 215, 60, 150);

        private static Sprite drop;
        private static Sprite[] splash;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { drop = null; splash = null; }

        /// <summary>Gota 4 × 4: un cuadrito verde ácido con un brillo.</summary>
        public static Sprite Drop
        {
            get
            {
                if (drop != null) return drop;
                var px = new Color32[DropSize * DropSize];
                for (int y = 0; y < DropSize; y++)
                    for (int x = 0; x < DropSize; x++)
                    {
                        bool corner = (x == 0 || x == DropSize - 1) && (y == 0 || y == DropSize - 1);
                        px[y * DropSize + x] = corner ? new Color32(0, 0, 0, 0) : Acid;
                    }
                px[2 * DropSize + 1] = Light;   // brillo
                drop = Make("GotaAcidaProvisional", px, DropSize);
                return drop;
            }
        }

        /// <summary>Salpicadura: 3 fotogramas de 8 × 8 (chispa, círculo grande, gotitas sueltas).</summary>
        public static Sprite[] Splash
        {
            get
            {
                if (splash != null) return splash;
                splash = new Sprite[SplashFrameCount];
                for (int f = 0; f < SplashFrameCount; f++)
                {
                    var px = new Color32[SplashSize * SplashSize];
                    switch (f)
                    {
                        case 0:   // chispa pequeña en el centro
                            Fill(px, 3, 3, 2, 2, Light);
                            Fill(px, 2, 3, 1, 2, Acid); Fill(px, 5, 3, 1, 2, Acid);
                            Fill(px, 3, 2, 2, 1, Acid); Fill(px, 3, 5, 2, 1, Acid);
                            break;
                        case 1:   // anillo grande con las gotas hacia fuera
                            Fill(px, 2, 2, 4, 4, Acid);
                            Fill(px, 3, 3, 2, 2, Light);
                            Fill(px, 0, 3, 1, 2, Acid); Fill(px, 7, 3, 1, 2, Acid);
                            Fill(px, 3, 0, 2, 1, Acid); Fill(px, 3, 7, 2, 1, Acid);
                            break;
                        default:  // gotitas sueltas y casi sin color
                            foreach (var p in new[] { new Vector2Int(0, 1), new Vector2Int(6, 0), new Vector2Int(7, 6), new Vector2Int(1, 7), new Vector2Int(4, 4) })
                                Fill(px, p.x, p.y, 1, 1, Faint);
                            break;
                    }
                    splash[f] = Make($"SalpicaduraAcidaProvisional_{f}", px, SplashSize);
                }
                return splash;
            }
        }

        private static void Fill(Color32[] px, int x, int y, int w, int h, Color32 c)
        {
            for (int j = y; j < y + h; j++)
                for (int i = x; i < x + w; i++)
                    if (i >= 0 && i < SplashSize && j >= 0 && j < SplashSize) px[j * SplashSize + i] = c;
        }

        private static Sprite Make(string name, Color32[] px, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = name
            };
            tex.SetPixels32(px);
            tex.Apply();
            var s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            s.name = name;
            return s;
        }
    }
}
