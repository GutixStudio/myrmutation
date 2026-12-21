using System.Collections.Generic;
using Myrmutation.Ants;
using Myrmutation.Core;
using UnityEngine;

namespace Myrmutation.Infection
{
    /// <summary>
    /// D14 · Tallo del parásito (Ophiocordyceps) en la cabeza de la hormiga infectada. Arte: Resources/Infection/infeccion_hongo
    /// (23 × 22, para una hormiga que mira a la izquierda, como el lienzo del rig). La mancha de abajo a la izquierda (el pivote)
    /// va encima del ojo, tapándolo, y los dos tallos nacen pegados al cuello y al tórax (referencia: docs/arte/ref_infeccion).
    /// Es hijo de la capa de la cabeza (AntVisual.HeadLayer): sube y baja con ella al andar, excavar y comer, y se voltea con
    /// la hormiga (posición y dibujo) porque Layers y Visual ya lo hacen.
    /// </summary>
    public static class FungusOverlay
    {
        /// <summary>Si se asigna (InfectionEvent), se usa este sprite en vez del de Resources.</summary>
        public static Sprite OverrideSprite;

        /// <summary>Ajuste fino (px de arte; x hacia delante, y hacia arriba) sobre el ancla del ojo (InfectionEvent). Al cambiarlo se mueven también los tallos ya puestos.</summary>
        public static Vector2Int OffsetPx
        {
            get => offsetPx;
            set
            {
                if (offsetPx == value) return;
                offsetPx = value;
                for (int i = attached.Count - 1; i >= 0; i--)
                {
                    if (attached[i].Stalk == null) { attached.RemoveAt(i); continue; }   // ya curada o muerta
                    attached[i].Stalk.localPosition = Place(attached[i].Base);
                }
            }
        }

        /// <summary>
        /// Centro del ojo de cada cabeza (px del lienzo, desde arriba a la izquierda, mirando a la izquierda), por nombre del sprite.
        /// Una cabeza nueva (Menor, Mayor…) añade aquí su línea; mientras no esté, se usa el ojo de la Media.
        /// </summary>
        private static readonly Dictionary<string, Vector2Int> EyeCenterPx = new Dictionary<string, Vector2Int>
        {
            { "obrera_cabeza_media", new Vector2Int(12, 13) },   // ojo en x 10–13, y 11–14
            { "gen_cabeza_tapon", new Vector2Int(12, 13) },      // el mismo sitio que la Media
        };

        private static readonly Vector2Int MediaEye = new Vector2Int(12, 13);

        /// <summary>Pivote del tallo (base de la mancha) respecto al centro del ojo, en px hacia abajo: medido en la referencia.</summary>
        public static readonly Vector2Int BlobFromEyePx = new Vector2Int(0, 4);

        private struct Attached { public Transform Stalk; public Vector3 Base; }

        private static Vector2Int offsetPx;
        private static readonly List<Attached> attached = new List<Attached>();

        private const string DefaultPath = "Infection/infeccion_hongo";
        private static Sprite fallback;

        /// <summary>Sprite por defecto (Resources), por si no hay InfectionEvent que lo asigne.</summary>
        public static Sprite Default => fallback != null ? fallback : fallback = Resources.Load<Sprite>(DefaultPath);

        /// <summary>Centro del ojo (px del lienzo, desde arriba a la izquierda) de esa cabeza: el de la Media si no está en la tabla.</summary>
        public static Vector2Int EyeOf(Sprite head) =>
            head != null && EyeCenterPx.TryGetValue(head.name, out var eye) ? eye : MediaEye;

        // El dibujo mira a la izquierda: delante es −x en el espacio de la capa.
        private static Vector3 Place(Vector3 basePos) => basePos + new Vector3(-offsetPx.x, offsetPx.y, 0f) / PixelArt.PPU;

        /// <summary>Pone el tallo en la cabeza. Null si la hormiga no tiene capas (AntVisual).</summary>
        public static GameObject Attach(Ant ant)
        {
            var look = ant != null ? ant.GetComponentInChildren<AntVisual>() : null;
            var head = look != null ? look.HeadLayer : null;
            if (head == null) return null;

            var go = new GameObject("Parásito (Ophiocordyceps)");
            go.transform.SetParent(head.transform, false);

            // shortcut: el ancla sale de la cabeza que lleva al infectarse; si un gen la cambia después, no se recoloca.
            // La capa tiene el pivote abajo en el centro del lienzo; el ojo se cuenta desde arriba a la izquierda.
            Vector2Int canvas = look.CanvasSize;
            Vector2Int blob = EyeOf(head.sprite) + BlobFromEyePx;
            var basePos = new Vector3((blob.x - canvas.x / 2f) / PixelArt.PPU, (canvas.y - blob.y) / (float)PixelArt.PPU, -0.01f);
            go.transform.localPosition = Place(basePos);
            attached.Add(new Attached { Stalk = go.transform, Base = basePos });

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = OverrideSprite != null ? OverrideSprite : Default;
            // Por encima de todas las capas (cabeza, mandíbula, antenas y casco): la mancha tapa el ojo. Las capas van de 0 a
            // LayerCount − 1 dentro del SortingGroup de Visual, aunque AntVisual aún no las haya ordenado.
            sr.sortingLayerID = head.sortingLayerID;
            sr.sortingOrder = AntRig.LayerCount;
            return go;
        }
    }
}
