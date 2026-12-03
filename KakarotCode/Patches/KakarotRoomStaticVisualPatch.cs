using System;
using System.Collections;
using Godot;
using HarmonyLib;
using KakarotMod.KakarotCode.Characters;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Events.Custom;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using KakarotMod.KakarotCode.Extensions;

namespace KakarotMod.KakarotCode.Patches;

[HarmonyPatch(typeof(NMerchantRoom), "_Ready")]
public static class KakarotMerchantStaticVisualPatch
{
    private static readonly Vector2 MerchantPos = new(-70f, -195f);
    private static readonly Vector2 MerchantScale = new(0.192f, 0.192f);

    private const string MerchantModelPath = "res://Kakarot/Images/Charui/kakarot_merchant_model.png";
    private const string FallbackModelPath = "res://Kakarot/Images/Charui/kakarot_combat_model.png";

    public static void Postfix(NMerchantRoom __instance)
    {
        try
        {
            var players = Traverse.Create(__instance).Field("_players").GetValue<IList>();
            var visuals = __instance.PlayerVisuals;
            if (players == null || visuals == null)
            {
                return;
            }

            var count = Math.Min(players.Count, visuals.Count);
            for (var i = 0; i < count; i++)
            {
                if (players[i] is not Player p || !p.IsKakarot())
                {
                    continue;
                }

                ReplaceMerchantVisual(visuals[i]);
            }
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] KakarotMerchantStaticVisualPatch.Postfix failed: {ex.Message}");
        }
    }

    private static void ReplaceMerchantVisual(NMerchantCharacter visual)
    {
        foreach (var child in visual.GetChildren())
        {
            if (child is Node2D n && n.GetClass() == "SpineSprite")
            {
                n.Visible = false;
            }
        }

        var sprite = visual.GetNodeOrNull<Sprite2D>("KakarotStaticModel");
        if (sprite == null)
        {
            sprite = new Sprite2D();
            sprite.Name = "KakarotStaticModel";
            sprite.Position = MerchantPos;
            sprite.Scale = MerchantScale;
            visual.AddChild(sprite);
        }
        else
        {
            sprite.Position = MerchantPos;
            sprite.Scale = MerchantScale;
        }

        var path = ResourceLoader.Exists(MerchantModelPath) ? MerchantModelPath : FallbackModelPath;
        if (ResourceLoader.Exists(path))
        {
            sprite.Texture = ResourceLoader.Load<Texture2D>(path);
        }

        KakarotCombatPresentation.StartIdleBreathing(
            sprite,
            MerchantPos,
            MerchantScale,
            scaleMultiplier: 1.006f,
            verticalOffset: 0.8f,
            halfCycleSeconds: 1.8f);
    }
}

[HarmonyPatch(typeof(NFakeMerchant), "_Ready")]
public static class KakarotFakeMerchantStaticVisualPatch
{
    // CharacterContainer here is scaled 1.75x and sits 50px lower than the merchant room's.
    private static readonly Vector2 FakeMerchantPos = new(-38.9f, -140f);
    private static readonly Vector2 FakeMerchantScale = new(0.1097f, 0.1097f);

    private const string MerchantModelPath = "res://Kakarot/Images/Charui/kakarot_merchant_model.png";
    private const string FallbackModelPath = "res://Kakarot/Images/Charui/kakarot_combat_model.png";

    public static void Postfix(NFakeMerchant __instance)
    {
        try
        {
            var players = Traverse.Create(__instance).Field("_players").GetValue<IList>();
            var container = Traverse.Create(__instance).Field("_characterContainer").GetValue<Control>();
            if (players == null || container == null || players.Count != 1)
            {
                return;
            }

            if (players[0] is not Player p || !p.IsKakarot())
            {
                return;
            }

            foreach (var child in container.GetChildren())
            {
                if (child is Node2D visual)
                {
                    ReplaceFakeMerchantVisual(visual);
                    return;
                }
            }
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] KakarotFakeMerchantStaticVisualPatch.Postfix failed: {ex.Message}");
        }
    }

    private static void ReplaceFakeMerchantVisual(Node2D visual)
    {
        HideExistingVisuals(visual);

        var sprite = visual.GetNodeOrNull<Sprite2D>("KakarotStaticModel");
        if (sprite == null)
        {
            sprite = new Sprite2D();
            sprite.Name = "KakarotStaticModel";
            visual.AddChild(sprite);
        }

        sprite.Visible = true;
        sprite.Position = FakeMerchantPos;
        sprite.Scale = FakeMerchantScale;

        var path = ResourceLoader.Exists(MerchantModelPath) ? MerchantModelPath : FallbackModelPath;
        if (ResourceLoader.Exists(path))
        {
            sprite.Texture = ResourceLoader.Load<Texture2D>(path);
        }

        KakarotCombatPresentation.StartIdleBreathing(
            sprite,
            FakeMerchantPos,
            FakeMerchantScale,
            scaleMultiplier: 1.006f,
            verticalOffset: 0.8f,
            halfCycleSeconds: 1.8f);
    }

    private static void HideExistingVisuals(Node root)
    {
        var stack = new System.Collections.Generic.Stack<Node>();
        foreach (Node child in root.GetChildren())
        {
            stack.Push(child);
        }

        while (stack.Count > 0)
        {
            var node = stack.Pop();
            if (node.Name != "KakarotStaticModel" && node is CanvasItem canvasItem)
            {
                canvasItem.Visible = false;
            }

            foreach (Node child in node.GetChildren())
            {
                stack.Push(child);
            }
        }
    }
}

[HarmonyPatch(typeof(NRestSiteRoom), "_Ready")]
public static class KakarotRestSiteStaticVisualPatch
{
    private static readonly Vector2 RestSitePos = new(175f, -52f);
    private static readonly Vector2 RestSiteScale = new(0.29f, 0.29f);

    private const string RestSiteModelPath = "res://Kakarot/Images/Charui/kakarot_rest_site_model.png";
    private const string FallbackModelPath = "res://Kakarot/Images/Charui/kakarot_combat_model.png";

    public static void Postfix(NRestSiteRoom __instance)
    {
        try
        {
            foreach (var character in __instance.Characters)
            {
                if (!(character?.Player).IsKakarot())
                {
                    continue;
                }

                ReplaceRestSiteVisual(character);
            }
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] KakarotRestSiteStaticVisualPatch.Postfix failed: {ex.Message}");
        }
    }

    private static void ReplaceRestSiteVisual(NRestSiteCharacter character)
    {
        foreach (var child in character.GetChildren())
        {
            if (child is Node2D n && n.GetClass() == "SpineSprite")
            {
                n.Visible = false;
            }
        }

        var root = character.GetNodeOrNull<Control>("ControlRoot");
        if (root == null)
        {
            return;
        }

        var sprite = root.GetNodeOrNull<Sprite2D>("KakarotStaticModel");
        if (sprite == null)
        {
            sprite = new Sprite2D();
            sprite.Name = "KakarotStaticModel";
            sprite.Position = RestSitePos;
            sprite.Scale = RestSiteScale;
            sprite.ZIndex = 0;
            root.AddChild(sprite);
        }
        else
        {
            sprite.Position = RestSitePos;
            sprite.Scale = RestSiteScale;
            sprite.ZIndex = 0;
        }

        var path = ResourceLoader.Exists(RestSiteModelPath) ? RestSiteModelPath : FallbackModelPath;
        if (ResourceLoader.Exists(path))
        {
            sprite.Texture = ResourceLoader.Load<Texture2D>(path);
        }
    }
}

[HarmonyPatch(typeof(NMapScreen), nameof(NMapScreen.Open))]
public static class KakarotMapCleanupPatch
{
    public static void Prefix()
    {
        // Keep active combat portraits while the map overlay is open.
        if (CombatManager.Instance is { IsOverOrEnding: false })
        {
            return;
        }

        var tree = Engine.GetMainLoop() as SceneTree;
        var root = tree?.Root;
        if (root == null)
        {
            return;
        }

        KakarotStaticModelVisibility.HideRoomModelsOnly(root);
        KakarotStaticModelVisibility.HideLingeringCombatVisual(root);
    }
}

[HarmonyPatch(typeof(NMapScreen), nameof(NMapScreen.Close))]
public static class KakarotMapRestorePatch
{
    public static void Prefix(NMapScreen __instance, out bool __state)
    {
        __state = __instance.IsOpen;
    }

    public static void Postfix(NMapScreen __instance, bool __state)
    {
        try
        {
            if (!__state || __instance.IsTraveling)
            {
                return;
            }

            KakarotStaticModelVisibility.ShowRoomModelsOnly(__instance.GetTree()?.Root);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] KakarotMapRestorePatch.Postfix failed: {ex.Message}");
        }
    }
}

public static class KakarotRewardsScreenCleanupPatch
{
    public static void Postfix(NRewardsScreen __instance)
    {
        try
        {
            KakarotStaticModelVisibility.HideRoomModelsOnly(__instance.GetTree()?.Root);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] KakarotRewardsScreenCleanupPatch.Postfix failed: {ex.Message}");
        }
    }

    public static void AfterClosed(NRewardsScreen __instance)
    {
        try
        {
            KakarotStaticModelVisibility.ShowRoomModelsOnly(__instance.GetTree()?.Root);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] KakarotRewardsScreenCleanupPatch.AfterClosed failed: {ex.Message}");
        }
    }
}

public static class KakarotCardRewardSelectionCleanupPatch
{
    public static void Postfix(NCardRewardSelectionScreen __instance)
    {
        try
        {
            KakarotStaticModelVisibility.HideRoomModelsOnly(__instance.GetTree()?.Root);
            KakarotStaticModelVisibility.NormalizeRaisedKakarotCreatureLayers(__instance.GetTree()?.Root);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] KakarotCardRewardSelectionCleanupPatch.Postfix failed: {ex.Message}");
        }
    }

    public static void AfterClosed(NCardRewardSelectionScreen __instance)
    {
        try
        {
            var root = __instance.GetTree()?.Root;
            KakarotStaticModelVisibility.RestoreKakarotCreatureLayers(root);
            KakarotStaticModelVisibility.ShowRoomModelsOnly(root);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] KakarotCardRewardSelectionCleanupPatch.AfterClosed failed: {ex.Message}");
        }
    }
}

[HarmonyPatch(typeof(NCardGridSelectionScreen), nameof(NCardGridSelectionScreen.AfterOverlayOpened))]
public static class KakarotCardSelectionCleanupPatch
{
    public static void Prefix()
    {
        var tree = Engine.GetMainLoop() as SceneTree;
        var root = tree?.Root;
        if (root == null)
        {
            return;
        }

        KakarotStaticModelVisibility.HideAll(root);
    }

    [HarmonyPatch(typeof(NCardGridSelectionScreen), nameof(NCardGridSelectionScreen.AfterOverlayClosed))]
    [HarmonyPostfix]
    public static void Postfix()
    {
        var tree = Engine.GetMainLoop() as SceneTree;
        var root = tree?.Root;
        if (root == null)
        {
            return;
        }

        KakarotStaticModelVisibility.ShowAllActiveModels(root);
    }

}

[HarmonyPatch(typeof(NAbandonRunConfirmPopup), nameof(NAbandonRunConfirmPopup._EnterTree))]
public static class KakarotAbandonRunConfirmOpenPatch
{
    public static void Postfix(NAbandonRunConfirmPopup __instance)
    {
        try
        {
            KakarotStaticModelVisibility.HideAll(__instance.GetTree()?.Root);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] KakarotAbandonRunConfirmOpenPatch.Postfix failed: {ex.Message}");
        }
    }
}

[HarmonyPatch(typeof(NAbandonRunConfirmPopup), "OnNoButtonPressed")]
public static class KakarotAbandonRunConfirmCancelPatch
{
    public static void Prefix(NAbandonRunConfirmPopup __instance)
    {
        try
        {
            KakarotStaticModelVisibility.ShowAllActiveModels(__instance.GetTree()?.Root);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] KakarotAbandonRunConfirmCancelPatch.Prefix failed: {ex.Message}");
        }
    }
}

[HarmonyPatch(typeof(NRestSiteRoom), "HideChoices")]
public static class KakarotRestSiteChoiceCleanupPatch
{
    public static void Prefix(NRestSiteRoom __instance)
    {
        try
        {
            foreach (var character in __instance.Characters)
            {
                var root = character?.GetNodeOrNull<Control>("ControlRoot");
                var staticModel = root?.GetNodeOrNull<CanvasItem>("KakarotStaticModel");
                if (staticModel != null)
                {
                    staticModel.Visible = false;
                }
            }
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] KakarotRestSiteChoiceCleanupPatch.Prefix failed: {ex.Message}");
        }
    }
}

[HarmonyPatch(typeof(NRestSiteRoom), "ShowChoices")]
public static class KakarotRestSiteChoiceRestorePatch
{
    public static void Prefix(NRestSiteRoom __instance)
    {
        try
        {
            foreach (var character in __instance.Characters)
            {
                var root = character?.GetNodeOrNull<Control>("ControlRoot");
                var staticModel = root?.GetNodeOrNull<CanvasItem>("KakarotStaticModel");
                if (staticModel != null)
                {
                    staticModel.Visible = true;
                }
            }
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] KakarotRestSiteChoiceRestorePatch.Prefix failed: {ex.Message}");
        }
    }
}

// Keep the visuals reparented into the game-over screen and hide only stale room copies.
[HarmonyPatch(typeof(NGameOverScreen), nameof(NGameOverScreen.AfterOverlayOpened))]
public static class KakarotGameOverCleanupPatch
{
    public static void Postfix(NGameOverScreen __instance)
    {
        try
        {
            var root = __instance.GetTree()?.Root;
            if (root == null)
            {
                return;
            }

            KakarotStaticModelVisibility.PrepareGameOverVisuals(root, __instance);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] KakarotGameOverCleanupPatch.Postfix failed: {ex.Message}");
        }
    }
}
