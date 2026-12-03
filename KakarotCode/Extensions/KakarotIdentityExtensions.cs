#nullable enable
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace KakarotMod.KakarotCode.Extensions;

public static class KakarotIdentityExtensions
{
    public static bool IsKakarot(this CharacterModel? character) => character is Characters.Kakarot;

    public static bool IsKakarot(this Player? player) => player?.Character.IsKakarot() == true;

    // 怪物的 Player 为 null
    public static bool IsKakarot(this Creature creature) => creature.Player.IsKakarot();
}
