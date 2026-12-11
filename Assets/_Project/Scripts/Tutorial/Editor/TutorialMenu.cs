#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Myrmutation.Onboarding.EditorTools
{
    /// <summary>
    /// E22 · Atajos de editor para probar el tutorial: lo guardado vive en PlayerPrefs de ESTE ordenador, así que al probar
    /// otras tareas en Game conviene saltarlo, y para probarlo hay que olvidarlo.
    /// </summary>
    public static class TutorialMenu
    {
        [MenuItem("Myrmutation/E22/Tutorial: volver a verlo desde cero")]
        private static void ResetTutorial()
        {
            TutorialProgress.Reset();
            Debug.Log("[Tutorial] Progreso borrado: en la próxima partida sale la guía completa (y los consejos vuelven a poder salir).");
        }

        [MenuItem("Myrmutation/E22/Tutorial: darlo por saltado (para probar otras cosas)")]
        private static void SkipTutorial()
        {
            TutorialProgress.Current.skipped = true;
            TutorialProgress.Save();
            Debug.Log("[Tutorial] Marcado como saltado: no sale la guía (sí pueden salir consejos sueltos).");
        }

        [MenuItem("Myrmutation/E22/Tutorial: ver lo guardado")]
        private static void ShowProgress()
        {
            Debug.Log($"[Tutorial] {TutorialProgress.Current.ToJson()}");
        }
    }
}
#endif
