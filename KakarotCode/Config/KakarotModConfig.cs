#nullable enable
using BaseLib.Config;

namespace KakarotMod.KakarotCode.Config;

public enum KakarotGravityLevel
{
    Off,
    TenTimes,
    FiftyTimes,
    HundredTimes,
}

/// <summary>
/// 卡卡罗特 mod 设置。BaseLib 根据 static 属性自动生成 UI，并将配置持久化到 mod_configs。
/// 配置属性必须为 static，否则 BaseLib 会忽略该属性；标签文案来自 settings_ui.json，缺失时回退到属性名。
/// </summary>
[ConfigHoverTipsByDefault]
public sealed class KakarotModConfig : SimpleModConfig
{
    [ConfigSection("GravitySection")]
    public static KakarotGravityLevel GravityTraining { get; set; }

    /// <summary>
    /// 弗利萨挑战对全角色开放。默认关闭；仅改变事件入口，不修改战斗奖励或卡池。
    /// </summary>
    [ConfigSection("FriezaSection")]
    public static bool FriezaForAllCharacters { get; set; }

    /// <summary>
    /// 弗利萨挑战可在一局内重复出现，给会多次进入建筑师房间的无限类 mod 用。默认关闭，仅单人生效。
    /// </summary>
    public static bool FriezaRepeatable { get; set; }

    /// <summary>
    /// 关闭弗利萨挑战以外的三个事件。使用负向开关以保证配置读取失败时回退为“保持事件启用”。
    /// 联机以房主设置为准（开局广播，见 KakarotEventSettingSync）。
    /// </summary>
    [ConfigSection("EventsSection")]
    public static bool DisableExtraEvents { get; set; }

    [ConfigSection("GohanSection")]
    public static bool LinkGohanBossRush { get; set; } = true;

    /// <summary>悟饭 mod 反射读取，决定卡卡罗特单人局里是否出现它的龙珠精英。</summary>
    public static bool LinkGohanElites { get; set; } = true;

    /// <summary>纯表现，各端自己看自己的，联机也生效。</summary>
    [ConfigSection("PresentationSection")]
    public static bool DisableEnemyLines { get; set; }

    public static bool DisableScouter { get; set; }
}
