using Myrmutation.Core;
using UnityEngine;

namespace Myrmutation.Building
{
    /// <summary>
    /// Arte de la superficie (F, Naroa): día, atardecer y noche, 1 px del arte = 1 px del juego. La esquina de arriba a la
    /// izquierda del arte va en la del mapa, desplazada leftOverhangPx a la izquierda: así la boca del arte cae en el cráter.
    /// Se dibuja encima del fondo de NestRenderer y debajo del Tilemap. El día siempre está debajo; el atardecer y la noche
    /// se funden encima según GameManager.DayProgress (sin GameManager, día fijo). Va en el objeto del NestGrid.
    /// </summary>
    [RequireComponent(typeof(NestGrid))]
    public class SurfaceBackdrop : MonoBehaviour
    {
        [Header("Arte")]
        [SerializeField] private Sprite day;
        [SerializeField] private Sprite dusk;
        [SerializeField] private Sprite night;
        [Tooltip("Píxeles que el arte sobresale por la izquierda del mapa (la boca, px 725–772, cae en las columnas del cráter)")]
        [SerializeField] private int leftOverhangPx = 5;
        [Tooltip("Orden de dibujo del día; el atardecer va en +1 y la noche en +2. Encima del fondo del subsuelo (UndergroundBackdrop, −15/−14, o el de NestRenderer, −14) y debajo del Tilemap (−10)")]
        [SerializeField] private int sortingOrder = -13;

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

        private SpriteRenderer duskRenderer, nightRenderer;

        private void Start()
        {
            var nest = GetComponent<NestGrid>();
            Vector3 topLeft = nest.transform.position
                + new Vector3(-leftOverhangPx / (float)PixelArt.PPU, nest.Height * nest.CellSize, 0f);
            NewLayer(day, 0, topLeft);
            duskRenderer = NewLayer(dusk, 1, topLeft);
            nightRenderer = NewLayer(night, 2, topLeft);
            Update();
        }

        private void Update()
        {
            Vector2 a = AlphasAt(GameManager.Instance != null ? GameManager.Instance.DayProgress : 0f);
            SetAlpha(duskRenderer, a.x);
            SetAlpha(nightRenderer, a.y);
        }

        /// <summary>Opacidad del atardecer (x) y de la noche (y) en ese momento del día. Con la noche opaca, el atardecer se quita.</summary>
        private Vector2 AlphasAt(float t)
        {
            float duskAlpha = t < duskStart || t >= nightFull ? 0f : Mathf.InverseLerp(duskStart, duskFull, t);
            float nightAlpha = t < dawnStart ? Mathf.InverseLerp(nightStart, nightFull, t) : 1f - Mathf.InverseLerp(dawnStart, 1f, t);
            return new Vector2(duskAlpha, nightAlpha);
        }

        // Colocado por los límites del sprite: da igual el pivote con el que se importe.
        private SpriteRenderer NewLayer(Sprite sprite, int orderOffset, Vector3 topLeft)
        {
            if (sprite == null) return null;
            var go = new GameObject(sprite.name);
            go.transform.SetParent(transform, false);
            Bounds b = sprite.bounds;
            go.transform.position = topLeft - new Vector3(b.min.x, b.max.y, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder + orderOffset;
            return sr;
        }

        // Transparente: apagado, para no pintar a pantalla completa una capa que no se ve (WebGL).
        private static void SetAlpha(SpriteRenderer sr, float alpha)
        {
            if (sr == null) return;
            sr.enabled = alpha > 0f;
            sr.color = new Color(1f, 1f, 1f, alpha);
        }
    }
}
