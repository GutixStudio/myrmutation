using System;
using System.Collections.Generic;
using UnityEngine;

namespace Myrmutation.UI
{
    /// <summary>
    /// Un solo panel abierto a la vez: hormiga (AntPanelUI), sala (RoomPanelUI), Festín (FeastMenuUI) y las pestañas
    /// del HUD (HudTabs: Guardería y expedición). Cada panel avisa al abrirse con Opened(él, cómo cerrarlo) y al cerrarse
    /// con Closed(él); al abrirse uno se cierran los demás. El modo Construcción llama a CloseAll al entrar.
    /// </summary>
    public static class PanelRegistry
    {
        private static readonly List<(object owner, Action close)> open = new List<(object, Action)>();

        /// <summary>Paneles abiertos ahora.</summary>
        public static int OpenCount => open.Count;

        public static bool IsOpen(object owner)
        {
            foreach (var e in open) if (ReferenceEquals(e.owner, owner)) return true;
            return false;
        }

        /// <summary>'owner' se acaba de abrir: cierra los demás. 'close' lo cierra cuando se abra otro.</summary>
        public static void Opened(object owner, Action close)
        {
            if (owner == null) return;
            Remove(owner);
            CloseExcept(owner);
            open.Add((owner, close));
        }

        /// <summary>'owner' se ha cerrado (por su ✕ o por lo que sea). No llama a su 'close'.</summary>
        public static void Closed(object owner) => Remove(owner);

        /// <summary>Cierra todos (modo Construcción).</summary>
        public static void CloseAll() => CloseExcept(null);

        private static void CloseExcept(object keep)
        {
            // Copia: cada 'close' puede llamar a Closed (o abrir otro panel) mientras se recorre.
            var toClose = new List<(object owner, Action close)>();
            for (int i = open.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(open[i].owner, keep)) continue;
                toClose.Add(open[i]);
                open.RemoveAt(i);
            }
            foreach (var (owner, close) in toClose)
                if (!(owner is UnityEngine.Object o) || o != null) close?.Invoke();   // salta los paneles destruidos
        }

        private static void Remove(object owner)
        {
            for (int i = open.Count - 1; i >= 0; i--)
                if (ReferenceEquals(open[i].owner, owner)) open.RemoveAt(i);
        }

        // Sin recarga de dominio al entrar en Play, la lista seguiría con los paneles de la partida anterior.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => open.Clear();
    }
}
