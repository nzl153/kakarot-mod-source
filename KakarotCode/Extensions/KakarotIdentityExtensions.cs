#nullable enable
using KakarotMod.KakarotCode.Encounters;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;

namespace KakarotMod.KakarotCode.Extensions;

public static class KakarotIdentityExtensions
{
    public static bool IsKakarot(this CharacterModel? character) => character is Characters.Kakarot;

    public static bool IsKakarot(this Player? player) => player?.Character.IsKakarot() == true;

    // 怪物的 Player 为 null
    public static bool IsKakarot(this Creature creature) => creature.Player.IsKakarot();

    // 悟饭第四幕的两场中途 Boss 使用普通战斗房间。
    internal static bool IsBossFight(this CombatRoom room) =>
        room.RoomType == RoomType.Boss || room.Encounter is FriezaBossEncounter
        || room.Encounter.Id.Entry is "GOHANMOD-BUU_BOSS_ENCOUNTER" or "GOHANMOD-CELL_MAX_BOSS_ENCOUNTER";
}
