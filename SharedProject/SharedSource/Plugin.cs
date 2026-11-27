namespace BetterFabricatorUI;

public sealed partial class Plugin : IBarotraumaPlugin
{
    public static readonly IDebugConsole DebugConsoleService = PluginServiceProvider.GetService<IDebugConsole>();
    public static readonly IHarmonyProvider HarmonyProvider = PluginServiceProvider.GetService<IHarmonyProvider>();
    public static readonly ISettingsService SettingsService = PluginServiceProvider.GetService<ISettingsService>();

    public void Init()
    {
        HarmonyProvider.PatchAll();
        InitProjSpecific();
    }

    public void OnContentLoaded()
    {
        OnContentLoadedProjSpecific();
    }

    public void Dispose()
    {
        DisposeProjSpecific();
    }

    internal partial void InitProjSpecific();

    internal partial void OnContentLoadedProjSpecific();

    internal partial void DisposeProjSpecific();
}
