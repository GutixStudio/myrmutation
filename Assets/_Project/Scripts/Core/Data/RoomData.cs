using UnityEngine;

namespace Myrmutation.Core.Data
{
    [CreateAssetMenu(menuName = "Myrmutation/Room", fileName = "Room_")]
    public class RoomData : ScriptableObject
    {
        public RoomType type;
        public string displayName;
        [TextArea] public string description;
        public Sprite sprite;
        public Sprite icon;

        [Header("Construcción")]
        [Tooltip("Aparece en el modo Construcción. Desmarcado en la Sala Real, que ya viene en el mapa inicial")]
        public bool buildable = true;
        [Tooltip("Puntos de trabajo necesarios (se reducen con la suma de fuerza por segundo)")]
        public float workCost = 30f;
        [Tooltip("Huella en casillas finas (ancho × alto). Múltiplos de 3: la sala ocupa bloques enteros")]
        public Vector2Int footprint = new Vector2Int(21, 12);
        [Tooltip("Píxeles que el suelo dibujado de la sala queda por encima del borde de abajo de la huella: ahí van los pies de las " +
                 "hormigas dentro de la sala (GridNavigator sube su fila de nodos, con rampa desde las puertas). 0 = el borde de abajo. " +
                 "No más de 0,4 u (25 px): es la tolerancia de altura de las puertas en AntSpread")]
        public int floorOffsetPx;
        [Tooltip("Píxeles que baja el dibujo de la sala (Art y Front) para que su suelo dibujado caiga en el borde de abajo de la " +
                 "huella, donde pisan las hormigas. Lo aplica el menú Myrmutation → Salas al montar el prefab (cueva 24, Festín y Hongos 4, Despensa 28)")]
        public int artOffsetPx;
        [Tooltip("Prefab de la sala terminada (Room, WorkPoint, puertas y arte), con el pivote en la esquina inferior izquierda de la huella")]
        public GameObject prefab;

        [Header("Uso")]
        public int workerCapacity = 4;
    }
}
