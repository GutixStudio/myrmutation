using UnityEngine;

namespace Myrmutation.Combat
{
    /// <summary>Hace avanzar Brawl cada frame. Se crea solo la primera vez que alguien entra en un forcejeo.</summary>
    [AddComponentMenu("")]
    public class BrawlRunner : MonoBehaviour
    {
        private static BrawlRunner instance;

        public static void Ensure()
        {
            if (instance != null) return;
            var go = new GameObject("[Brawl]");
            instance = go.AddComponent<BrawlRunner>();
        }

        private void Update() => Brawl.Tick(Time.deltaTime);

        private void OnDestroy() { if (instance == this) instance = null; }
    }
}
