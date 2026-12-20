using UnityEngine;

namespace Myrmutation.Options
{
    /// <summary>
    /// E25 · Añade el botón "Opciones" al menú principal. Lo crea OptionsBootstrap al cargar MainMenu; reintenta cada frame hasta
    /// encontrar el botón Nueva partida (3 s como máximo) y se borra solo. Así no depende del momento exacto en que carga la escena.
    /// </summary>
    public class MenuOptionsHook : MonoBehaviour
    {
        private const float GiveUpAfterSeconds = 3f;
        private float waited;

        private void Update()
        {
            waited += Time.unscaledDeltaTime;
            try
            {
                if (OptionsBootstrap.TryAddOptionsButton()) { Destroy(gameObject); return; }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Opciones] No se pudo añadir el botón Opciones al menú: {e}");
                Destroy(gameObject);
                return;
            }

            if (waited >= GiveUpAfterSeconds)
            {
                Debug.LogWarning("[Opciones] No encuentro el botón 'NewGameButton' en el menú principal; no se añade el botón Opciones.");
                Destroy(gameObject);
            }
        }
    }
}
