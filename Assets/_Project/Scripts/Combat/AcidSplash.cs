using UnityEngine;

namespace Myrmutation.Combat
{
    /// <summary>
    /// C14 · Salpicadura del ácido: reproduce sus 3 fotogramas (AcidArt.Splash) y se borra sola.
    /// Usa Time.deltaTime, así que respeta la pausa y ×2/×3. La crea AcidProjectile al chocar.
    /// </summary>
    [AddComponentMenu("")]
    public class AcidSplash : MonoBehaviour
    {
        /// <summary>Segundos que dura cada fotograma.</summary>
        public const float FrameSeconds = 0.08f;

        private SpriteRenderer sr;
        private Sprite[] frames;
        private float timer;
        private int frame;

        public static AcidSplash Spawn(Vector3 position)
        {
            var go = new GameObject("AcidSplash");
            go.transform.position = position;
            return go.AddComponent<AcidSplash>();
        }

        private void Awake()
        {
            frames = AcidArt.Splash;
            sr = gameObject.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 71;
            sr.sprite = frames[0];
        }

        private void Update()
        {
            timer += Time.deltaTime;
            if (timer < FrameSeconds) return;
            timer -= FrameSeconds;
            frame++;
            if (frame >= frames.Length) { Destroy(gameObject); return; }
            sr.sprite = frames[frame];
        }
    }
}
