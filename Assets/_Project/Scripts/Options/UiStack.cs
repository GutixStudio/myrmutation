using UnityEngine.InputSystem;

namespace Myrmutation.Options
{
    /// <summary>
    /// E25 · "Atrás" de la pausa y las opciones: la tecla Esc (y el botón atrás de Android, que Unity manda como Esc).
    /// Cierra lo de más arriba: primero una confirmación, luego las opciones; lo demás lo decide quien llama (el menú de pausa).
    /// </summary>
    public static class UiStack
    {
        /// <summary>Se ha pulsado Esc en este fotograma.</summary>
        public static bool BackPressed
        {
            get
            {
                var keyboard = Keyboard.current;
                return keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
            }
        }

        /// <summary>Cierra la ventana de más arriba si hay alguna. Devuelve true si cerró algo.</summary>
        public static bool HandleBack()
        {
            if (ConfirmDialog.IsOpen) { ConfirmDialog.Current.Cancel(); return true; }
            if (OptionsPanel.IsOpen) { OptionsPanel.Instance.Close(); return true; }
            return false;
        }
    }
}
