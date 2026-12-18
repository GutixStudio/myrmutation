using Myrmutation.Building;
using Myrmutation.Colony;
using Myrmutation.Localization;
using Myrmutation.Options;
using UnityEngine;

namespace Myrmutation.Flies
{
    /// <summary>
    /// D15 · Tocar una cría de la Guardería (huevo, larva o pupa) pregunta si se tira. Es la forma de librarse de los huevos
    /// falsos de la mosca parásita, pero la pregunta es la misma para todas: si el jugador se equivoca y tira una de hormiga,
    /// pierde lo invertido. La pista para distinguirlas es el dibujo (más alargado y verdoso: BroodSprites).
    ///
    /// FlyEvent lo añade a su objeto. Si bajo el dedo hay una mosca posada, manda ella (Fly.Mark) y no se pregunta.
    /// </summary>
    public class FakeBroodTap : MonoBehaviour
    {
        [Tooltip("Distancia máxima (u) entre el toque y el centro del dibujo de la cría")]
        [SerializeField] private float pickRadius = 0.2f;

        private void OnEnable() => CameraController.Tapped += OnTap;
        private void OnDisable() => CameraController.Tapped -= OnTap;

        private void OnTap(Vector2 world)
        {
            var brood = BroodAt(world);
            if (brood == null) return;
            ConfirmDialog.Show(Loc.T(KeyFor(brood.Stage)), () =>
            {
                if (Nursery.Instance != null) Nursery.Instance.Discard(brood);   // si ya no está (nació), no hace nada
            });
        }

        /// <summary>La cría de la Guardería más cercana al punto (a menos de pickRadius), o null.</summary>
        public Brood BroodAt(Vector2 world)
        {
            var nursery = Nursery.Instance;
            var transport = BroodTransport.Instance;
            if (nursery == null || transport == null || ConfirmDialog.IsOpen || Fly.LandedAt(world)) return null;

            Brood best = null;
            float bestSq = pickRadius * pickRadius;
            foreach (var b in nursery.AllBrood)
            {
                if (!transport.TryGetBroodPosition(b, out var p)) continue;
                float d = ((Vector2)p - world).sqrMagnitude;
                if (d > bestSq) continue;
                bestSq = d;
                best = b;
            }
            return best;
        }

        /// <summary>Clave de Localization.csv del texto de la pregunta, según la fase de la cría.</summary>
        public static string KeyFor(BroodStage stage)
        {
            switch (stage)
            {
                case BroodStage.Larva: return "nursery.discard.larva";
                case BroodStage.Pupa:  return "nursery.discard.pupa";
                default:               return "nursery.discard.egg";
            }
        }
    }
}
