using System.Collections.Generic;
using Myrmutation.Core;
using UnityEngine;

namespace Myrmutation.Building
{
    /// <summary>
    /// Arte de la superficie (F, Naroa): día, atardecer y noche, 1 px del arte = 1 px del juego. A la izquierda, el arte con el
    /// árbol y la boca del pozo, que sobresale leftOverhangPx por la izquierda del mapa; a su derecha, el de la derecha, repetido
    /// hasta cubrir el ancho (su borde izquierdo encaja con el derecho de los dos). Se dibuja encima del fondo de NestRenderer y
    /// debajo del Tilemap. El día siempre está debajo; el atardecer y la noche se funden encima según GameManager.DayProgress
    /// (sin GameManager, día fijo). Para un arte sin boca, drawMouth la pone con una pieza propia sobre las columnas del cráter.
    /// Va en el objeto del NestGrid.
    /// </summary>
    [RequireComponent(typeof(NestGrid))]
    public class SurfaceBackdrop : MonoBehaviour
    {
        [Header("Arte de la izquierda (con la boca del pozo)")]
        [SerializeField] private Sprite day;
        [SerializeField] private Sprite dusk;
        [SerializeField] private Sprite night;
        [Header("Arte de la derecha (se repite hasta cubrir el ancho)")]
        [SerializeField] private Sprite dayRight;
        [SerializeField] private Sprite duskRight;
        [SerializeField] private Sprite nightRight;
        [Tooltip("Píxeles que el arte de la izquierda sobresale por la izquierda del mapa: así su boca cae sobre las columnas del pozo")]
        [SerializeField] private int leftOverhangPx = 5;
        [Tooltip("Orden de dibujo del día; el atardecer va en +1 y la noche en +2. Encima del fondo del subsuelo (UndergroundBackdrop, −15/−14, o el de NestRenderer, −14) y debajo del Tilemap (−10)")]
        [SerializeField] private int sortingOrder = -13;

        [Header("Boca del pozo")]
        [Tooltip("Dibuja una boca propia sobre el cráter. Apagado: el arte de la izquierda ya la trae")]
        [SerializeField] private bool drawMouth;
        [Tooltip("Boca del pozo que atraviesa la hierba (arte de Naroa): centrada en el pozo, con su borde de abajo en el de abajo del " +
                 "arte de la superficie. Vacío: un negro provisional del ancho del pozo, desde mouthTopRow hasta abajo")]
        [SerializeField] private Sprite mouth;
        [Tooltip("Fila del arte de la superficie (desde arriba) donde empieza el negro provisional: 2 por encima de la línea de tierra (320)")]
        [SerializeField] private int mouthTopRow = 318;
        [Tooltip("Orden de dibujo de la boca: encima de las tres capas de la superficie (−13 a −11) y del Tilemap (−10, multiplica: " +
                 "el negro queda igual) y debajo de salas (3), grietas (8) y hormigas (10+)")]
        [SerializeField] private int mouthSortingOrder = -9;

        [Header("Ciclo (fracción del día, GameManager.DayProgress)")]
        [Tooltip("Empieza el fundido de día a atardecer")]
        [SerializeField, Range(0f, 1f)] private float duskStart = 0.55f;
        [Tooltip("Atardecer del todo")]
        [SerializeField, Range(0f, 1f)] private float duskFull = 0.65f;
        [Tooltip("Empieza el fundido de atardecer a noche")]
        [SerializeField, Range(0f, 1f)] private float nightStart = 0.70f;
        [Tooltip("Noche del todo")]
        [SerializeField, Range(0f, 1f)] private float nightFull = 0.80f;
        [Tooltip("Empieza el fundido de noche a día, que acaba al terminar el día (1)")]
        [SerializeField, Range(0f, 1f)] private float dawnStart = 0.92f;

        private readonly List<SpriteRenderer> duskRenderers = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> nightRenderers = new List<SpriteRenderer>();
        private Texture2D generatedTexture;
        private Sprite generatedMouth;

        /// <summary>Copias del arte, una tras otra, que hacen falta para cubrir mapWidthPx (como poco 1).</summary>
        public static int CopiesFor(int mapWidthPx, int artWidthPx) =>
            artWidthPx > 0 ? Mathf.Max(1, Mathf.CeilToInt(mapWidthPx / (float)artWidthPx)) : 1;

        private void Start()
        {
            var nest = GetComponent<NestGrid>();
            Vector3 topLeft = nest.transform.position + new Vector3(-leftOverhangPx / (float)PixelArt.PPU, nest.Height * nest.CellSize, 0f);
            int artPx = Mathf.RoundToInt(nest.Width * nest.CellSize * PixelArt.PPU) + leftOverhangPx;
            NewLayers(day, dayRight, 0, topLeft, artPx, null);
            NewLayers(dusk, duskRight, 1, topLeft, artPx, duskRenderers);
            NewLayers(night, nightRight, 2, topLeft, artPx, nightRenderers);
            if (drawMouth) NewMouth(nest, topLeft);
            Update();
        }

        private void OnDestroy()
        {
            if (generatedMouth != null) Destroy(generatedMouth);
            if (generatedTexture != null) Destroy(generatedTexture);
        }

        private void Update()
        {
            Vector2 a = AlphasAt(GameManager.Instance != null ? GameManager.Instance.DayProgress : 0f);
            SetAlpha(duskRenderers, a.x);
            SetAlpha(nightRenderers, a.y);
        }

        /// <summary>Opacidad del atardecer (x) y de la noche (y) en ese momento del día. Con la noche opaca, el atardecer se quita.</summary>
        private Vector2 AlphasAt(float t)
        {
            float duskAlpha = t < duskStart || t >= nightFull ? 0f : Mathf.InverseLerp(duskStart, duskFull, t);
            float nightAlpha = t < dawnStart ? Mathf.InverseLerp(nightStart, nightFull, t) : 1f - Mathf.InverseLerp(dawnStart, 1f, t);
            return new Vector2(duskAlpha, nightAlpha);
        }

        // El de la izquierda una vez y, desde su borde derecho, el de la derecha hasta cubrir widthPx (contados desde topLeft).
        private void NewLayers(Sprite left, Sprite right, int orderOffset, Vector3 topLeft, int widthPx, List<SpriteRenderer> into)
        {
            int leftPx = 0;
            if (left != null)
            {
                var sr = NewLayer(left, orderOffset, topLeft);
                into?.Add(sr);
                leftPx = Mathf.RoundToInt(left.rect.width);
            }
            if (right == null || leftPx >= widthPx) return;
            int rightPx = Mathf.RoundToInt(right.rect.width);
            for (int i = 0, n = CopiesFor(widthPx - leftPx, rightPx); i < n; i++)
            {
                var sr = NewLayer(right, orderOffset, topLeft + Vector3.right * ((leftPx + i * rightPx) / (float)PixelArt.PPU));
                into?.Add(sr);   // fuera del ?.: con into nulo (el día) la capa se crea igual
            }
        }

        // Colocado por los límites del sprite: da igual el pivote con el que se importe.
        private SpriteRenderer NewLayer(Sprite sprite, int orderOffset, Vector3 topLeft)
        {
            var go = new GameObject(sprite.name);
            go.transform.SetParent(transform, false);
            Bounds b = sprite.bounds;
            go.transform.position = topLeft - new Vector3(b.min.x, b.max.y, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder + orderOffset;
            return sr;
        }

        // Centrada en el pozo y apoyada en el borde de abajo del arte (sin arte, en el borde de arriba del terreno).
        private void NewMouth(NestGrid nest, Vector3 topLeft)
        {
            float cs = nest.CellSize;
            float bottom = day != null ? topLeft.y - day.rect.height / PixelArt.PPU : nest.transform.position.y + nest.TerrainRows * cs;
            float centerX = nest.transform.position.x + (nest.CraterFirstX + nest.CraterWidth * 0.5f) * cs;

            var go = new GameObject("Boca del pozo");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = mouthSortingOrder;
            if (mouth != null)
            {
                sr.sprite = mouth;
                Bounds b = mouth.bounds;
                go.transform.position = new Vector3(centerX - b.center.x, bottom - b.min.y, 0f);
                return;
            }

            // Negro provisional: un píxel negro estirado al ancho del pozo y del alto de la hierba hasta abajo.
            generatedTexture = new Texture2D(1, 1) { filterMode = FilterMode.Point };
            generatedTexture.SetPixel(0, 0, Color.black);
            generatedTexture.Apply();
            generatedMouth = Sprite.Create(generatedTexture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0f), 1f);
            generatedMouth.name = "Boca del pozo (provisional)";
            sr.sprite = generatedMouth;
            float height = day != null ? (day.rect.height - mouthTopRow) / PixelArt.PPU : 0f;
            go.transform.position = new Vector3(centerX, bottom, 0f);
            go.transform.localScale = new Vector3(nest.CraterWidth * cs, height, 1f);
        }

        // Transparente: apagado, para no pintar a pantalla completa una capa que no se ve (WebGL).
        private static void SetAlpha(List<SpriteRenderer> renderers, float alpha)
        {
            foreach (var sr in renderers)
            {
                sr.enabled = alpha > 0f;
                sr.color = new Color(1f, 1f, 1f, alpha);
            }
        }
    }
}
