using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Myrmutation.Localization
{
    /// <summary>
    /// E23 · Textos FIJOS de escenas y prefabs (títulos y botones escritos en el inspector) sin tocar los .unity ni los .prefab:
    /// al cargar cada escena busca esos TextMeshPro por su ruta en la jerarquía y les añade un LocalizedText con su clave.
    ///
    /// Si renombras o mueves uno de estos objetos, actualiza su ruta aquí (en el editor avisa por consola de las que no encuentra).
    /// Alternativa sin lista: poner a mano el componente LocalizedText en el objeto (lo puede hacer quien edite esa escena o prefab)
    /// y borrar aquí su línea.
    /// </summary>
    public static class StaticTexts
    {
        private readonly struct Entry
        {
            public readonly string Scene;   // null = cualquier escena
            public readonly string Path;    // final de la ruta: "Padre/Hijo/Text (TMP)"
            public readonly string Key;
            public Entry(string scene, string path, string key) { Scene = scene; Path = path; Key = key; }
        }

        private static readonly Entry[] Entries =
        {
            new Entry(null, "AntPanel/Panel/GenesRow/NoGenesLabel", "ui.static.noGenes"),
            new Entry(null, "AntPanel/Panel/HungerLabel", "ui.static.hunger"),
            new Entry(null, "AntPanel/Panel/EnergyLabel", "ui.static.energy"),
            new Entry(null, "AntPanel/Panel/AssignButton/Text (TMP)", "ui.static.assignRoom"),
            new Entry(null, "AntPanel/Panel/RoomListPanel/Title", "ui.static.pickRoom"),
            new Entry(null, "AntPanel/Panel/RoomListPanel/CancelButton/Text (TMP)", "common.cancel"),
            new Entry(null, "ExpeditionPanel/Title", "ui.static.expeditionTitle"),
            new Entry(null, "ExpeditionPanel/SendButton/Text (TMP)", "exp.ui.send"),
            new Entry(null, "FeastPanel/Panel/Title", "ui.static.feastTitle"),
            new Entry(null, "FeastPanel/Panel/ButtonRow/ConfirmButton/Text (TMP)", "action.devour"),
            new Entry(null, "MirmecodexScreen/OpenButton/Text (TMP)", "ui.static.codex"),
            new Entry(null, "MirmecodexScreen/Panel/Window/ButtonRow/CloseButton/Text (TMP)", "common.close"),
            new Entry(null, "MirmecodexScreen/Panel/Window/Title", "ui.static.codexTitle"),
            new Entry(null, "MirmecodexScreen/Panel/Window/ButtonRow/DeleteButton/Text (TMP)", "ui.static.deleteProgress"),
            new Entry(null, "MirmecodexScreen/Panel/Window/ConfirmPanel/ConfirmRow/YesButton/Text (TMP)", "ui.static.delete"),
            new Entry(null, "MirmecodexScreen/Panel/Window/ConfirmPanel/ConfirmRow/NoButton/Text (TMP)", "common.cancel"),
            new Entry(null, "MirmecodexScreen/Panel/Window/ConfirmPanel/ConfirmText", "ui.static.deleteConfirm"),
            new Entry(null, "EventLog/LogPanel/Header/Title", "ui.static.logTitle"),
            new Entry(null, "EventLog/LogPanel/Scroll View/Viewport/Content/EmptyLabel", "ui.static.logEmpty"),
            new Entry(null, "EventLog/LogButton/Text (TMP)", "ui.static.log"),
            new Entry("Credits", "Canvas/BackButton/Text (TMP)", "ui.static.back"),
            new Entry("Credits", "Canvas/Title", "ui.static.credits"),
            new Entry("Credits", "Canvas/CreditsText", "ui.static.creditsBody"),
            new Entry(null, "HUD/BottomBar/Tabs/LogTab/Text (TMP)", "ui.static.log"),
            new Entry(null, "HUD/QuitButton/Text (TMP)", "ui.static.quit"),
            new Entry(null, "HUD/BottomBar/Tabs/BuildButton/Text (TMP)", "ui.static.build"),
            new Entry(null, "BuildModeUI/Toolbar/Buttons/TunnelButton/Text (TMP)", "ui.static.tunnel"),
            new Entry(null, "HUD/BottomBar/Tabs/ExpeditionTab/Text (TMP)", "ui.antlist.expedition"),
            new Entry(null, "BuildModeUI/Toolbar/Buttons/EraseButton/Text (TMP)", "ui.static.delete"),
            new Entry(null, "BuildModeUI/Toolbar/Buttons/ConfirmButton/Text (TMP)", "ui.static.confirm"),
            new Entry(null, "BuildModeUI/Toolbar/Buttons/CancelButton/Text (TMP)", "ui.static.cancel"),
            new Entry(null, "BuildModeUI/Toolbar/Buttons/RoomButton/Text (TMP)", "ui.static.rooms"),
            new Entry(null, "HUD/BottomBar/Tabs/NurseryTab/Text (TMP)", "ui.static.nursery"),
            new Entry("GameOver", "Canvas/RetryButton/Text (TMP)", "ui.static.playAgain"),
            new Entry("GameOver", "Canvas/MenuButton/Text (TMP)", "ui.static.mainMenu"),
            new Entry("MainMenu", "Canvas/ContactButton/Text (TMP)", "ui.static.contact"),
            new Entry("MainMenu", "Canvas/Subtitle", "ui.static.tagline"),
            new Entry("MainMenu", "Canvas/NewGameButton/Text (TMP)", "ui.static.newGame"),
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Apply(scene);

        /// <summary>Engancha los textos fijos de la escena (también sirve llamarlo a mano tras instanciar un prefab con textos fijos).</summary>
        public static void Apply(Scene scene)
        {
            var found = new HashSet<int>();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (text.GetComponent<LocalizedText>() != null) continue;   // ya lo tiene (puesto a mano o de antes)
                    string path = PathOf(text.transform);
                    for (int i = 0; i < Entries.Length; i++)
                    {
                        var e = Entries[i];
                        if (e.Scene != null && e.Scene != scene.name) continue;
                        if (!EndsWithPath(path, e.Path)) continue;
                        text.gameObject.AddComponent<LocalizedText>().Key = e.Key;
                        found.Add(i);
                        break;
                    }
                }
            }
#if UNITY_EDITOR
            for (int i = 0; i < Entries.Length; i++)
            {
                var e = Entries[i];
                if (found.Contains(i) || (e.Scene != null && e.Scene != scene.name)) continue;
                if (e.Scene != null) Debug.LogWarning($"[Loc] StaticTexts: no encuentro '{e.Path}' en {scene.name}. ¿Se ha renombrado?");
            }
#endif
        }

        private static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (; t != null; t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static bool EndsWithPath(string path, string suffix) =>
            path == suffix || path.EndsWith("/" + suffix);
    }
}
