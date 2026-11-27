namespace BetterFabricatorUI;

public sealed partial class Plugin
{
    private static BooleanSetting pinyinSearchEnabledSetting = null!;

    public static bool PinyinSearchEnabled => pinyinSearchEnabledSetting.Value;

    internal partial void InitProjSpecific()
    {
        pinyinSearchEnabledSetting = new BooleanSetting(
            "PinyinSearchEnabled".ToIdentifier(),
            defaultValue: IsChineseLanguage(),
            label: TextManager.Get("BetterFabricatorUI.PinyinSearchEnabled.DisplayName"))
        {
            ToolTip = TextManager.Get("BetterFabricatorUI.PinyinSearchEnabled.Tooltip"),
            ShowInUI = true,
            SyncMode = SettingSyncMode.NoSync
        };

        SettingsService.RegisterSetting(pinyinSearchEnabledSetting);
    }

    internal partial void OnContentLoadedProjSpecific() { }

    internal partial void DisposeProjSpecific()
    {
        FabricatorPatches.RemoveInjectedUI();
    }

    private static bool IsChineseLanguage()
        => GameSettings.CurrentConfig.Language == "Simplified Chinese".ToLanguageIdentifier()
        || GameSettings.CurrentConfig.Language == "Traditional Chinese".ToLanguageIdentifier();
}
