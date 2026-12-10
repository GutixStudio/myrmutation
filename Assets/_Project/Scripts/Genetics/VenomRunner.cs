using UnityEngine;

namespace Myrmutation.Genetics
{
    /// <summary>Cuenta el tiempo del veneno (Venom). Lo crea Venom solo, oculto; no se coloca en ninguna escena.</summary>
    [DisallowMultipleComponent]
    public class VenomRunner : MonoBehaviour
    {
        private void Update() => Venom.Tick(Time.deltaTime);
    }
}
