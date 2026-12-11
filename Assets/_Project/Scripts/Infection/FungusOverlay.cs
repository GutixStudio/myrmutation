using Myrmutation.Ants;
using Myrmutation.Core;
using UnityEngine;

namespace Myrmutation.Infection
{
    /// <summary>
    /// D14 · Tallo del parásito (Ophiocordyceps) en la cabeza de la hormiga infectada. Placeholder dibujado por código (un tallo con la punta
    /// hinchada, como el de Ophiocordyceps) hasta que llegue el arte de F21: cuando exista, basta con asignar
    /// 'OverrideSprite' desde InfectionEvent (overlaySprite).
    /// Va como hijo del Visual de la hormiga, así que gira y se voltea con ella.
    /// </summary>
    public static class FungusOverlay
    {
        /// <summary>Si se asigna (InfectionEvent), se usa este sprite en vez del placeholder.</summary>
        public static Sprite OverrideSprite;

        private static Sprite placeholder;

        public static GameObject Attach(Ant ant)
        {
            if (ant == null) return null;
            var visual = ant.transform.Find("Visual");
            Transform parent = visual != null ? visual : ant.transform;

            var go = new GameObject("Parásito (Ophiocordyceps)");
            go.transform.SetParent(parent, false);

            // Encima de la cabeza (delante y arriba del lienzo de la hormiga).
            var look = ant.GetComponentInChildren<AntVisual>();
            float top = look != null ? look.Top : 0.25f;
            float front = look != null ? look.Width * 0.3f : 0.12f;
            go.transform.localPosition = new Vector3(front, top - 2f / PixelArt.PPU, -0.01f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = OverrideSprite != null ? OverrideSprite : Placeholder();

            // Por delante de todas las capas de la hormiga.
            int order = 0;
            int layer = 0;
            foreach (var r in ant.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (r == sr) continue;
                if (r.sortingOrder >= order) { order = r.sortingOrder; layer = r.sortingLayerID; }
            }
            sr.sortingLayerID = layer;
            sr.sortingOrder = order + 1;
            return go;
        }

        // 7 × 12 px: tallo beige que sale de la cabeza, inclinado hacia delante, con la punta del parásito naranja.
        private static Sprite Placeholder()
        {
            if (placeholder != null) return placeholder;
            const int w = 7, h = 12;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var clear = new Color32(0, 0, 0, 0);
            var stalk = new Color32(222, 205, 160, 255);
            var shade = new Color32(176, 150, 104, 255);
            var cap = new Color32(214, 120, 48, 255);
            var capDark = new Color32(150, 74, 30, 255);
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = clear;
            void Set(int x, int y, Color32 c) { if (x >= 0 && x < w && y >= 0 && y < h) px[y * w + x] = c; }

            // Tallo (de abajo arriba, torciéndose hacia delante).
            int[] stalkX = { 1, 1, 2, 2, 2, 3, 3, 3 };
            for (int y = 0; y < stalkX.Length; y++) { Set(stalkX[y], y, stalk); Set(stalkX[y] - 1, y, shade); }
            // Punta del parásito.
            for (int y = 8; y < 12; y++)
                for (int x = 2; x < 7; x++)
                {
                    bool corner = (y == 8 || y == 11) && (x == 2 || x == 6);
                    if (!corner) Set(x, y, y == 8 || x == 2 ? capDark : cap);
                }
            Set(4, 10, new Color32(245, 190, 120, 255));   // brillo

            tex.SetPixels32(px);
            tex.Apply();
            placeholder = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.2f, 0f), PixelArt.PPU);
            placeholder.name = "Parásito (placeholder)";
            return placeholder;
        }
    }
}
