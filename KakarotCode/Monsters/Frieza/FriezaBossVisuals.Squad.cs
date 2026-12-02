#nullable enable
using System.Collections.Generic;
using System.Linq;
using Godot;
using KakarotMod.KakarotCode.Monsters.Frieza.Fx;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace KakarotMod.KakarotCode.Monsters.Frieza;

// 基纽特战队新机制和挨打反应的接线：取节点，交给 FriezaSquadFx。
internal static partial class FriezaBossVisuals
{
    private const string SquadLayerName = "FriezaSquadLayer";

    private static Node2D? SquadLayer()
    {
        var container = NCombatRoom.Instance?.CombatVfxContainer;
        if (container == null)
        {
            return null;
        }

        if (container.GetNodeOrNull<Node2D>(SquadLayerName) is { } layer)
        {
            return layer;
        }

        layer = new Node2D { Name = SquadLayerName, ZIndex = 20 };
        container.AddChildSafely(layer);
        layer.GlobalPosition = Vector2.Zero;
        layer.GlobalScale = Vector2.One;
        return layer;
    }

    private static float BodyHeight(Sprite2D sprite) => sprite.Texture.GetHeight() * sprite.GlobalScale.Y;

    public static void PlayTimeStop(Creature caster, IEnumerable<Creature> targets)
    {
        TryVisual(() =>
        {
            if (SquadLayer() is not { } layer || GetStaticModel(caster) is not { } sprite)
            {
                return;
            }

            var points = targets
                .Select(static t => NCombatRoom.Instance?.GetCreatureNode(t))
                .Where(static n => n != null)
                .Select(static n => n!.VfxSpawnPosition)
                .ToArray();
            PlaySfx(sprite, "guldo_psychic", -6f);
            FriezaSquadFx.TimeStop(layer, sprite.GlobalPosition, points, 360f);
        });
    }

    public static void PlayChargeGuard(Creature creature)
    {
        TryVisual(() =>
        {
            if (GetStaticModel(creature) is { } sprite)
            {
                FriezaSquadFx.ChargeGuard(sprite, BodyHeight(sprite));
            }
        });
    }

    public static void ClearChargeGuard(Creature creature)
    {
        TryVisual(() =>
        {
            if (GetStaticModel(creature) is { } sprite)
            {
                FriezaSquadFx.ClearGuard(sprite);
            }
        });
    }

    public static void PlayGuardBreak(Creature creature)
    {
        TryVisual(() =>
        {
            if (SquadLayer() is { } layer && GetStaticModel(creature) is { } sprite)
            {
                PlaySfx(sprite, "heavy_impact", -6f);
                FriezaSquadFx.GuardBreak(layer, sprite, BodyHeight(sprite));
            }
        });
    }

    public static void PlayBodyChange(Creature ginyu, Creature partner)
    {
        TryVisual(() =>
        {
            if (SquadLayer() is { } layer && GetStaticModel(ginyu) is { } a && GetStaticModel(partner) is { } b)
            {
                PlaySfx(a, "ginyu_command", -5f);
                FriezaSquadFx.BodyChange(layer, a, b, BodyHeight(a));
            }
        });
    }

    public static void PlayComboSignal(Creature creature, bool landed)
    {
        TryVisual(() =>
        {
            if (SquadLayer() is { } layer && GetStaticModel(creature) is { } sprite)
            {
                FriezaSquadFx.ComboSignal(layer, sprite, landed, BodyHeight(sprite));
            }
        });
    }

    // 撤退前调用：节点马上会被移走，所以剪影放在特效层上。
    public static void PlayRetreatEffect(Creature creature)
    {
        TryVisual(() =>
        {
            if (SquadLayer() is { } layer && GetStaticModel(creature) is { } sprite)
            {
                FriezaSquadFx.Retreat(layer, sprite, new Color(0.8f, 0.4f, 1f));
            }
        });
    }

    public static void PlayHurt(Creature creature, int damage)
    {
        if (damage <= 0)
        {
            return;
        }

        TryVisual(() =>
        {
            if (GetStaticModel(creature) is { } sprite)
            {
                FriezaSquadFx.Recoil(sprite, Mathf.Clamp(8f + damage * 0.9f, 10f, 34f), 0.22f);
            }
        });
    }
}
