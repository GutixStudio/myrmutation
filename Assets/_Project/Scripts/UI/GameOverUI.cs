using Myrmutation.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Myrmutation.Localization;

namespace Myrmutation.UI
{
    /// <summary>Pantalla de fin de partida: aparece al perder, al ganar y al pulsar Salir.</summary>
    public class GameOverUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text summaryText;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button menuButton;

        private void Awake()
        {
            Time.timeScale = 1f;
            if (retryButton != null) retryButton.onClick.AddListener(() => { RunSummary.QuitByPlayer = false; SceneLoader.Load(SceneLoader.Game); });
            if (menuButton != null) menuButton.onClick.AddListener(() => SceneLoader.Load(SceneLoader.MainMenu));
        }

        private void Start()
        {
            bool won = RunSummary.Result == GameState.Victory;
            if (titleText != null)
                titleText.text = won ? Loc.T("gameover.won")
                              : RunSummary.QuitByPlayer ? Loc.T("gameover.quit")
                              : Loc.T("gameover.lost");

            if (summaryText != null)
                summaryText.text = Loc.T("gameover.summary", RunSummary.Day, SeasonName(RunSummary.Season), RunSummary.AntsAlive, RunSummary.Biomass);
        }

        private static string SeasonName(Season s)
        {
            switch (s)
            {
                case Season.Spring: return Loc.T("season.spring");
                case Season.Summer: return Loc.T("season.summer");
                case Season.Autumn: return Loc.T("season.autumn");
                default: return Loc.T("season.winter");
            }
        }
    }
}
