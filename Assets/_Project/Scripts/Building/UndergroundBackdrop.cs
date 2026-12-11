using System.Collections.Generic;
using Myrmutation.Core;
using UnityEngine;

namespace Myrmutation.Building
{
    /// <summary>
    /// Arte del subsuelo (F, Naroa): tierra, arcilla y roca recortadas a la altura de cada estrato de NestGrid, con un separador
    /// encima de cada cambio de estrato. 1 px del arte = 1 px del juego, con el mismo desplazamiento que SurfaceBackdrop
    /// (leftOverhangPx a la izquierda del mapa) y repetido en horizontal hasta cubrir el ancho. Sustituye al fondo de estratos
    /// de NestRenderer y va debajo de la superficie
    /// y del Tilemap. Los PNG no se tocan: los recortes se hacen con Sprite.Create sobre su textura. Va en el objeto del NestGrid.
    /// </summary>
    [RequireComponent(typeof(NestGrid))]
    public class UndergroundBackdrop : MonoBehaviour
    {
        /// <summary>Imagen de la que sale cada pieza del fondo.</summary>
        public enum Source { Soil, Clay, Rock, RockBed }

        /// <summary>Tira de filas de una imagen: desde srcTop (fila del PNG contada desde arriba), rows filas, puesta a destTop px bajo el borde de arriba del terreno.</summary>
        public readonly struct Piece
        {
            public readonly Source source;
            public readonly int srcTop, rows, destTop;
            public Piece(Source source, int srcTop, int rows, int destTop) { this.source = source; this.srcTop = srcTop; this.rows = rows; this.destTop = destTop; }
        }

        [Header("Arte")]
        [Tooltip("subsuelo_tierra: arriba del todo, sin repetir (empieza oscura para enlazar con el fundido de la superficie)")]
        [SerializeField] private Sprite soil;
        [Tooltip("subsuelo_arcilla: se repite en vertical si el estrato es más alto que la imagen")]
        [SerializeField] private Sprite clay;
        [Tooltip("subsuelo_roca: relleno de la roca por encima del lecho")]
        [SerializeField] private Sprite rock;
        [Tooltip("subsuelo_roca_fondo: la roca terminada en el lecho de piedras, alineada abajo con el borde del mapa")]
        [SerializeField] private Sprite rockBed;
        [Tooltip("separador_tierra_arcilla: tapa el cambio de tierra a arcilla")]
        [SerializeField] private Sprite soilClaySeparator;
        [Tooltip("separador_arcilla_roca: tapa el cambio de arcilla a roca")]
        [SerializeField] private Sprite clayRockSeparator;

        [Header("Colocación")]
        [Tooltip("Píxeles que el arte sobresale por la izquierda del mapa (como SurfaceBackdrop)")]
        [SerializeField] private int leftOverhangPx = 5;
        [Tooltip("Fila de separador_tierra_arcilla (desde arriba) que cae en el límite tierra/arcilla: el centro de su banda opaca (71–96)")]
        [SerializeField] private int soilClayAnchorRow = 72;
        [Tooltip("Fila de separador_arcilla_roca (desde arriba) que cae en el límite arcilla/roca: el centro de sus piedras opacas (46–56). " +
                 "Centrado en su lienzo (96) el límite quedaría bajo la parte transparente y se vería el corte")]
        [SerializeField] private int clayRockAnchorRow = 51;
        [Tooltip("Primera fila de subsuelo_roca_fondo que se usa: la 450 deja el último fósil (filas 333–449) fuera, sin partirlo")]
        [SerializeField] private int rockBedFirstRow = 450;
        [Tooltip("Primera fila de subsuelo_roca para el relleno de encima del lecho: con 128 filas (117–244) lleva el fósil de las filas 125–241 entero")]
        [SerializeField] private int rockFillFirstRow = 117;
        [Tooltip("Orden de dibujo del fondo; los separadores van en +1. Debajo del montículo y de la superficie (−13) y del Tilemap (−10)")]
        [SerializeField] private int sortingOrder = -15;

        private readonly List<Sprite> created = new List<Sprite>();
        private int artWidthPx;

        private void Start()
        {
            var nest = GetComponent<NestGrid>();
            int cellPx = Mathf.RoundToInt(nest.CellSize * PixelArt.PPU);
            int soilPx = nest.SoilRows * cellPx, clayPx = nest.ClayRows * cellPx;
            int rockPx = nest.TerrainRows * cellPx - soilPx - clayPx;
            artWidthPx = nest.Width * cellPx + leftOverhangPx;   // del borde izquierdo del arte al derecho del mapa
            Vector3 topLeft = nest.transform.position
                + new Vector3(-leftOverhangPx / (float)PixelArt.PPU, nest.TerrainRows * nest.CellSize, 0f);

            foreach (var p in Layout(soilPx, clayPx, rockPx, Rows(soil), Rows(clay), Rows(rock), Rows(rockBed), rockBedFirstRow, rockFillFirstRow))
                NewStrip(SpriteOf(p.source), p, topLeft);
            NewSeparator(soilClaySeparator, topLeft, soilPx - soilClayAnchorRow);
            NewSeparator(clayRockSeparator, topLeft, soilPx + clayPx - clayRockAnchorRow);
        }

        private void OnDestroy()
        {
            foreach (var s in created) if (s != null) Destroy(s);
        }

        /// <summary>
        /// Piezas del fondo de arriba abajo, en px desde el borde de arriba del terreno. Tierra: sus primeras filas. Arcilla: desde
        /// la fila 0, repetida. Roca: el lecho (desde bedFirstRow hasta el final, alineado abajo) y encima relleno de subsuelo_roca
        /// desde fillFirstRow, repetido si hiciera falta.
        /// </summary>
        public static List<Piece> Layout(int soilPx, int clayPx, int rockPx, int soilHeight, int clayHeight, int rockHeight, int bedHeight, int bedFirstRow, int fillFirstRow)
        {
            var pieces = new List<Piece>();
            // shortcut: la tierra no se repite (500 px para 384); si un día el estrato fuera más alto, se repetiría desde arriba.
            Repeat(pieces, Source.Soil, soilHeight, 0, soilPx, 0);
            Repeat(pieces, Source.Clay, clayHeight, 0, clayPx, soilPx);
            int bedRows = Mathf.Min(rockPx, bedHeight - bedFirstRow);
            int rockTop = soilPx + clayPx;
            Repeat(pieces, Source.Rock, rockHeight, fillFirstRow, rockPx - bedRows, rockTop);
            if (bedRows > 0) pieces.Add(new Piece(Source.RockBed, bedHeight - bedRows, bedRows, rockTop + rockPx - bedRows));
            return pieces;
        }

        // count filas de la imagen desde la fila first, volviendo a la 0 al llegar a height (se repite en vertical).
        private static void Repeat(List<Piece> pieces, Source source, int height, int first, int count, int destTop)
        {
            int row = first % height;
            while (count > 0)
            {
                int rows = Mathf.Min(count, height - row);
                pieces.Add(new Piece(source, row, rows, destTop));
                destTop += rows;
                count -= rows;
                row = 0;
            }
        }

        private Sprite SpriteOf(Source s) => s == Source.Soil ? soil : s == Source.Clay ? clay : s == Source.Rock ? rock : rockBed;

        private static int Rows(Sprite s) => s != null ? Mathf.RoundToInt(s.rect.height) : 1;

        private void NewStrip(Sprite source, Piece p, Vector3 topLeft)
        {
            if (source == null) return;
            Rect r = source.rect;
            var sprite = Sprite.Create(source.texture, new Rect(r.x, r.yMax - p.srcTop - p.rows, r.width, p.rows),
                new Vector2(0f, 1f), PixelArt.PPU, 0, SpriteMeshType.FullRect);
            sprite.name = $"{source.name} {p.srcTop}–{p.srcTop + p.rows - 1}";
            created.Add(sprite);
            NewRenderer(sprite, topLeft, p.destTop, 0);
        }

        private void NewSeparator(Sprite sprite, Vector3 topLeft, int destTop)
        {
            if (sprite != null) NewRenderer(sprite, topLeft, destTop, 1);
        }

        // Colocado por los límites del sprite (da igual el pivote con el que se importe) y repetido hasta cubrir el ancho del mapa.
        private void NewRenderer(Sprite sprite, Vector3 topLeft, int destTopPx, int orderOffset)
        {
            int artPx = Mathf.RoundToInt(sprite.rect.width);
            Bounds b = sprite.bounds;
            for (int i = 0, n = SurfaceBackdrop.CopiesFor(artWidthPx, artPx); i < n; i++)
            {
                var go = new GameObject(sprite.name);
                go.transform.SetParent(transform, false);
                go.transform.position = topLeft + new Vector3(i * artPx / (float)PixelArt.PPU - b.min.x, -destTopPx / (float)PixelArt.PPU - b.max.y, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingOrder = sortingOrder + orderOffset;
            }
        }
    }
}
