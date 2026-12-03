using Godot;
using HarmonyLib;
using KakarotMod.KakarotCode.Characters.Fx;
using MegaCrit.Sts2.Core.Nodes.Vfx;

namespace KakarotMod.KakarotCode.Patches;

// 卡卡罗特的卡牌拖尾场景只是个空壳，筋斗云在这里按场景路径认出来再挂上。
[HarmonyPatch(typeof(NCardTrailVfx), nameof(NCardTrailVfx._Ready))]
public static class KakarotNimbusTrailPatch
{
    public const string ScenePath = "res://Kakarot/Scenes/Vfx/kakarot_card_trail.tscn";

    private const string SilhouettePath = "res://images/packed/vfx/small_card_silhouette.png";

    public static void Postfix(NCardTrailVfx __instance)
    {
        try
        {
            if (__instance.Name != "CardTrailKakarot" && __instance.SceneFilePath != ScenePath)
            {
                return;
            }

            var sprites = __instance.GetNodeOrNull<Node2D>("Sprites");
            var silhouette = ResourceLoader.Exists(SilhouettePath) ? ResourceLoader.Load<Texture2D>(SilhouettePath) : null;
            if (sprites != null && silhouette != null)
            {
                sprites.AddChild(new Sprite2D { Texture = silhouette, Modulate = new Color(1f, 0.78f, 0.2f, 0.7f), Scale = new Vector2(1.1f, 1.054f), Material = KakarotFxKit.Additive() });
                sprites.AddChild(new Sprite2D { Texture = silhouette, Modulate = new Color(1f, 0.95f, 0.6f, 0.45f), Scale = new Vector2(0.9f, 0.9f), Material = KakarotFxKit.Additive() });
            }

            KakarotNimbusTrail.Attach(__instance, 0.75f);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] KakarotNimbusTrailPatch.Postfix failed: {ex.Message}");
        }
    }
}
