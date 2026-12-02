using Godot;

namespace KakarotMod.Kakarot.Scenes.CharSelect;

public partial class KakarotCharSelectBg : Control
{
    private const string CustomBgPath = "res://Kakarot/Images/Charui/char_select_bg_kakarot.png";
    private const string FallbackBgPath = "res://images/packed/character_select/char_select_ironclad.png";

    public override void _Ready()
    {
        var textureRect = GetNodeOrNull<TextureRect>("Background");
        if (textureRect == null)
        {
            return;
        }

        var custom = ResourceLoader.Exists(CustomBgPath)
            ? ResourceLoader.Load<Texture2D>(CustomBgPath)
            : null;
        var fallback = ResourceLoader.Exists(FallbackBgPath)
            ? ResourceLoader.Load<Texture2D>(FallbackBgPath)
            : null;

        textureRect.Texture = custom ?? fallback;
    }
}
