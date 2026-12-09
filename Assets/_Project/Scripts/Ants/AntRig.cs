using System;
using UnityEngine;

namespace Myrmutation.Ants
{
    /// <summary>Capas de la hormiga por capas (AntVisual). El nombre es también el del hijo dentro de Visual/Layers.</summary>
    public enum AntLayer { Legs, LegsBack, Abdomen, Thorax, Thorax2, Head, Mandible, Antenna, Helmet }

    /// <summary>
    /// Montaje de una hormiga por capas dibujada en un lienzo común (la obrera de Naroa: 50 × 27, pivote abajo al centro).
    /// Lo crea el menú Myrmutation → Hormiga → Crear rig desde JSON a partir de &lt;nombre&gt;_rig.json; no se edita a mano
    /// salvo playBackwards. Por fotograma de andar: patas (delante y fondo) y el desplazamiento en px, y hacia arriba, de
    /// cada capa de un solo dibujo respecto al fotograma 1 (la pose de parada y la de las piezas de los genes).
    /// </summary>
    [CreateAssetMenu(menuName = "Myrmutation/Rig de hormiga", fileName = "Rig")]
    public class AntRig : ScriptableObject
    {
        [Serializable]
        public class Frame
        {
            public Sprite legs;
            public Sprite legsBack;
            [Tooltip("Desplazamiento (px, y hacia arriba) de cada capa, por el número de AntLayer")]
            public Vector2Int[] offsets = new Vector2Int[LayerCount];

            public Vector2Int Offset(AntLayer layer) =>
                offsets != null && (int)layer < offsets.Length ? offsets[(int)layer] : Vector2Int.zero;
        }

        public const int LayerCount = 9;

        [Tooltip("Lienzo común de todas las piezas, en px")]
        public Vector2Int canvas = new Vector2Int(50, 27);
        [Tooltip("El dibujo mira a la izquierda: AntVisual lo voltea para que mire hacia donde anda")]
        public bool facesLeft = true;
        [Tooltip("Recorre los fotogramas al revés al andar (1, 4, 3, 2): si con el orden normal parece que anda hacia atrás")]
        public bool playBackwards;
        [Tooltip("Orden de dibujo, de atrás adelante")]
        public AntLayer[] drawOrder = Array.Empty<AntLayer>();

        [Header("Capas de un solo dibujo (pose del fotograma 1)")]
        public Sprite abdomen;
        public Sprite thorax;
        public Sprite thorax2;
        [Tooltip("Cabeza y mandíbula por defecto (la casta Media); las castas con piezas propias del mismo lienzo las cambian")]
        public Sprite head;
        public Sprite mandible;
        public Sprite antenna;
        [Tooltip("Accesorio: se ve mientras la obrera tiene un bloque de excavación reservado")]
        public Sprite helmet;

        [Header("Fotogramas de andar (el 1.º es también la parada)")]
        public Frame[] frames = Array.Empty<Frame>();

        public int FrameCount => frames != null ? frames.Length : 0;

        /// <summary>La pieza encaja en el lienzo del rig (si no, no se pone: el gen se queda en tinte).</summary>
        public bool Fits(Sprite s) => s != null && Mathf.RoundToInt(s.rect.width) == canvas.x && Mathf.RoundToInt(s.rect.height) == canvas.y;

        public Sprite Single(AntLayer layer) => layer switch
        {
            AntLayer.Abdomen => abdomen,
            AntLayer.Thorax => thorax,
            AntLayer.Thorax2 => thorax2,
            AntLayer.Head => head,
            AntLayer.Mandible => mandible,
            AntLayer.Antenna => antenna,
            AntLayer.Helmet => helmet,
            _ => null,
        };
    }
}
