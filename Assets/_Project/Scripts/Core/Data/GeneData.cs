using System.Collections.Generic;
using UnityEngine;

namespace Myrmutation.Core.Data
{
    [CreateAssetMenu(menuName = "Myrmutation/Gene", fileName = "Gene_")]
    public class GeneData : ScriptableObject
    {
        [Header("Info")]
        public string id;
        public string displayName;
        [TextArea] public string description;
        [Tooltip("Resumen corto y legible del efecto, para el log y los paneles (p. ej. \"+50 % velocidad, se cansa antes\")")]
        public string shortEffect;
        [Tooltip("Origen: especie o evento del que procede")]
        public string origin;
        public Sprite icon;
        [Tooltip("Marcar si es una tara (defecto)")]
        public bool isFlaw;

        [Header("Visual")]
        public BodySlot slot = BodySlot.None;
        [Tooltip("Pieza que sustituye a la de la ranura (opcional)")]
        public Sprite bodyPart;
        [Tooltip("Segunda pieza de la ranura, si la hormiga tiene dos capas en ella (Tórax: el segundo tórax). Vacío = la normal")]
        public Sprite bodyPart2;
        [Tooltip("Solo genes de Patas: 4 fotogramas de andar + 1 parada (en ese orden), en el lienzo de la hormiga. Con rig, solo las patas de delante (parada = el primero). "
               + "Vacío = patas normales. Nunca uses bodyPart para las patas.")]
        public Sprite[] legFrames;
        [Tooltip("Solo genes de Patas con rig: 4 fotogramas de las patas de fondo (detrás del cuerpo). Vacío = las de fondo normales")]
        public Sprite[] legBackFrames;
        public Color tint = Color.white;

        [Header("Efecto")]
        public List<StatModifier> modifiers = new List<StatModifier>();
        [Tooltip("Etiqueta para efectos de comportamiento que lee la IA (p. ej. 'Glotona', 'Evacuacion')")]
        public string behaviorTag;
    }
}
