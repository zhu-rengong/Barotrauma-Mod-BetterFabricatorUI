using Barotrauma.Items.Components;
using HarmonyLib;

namespace BetterFabricatorUI;

internal sealed class FabricatorData(Fabricator fabricator, GUIFrame moddingFrame, GUIDropDown packageFilter)
{
    internal Fabricator Fabricator { get; } = fabricator;
    internal GUIFrame ModdingFrame { get; } = moddingFrame;
    internal GUIDropDown PackageFilter { get; } = packageFilter;
    internal List<(GUITickBox TickBox, Action SyncWidth)> WidthSyncHandlers { get; } = [];
}

internal static class FabricatorDataStore
{
    private const string Key = "BetterFabricatorUI.FabricatorData";

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static FabricatorData? Get(Fabricator fabricator) => fabricator.GetExtraField<FabricatorData>(Key);

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Set(Fabricator fabricator, FabricatorData data) => fabricator.SetExtraField(Key, data);
}

[HarmonyPatch(typeof(Fabricator))]
internal static class FabricatorPatches
{
    private const float ModdingFrameHeight = 0.05f;
    private const string LocalPackageColor = "gui.textcolorbright";
    private const string WorkshopPackageColor = "147,112,219,255";
    private const string OtherPackageColor = "gui.green";

    private static readonly Vector4 PackageFilterPadding = new(10.0f, 15.0f, 10.0f, 15.0f);
    private static readonly Color PackageFilterHoverColor = new(50, 50, 50, 100);
    private static readonly List<WeakReference<FabricatorData>> InjectedData = [];

    [HarmonyPatch(nameof(Fabricator.CreateGUI))]
    [HarmonyPostfix]
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CreateGUIPostfix(Fabricator __instance)
    {
        if (__instance.itemList?.Parent is not GUILayoutGroup paddedItemFrame
            || paddedItemFrame.Parent is not GUILayoutGroup itemListFrame
            || itemListFrame.Parent is not GUIFrame topFrame
            || topFrame.Parent is not GUILayoutGroup mainFrame)
        {
            Plugin.DebugConsoleService.AddWarning("Failed to locate the fabricator layout; the content package filter was not added.");
            return;
        }

        Vector2 originalGuiFrameSize = __instance.GuiFrame.RectTransform.RelativeSize;
        __instance.GuiFrame.RectTransform.RelativeSize += new Vector2(0.0f, ModdingFrameHeight);
        Vector2 expandedGuiFrameSize = __instance.GuiFrame.RectTransform.RelativeSize;

        if (__instance.AlternativeLayout is not null)
        {
            __instance.AlternativeLayout.RelativeSize += new Vector2(0.0f, ModdingFrameHeight);
        }

        if (__instance.DefaultLayout is not null)
        {
            __instance.DefaultLayout.RelativeSize += new Vector2(0.0f, ModdingFrameHeight);
        }

        mainFrame.Children.ForEach(child => child.RectTransform.RelativeSize *= originalGuiFrameSize / expandedGuiFrameSize);

        var moddingFrame = new GUIFrame(
            new RectTransform(
                new Vector2(1.0f, 1.0f - (originalGuiFrameSize.Y / expandedGuiFrameSize.Y)),
                mainFrame.RectTransform))
        {
            AutoDraw = false
        };

        HashSet<ContentPackage> contentPackages = new();
        foreach (FabricationRecipe recipe in __instance.fabricationRecipes.Values)
        {
            if (recipe?.TargetItem?.ContentPackage is ContentPackage contentPackage)
            {
                contentPackages.Add(contentPackage);
            }
        }

        var contentPackageFilter = new GUIDropDown(
            new RectTransform(Vector2.One, moddingFrame.RectTransform, anchor: Anchor.CenterRight),
            elementCount: Math.Clamp(contentPackages.Count, 4, 10),
            selectMultiple: true,
            dropAbove: true,
            textAlignment: Alignment.CenterLeft);
        contentPackageFilter.ListBox.Padding = PackageFilterPadding;

        contentPackages.ForEach(contentPackage =>
            contentPackageFilter.AddItem(RichString.Rich(contentPackage.Name).SanitizedValue, contentPackage));

        FabricatorData data = new(__instance, moddingFrame, contentPackageFilter);

        contentPackageFilter.ListBox.Content.Children.ForEach(child =>
        {
            if (child.GetChild<GUITickBox>() is not { } tickBox
                || tickBox.UserData is not ContentPackage contentPackage)
            {
                return;
            }

            tickBox.TextBlock.OverrideTextColor(GetPackageTextColor(contentPackage));

            tickBox.OnSecondaryClicked = (_, _) =>
            {
                contentPackageFilter.Dropped = false;
                return true;
            };

            tickBox.ContentWidth = tickBox.Rect.Width;

            Action syncWidth = () => tickBox.ContentWidth = tickBox.Rect.Width;
            tickBox.RectTransform.ScaleChanged += syncWidth;
            tickBox.RectTransform.SizeChanged += syncWidth;
            data.WidthSyncHandlers.Add((tickBox, syncWidth));

            tickBox.HoverColor = PackageFilterHoverColor;
        });

        contentPackageFilter.Text = TextManager.Get("workshopmenutab.installedmods");
        contentPackageFilter.ButtonTextColor = GUIStyle.TextColorDim;

        __instance.itemCategoryButtons.ForEach(button =>
        {
            button.SelectedColor = Color.Yellow;
            button.HoverColor = Color.LightYellow;
        });

        GUIButton? categoryButtonAll = __instance.itemCategoryButtons.FirstOrDefault(static button => button.UserData is null);

        FabricatorDataStore.Set(__instance, data);
        RegisterInjectedData(data);

        contentPackageFilter.AfterSelected += (_, _) => SetFilterText();
        contentPackageFilter.AfterSelected += (_, _) => FilterByContentPackage();

        bool SetFilterText()
        {
            if (!contentPackageFilter.SelectedIndexMultiple.Any())
            {
                contentPackageFilter.Text = TextManager.Get("workshopmenutab.installedmods");
                contentPackageFilter.ButtonTextColor = GUIStyle.TextColorDim;
                return true;
            }

            List<LocalizedString> texts = new();
            foreach (GUIComponent child in contentPackageFilter.ListBox.Content.Children)
            {
                if (child.GetChild<GUITickBox>() is not { Selected: true } tickBox
                    || tickBox.UserData is not ContentPackage contentPackage)
                {
                    continue;
                }

                texts.Add($"‖color:{GetPackageColorTag(contentPackage)}‖{tickBox.Text}‖color:end‖");
            }

            if (contentPackageFilter.Button.GetChild<GUITextBlock>() is { } buttonText)
            {
                buttonText.Text = RichString.Rich(
                    "‖color:gui.yellow‖[‖color:end‖"
                    + LocalizedString.Join("‖color:gui.yellow‖][‖color:end‖", texts)
                    + "‖color:gui.yellow‖]‖color:end‖");
            }
            contentPackageFilter.ButtonTextColor = GUIStyle.TextColorNormal;
            return true;
        }

        bool FilterByContentPackage()
        {
            HashSet<ContentPackage> selectedContentPackages = contentPackageFilter.SelectedDataMultiple.Cast<ContentPackage>().ToHashSet();

            if (selectedContentPackages.Count == 0)
            {
                __instance.itemCategoryButtons.ForEach(button => button.Enabled = true);
            }
            else
            {
                MapEntityCategory filteredCategories = MapEntityCategory.None;
                foreach (FabricationRecipe recipe in __instance.fabricationRecipes.Values)
                {
                    if (recipe?.TargetItem is ItemPrefab prefab
                        && prefab.ContentPackage is ContentPackage contentPackage
                        && selectedContentPackages.Contains(contentPackage))
                    {
                        filteredCategories |= prefab.Category;
                    }
                }

                foreach (GUIButton button in __instance.itemCategoryButtons)
                {
                    if (button.UserData is not MapEntityCategory category)
                    {
                        continue;
                    }

                    button.Enabled = filteredCategories.HasFlag(category);
                    if (!button.Enabled && button.Selected)
                    {
                        button.Selected = false;
                        if (categoryButtonAll is not null)
                        {
                            categoryButtonAll.OnClicked?.Invoke(categoryButtonAll, categoryButtonAll.UserData);
                        }
                    }
                }
            }

            __instance.FilterEntities(__instance.selectedItemCategory, __instance.itemFilterBox?.Text ?? string.Empty);
            return true;
        }
    }

    [HarmonyPatch(nameof(Fabricator.DrawInputOverLay))]
    [HarmonyPrefix]
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool DrawInputOverLayPrefix(Fabricator __instance)
        => FabricatorDataStore.Get(__instance) is not { PackageFilter.Dropped: true };

    [HarmonyPatch(nameof(Fabricator.DrawOutputOverLay))]
    [HarmonyPrefix]
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void DrawOutputOverLayPrefix(Fabricator __instance)
    {
        if (FabricatorDataStore.Get(__instance) is { } data)
        {
            data.ModdingFrame.Visible = __instance.tooltip == null;
        }
    }

    [HarmonyPatch(nameof(Fabricator.FilterEntities))]
    [HarmonyPrefix]
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void FilterEntitiesPrefix(ref string filter, out string? __state)
    {
        __state = null;

        if (!Plugin.PinyinSearchEnabled)
        {
            return;
        }

        __state = filter;
        filter = null!;
    }

    [HarmonyPatch(nameof(Fabricator.FilterEntities))]
    [HarmonyPostfix]
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void FilterEntitiesPostfix(Fabricator __instance, string? __state)
    {
        if (Plugin.PinyinSearchEnabled && __state is { } textFilter)
        {
            foreach (GUIComponent child in __instance.itemList.Content.Children)
            {
                if (!child.Visible || child.UserData is not FabricationRecipe recipe)
                {
                    continue;
                }

                child.Visible = string.IsNullOrWhiteSpace(textFilter)
                    || recipe.DisplayName.Contains(textFilter, StringComparison.OrdinalIgnoreCase)
                    || PinyinHelper.IsMatch(textFilter, recipe.DisplayName.Value, StringComparison.OrdinalIgnoreCase);
            }
        }

        if (FabricatorDataStore.Get(__instance) is { } data)
        {
            HashSet<ContentPackage> selectedContentPackages = data.PackageFilter.SelectedDataMultiple.Cast<ContentPackage>().ToHashSet();

            if (selectedContentPackages.Count > 0)
            {
                foreach (GUIComponent child in __instance.itemList.Content.Children)
                {
                    if (!child.Visible || child.UserData is not FabricationRecipe recipe)
                    {
                        continue;
                    }

                    if (recipe.TargetItem?.ContentPackage is ContentPackage contentPackage
                        && !selectedContentPackages.Contains(contentPackage))
                    {
                        child.Visible = false;
                    }
                }
            }
        }

        __instance.HideEmptyItemListCategories();

        if (__instance.nothingToShowText is not null)
        {
            __instance.nothingToShowText.Visible = !__instance.itemList.Content.Children.Any(
                static child => child.Visible && child.UserData is FabricationRecipe);
        }
    }

    internal static void RemoveInjectedUI()
    {
        foreach (WeakReference<FabricatorData> reference in InjectedData)
        {
            if (!reference.TryGetTarget(out FabricatorData? data))
            {
                continue;
            }

            data.PackageFilter.Dropped = false;
            data.PackageFilter.AfterSelected = null;

            foreach ((GUITickBox tickBox, Action syncWidth) in data.WidthSyncHandlers)
            {
                tickBox.RectTransform.ScaleChanged -= syncWidth;
                tickBox.RectTransform.SizeChanged -= syncWidth;
                tickBox.OnSecondaryClicked = null;
            }

            if (GUI.KeyboardDispatcher is { } keyboardDispatcher
                && ReferenceEquals(keyboardDispatcher.Subscriber, data.PackageFilter))
            {
                keyboardDispatcher.Subscriber = null;
            }

            if (data.PackageFilter.currentHighestParent?.GUIComponent is { } highestParent)
            {
                highestParent.OnAddedToGUIUpdateList -= data.PackageFilter.AddListBoxToGUIUpdateList;
            }

            GUI.RemoveFromUpdateList(data.ModdingFrame, alsoChildren: true);
            data.ModdingFrame.RectTransform.Parent = null;

            data.Fabricator.itemCategoryButtons.ForEach(static button => button.Enabled = true);
        }

        InjectedData.Clear();
    }

    private static void RegisterInjectedData(FabricatorData data)
    {
        for (int i = InjectedData.Count - 1; i >= 0; i--)
        {
            if (!InjectedData[i].TryGetTarget(out FabricatorData? existing)
                || ReferenceEquals(existing.Fabricator, data.Fabricator))
            {
                InjectedData.RemoveAt(i);
            }
        }

        InjectedData.Add(new WeakReference<FabricatorData>(data));
    }

    private static Color GetPackageTextColor(ContentPackage contentPackage)
    {
        if (ContentPackageManager.LocalPackages.Contains(contentPackage))
        {
            return GUIStyle.TextColorBright;
        }

        if (ContentPackageManager.WorkshopPackages.Contains(contentPackage))
        {
            return Color.MediumPurple;
        }

        return GUIStyle.Green;
    }

    private static string GetPackageColorTag(ContentPackage contentPackage)
    {
        if (ContentPackageManager.LocalPackages.Contains(contentPackage))
        {
            return LocalPackageColor;
        }

        return ContentPackageManager.WorkshopPackages.Contains(contentPackage) ? WorkshopPackageColor : OtherPackageColor;
    }
}
