namespace Myrmutation.Options
{
    /// <summary>E25 · Claves de Localization.csv de la pausa y las opciones (un test comprueba que todas existen en es y en en).</summary>
    public static class OptionsKeys
    {
        // Menú de pausa
        public const string PauseTitle = "ui.pause.title";
        public const string PauseResume = "ui.pause.resume";
        public const string PauseOptions = "ui.pause.options";
        public const string PauseRestart = "ui.pause.restart";
        public const string PauseMenu = "ui.pause.menu";
        public const string PauseRestartConfirm = "ui.pause.restart.confirm";
        public const string PauseMenuConfirm = "ui.pause.menu.confirm";
        public const string PauseQuit = "ui.static.quit";               // ya existía (E23): el texto "Salir" del HUD
        public const string PauseQuitConfirm = "ui.pause.quit.confirm";

        // Opciones
        public const string OptionsTitle = "ui.options.title";
        public const string OptionsMusic = "ui.options.music";
        public const string OptionsSfx = "ui.options.sfx";
        public const string OptionsPercent = "ui.options.percent";
        public const string OptionsLanguage = "ui.options.language";
        public const string OptionsReplayConfirm = "ui.options.replayTutorial.confirm";
        public const string OptionsClearCodex = "ui.options.clearCodex";
        public const string OptionsCodexCleared = "ui.options.codexCleared";

        // Ya existían (E22 y E23): se reutilizan
        public const string ReplayTutorial = "tutorial.menu.replay";
        public const string ClearCodexConfirm = "ui.static.deleteConfirm";
        public const string Accept = "common.accept";
        public const string Cancel = "common.cancel";
        public const string Close = "common.close";
    }
}
