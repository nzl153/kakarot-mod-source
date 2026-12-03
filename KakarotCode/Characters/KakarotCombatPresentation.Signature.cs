using System;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Context;
using System.Collections.Generic;
using KakarotMod.KakarotCode.Characters.Fx;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;

namespace KakarotMod.KakarotCode.Characters;

// 招牌招式的专属特效。
//
// 这几张原本挂的是共享气命中层——那一层的定位是「让没有专属动画的牌不难看」，
// 不是「让招牌招式好看」。自爆是自己炸自己，天贯拳是往上贯穿，八臂拳是同时多手，
// 这三件事通用的拳/掌/斩都表达不了。
public static partial class KakarotCombatPresentation
{
    private const string WhoElseButMeCardId = "KAKAROTMOD-KAKAROT_WHO_ELSE_BUT_ME";
    private const string SelfDestructChargeSfxPath = "res://Kakarot/Audio/sfx/frieza/supernova_charge.wav";
    private const string SelfDestructBlastSfxPath = "res://Kakarot/Audio/sfx/frieza/supernova_detonate.wav";
    private const string WaveSfxPath = "res://Kakarot/Audio/sfx/frieza/emperor_shockwave.wav";
    private const string HeavenPiercingSfxPath = "res://Kakarot/Audio/sfx/frieza/heavy_impact.wav";

    // 赛亚人的气是白金色，和弗利萨的紫、破坏的紫分得开。
    private static readonly Color SelfDestructCore = new(1f, 0.94f, 0.68f);
    private static readonly Color SelfDestructEdge = new(1f, 0.52f, 0.10f);
    private static readonly Color WaveSecondCore = new(1f, 0.8f, 0.6f);
    private static readonly Color WaveSecondEdge = new(1f, 0.25f, 0.12f);

    // 这两张由卡牌的 BeforeDamage 调起演出，通用出牌流程里不前冲、不切姿势。
    private static bool IsCardDrivenAttack(string cardEntryId) =>
        string.Equals(cardEntryId, DestructionCardId, StringComparison.OrdinalIgnoreCase)
        || string.Equals(cardEntryId, WhoElseButMeCardId, StringComparison.OrdinalIgnoreCase);

    // 从自己到最远的敌人有多远，气浪和爆炸要推到那里。
    private static float ReachToFarthestEnemy(Creature self, Vector2 from)
    {
        var reach = 600f;
        foreach (var enemy in self.CombatState?.HittableEnemies ?? [])
        {
            if (TryGetCreatureChestWorld(enemy, out var chest))
            {
                reach = Mathf.Max(reach, Mathf.Abs(chest.X - from.X) + GetCreatureHalfWidth(enemy) + 60f);
            }
        }

        return reach;
    }

    // ── 自爆 ──────────────────────────────────────────────────
    // 炸点在自己身上，不在敌人身上。这是全场唯一一张「以自己为圆心」的攻击牌。
    public static void PlaySelfDestruct(Player player)
    {
        try
        {
            var visualsRoot = NCombatRoom.Instance?.GetCreatureNode(player?.Creature)?.Visuals;
            var staticModel = visualsRoot?.GetNodeOrNull<Sprite2D>("StaticModel");
            if (visualsRoot is not Node2D layer || staticModel?.Texture == null)
            {
                return;
            }

            InterruptTransform(staticModel);
            // 炸完紧接着扣自己 10 点血，那一下不播通用受击，改成炸开时切受击姿势撑一会儿。
            MuteHitReaction(staticModel, KakarotSignatureFx.SelfDestructBlastSeconds + 1.2f);
            TrySwapToPose(player.Creature, staticModel, KakarotFormVisuals.ResolveChargePosePath(player.Creature), KakarotSignatureFx.SelfDestructBlastSeconds);
            PlaySfx(visualsRoot, "SelfDestructSfx", SelfDestructChargeSfxPath, -6f, false);
            var center = staticModel.ToGlobal(staticModel.GetRect().GetCenter());
            KakarotSignatureFx.SelfDestruct(layer, staticModel, center, ResolveFeetWorld(staticModel),
                ReachToFarthestEnemy(player.Creature, center), SelfDestructCore, SelfDestructEdge, () =>
                {
                    PlaySfx(visualsRoot, "SelfDestructSfx", SelfDestructBlastSfxPath, -3f, false);
                    PlayImpactFeedback(ShakeStrength.Strong, ShakeDuration.Normal, hitStop: true);
                    if (GodotObject.IsInstanceValid(staticModel))
                    {
                        TrySwapToPose(player.Creature, staticModel, KakarotFormVisuals.ResolveHurtPosePath(player.Creature), 0.8f);
                    }
                });
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] Self destruct failed: {ex}");
        }
    }

    // ── 舍我其谁 ──────────────────────────────────────────────
    // 站着燃血，对空一拳打出横扫全场的气浪；半血追加的那一下更红更猛。
    // 扣血之前调：扣血就是「燃血」，播红转金的爆气，不播挨打后仰。
    public static void PlayWhoElseButMeBurn(Player player)
    {
        try
        {
            var visualsRoot = NCombatRoom.Instance?.GetCreatureNode(player?.Creature)?.Visuals;
            var staticModel = visualsRoot?.GetNodeOrNull<Sprite2D>("StaticModel");
            if (visualsRoot is not Node2D layer || staticModel?.Texture == null)
            {
                return;
            }

            MuteHitReaction(staticModel, 0.5f);
            var height = staticModel.Texture.GetHeight() * staticModel.GlobalScale.Y;
            KakarotSignatureFx.BurnBlood(layer, staticModel.ToGlobal(staticModel.GetRect().GetCenter()), height, SelfDestructCore);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] Who else but me burn failed: {ex}");
        }
    }

    public static void PlayWhoElseButMeWave(Player player, bool second)
    {
        try
        {
            var visualsRoot = NCombatRoom.Instance?.GetCreatureNode(player?.Creature)?.Visuals;
            var staticModel = visualsRoot?.GetNodeOrNull<Sprite2D>("StaticModel");
            if (visualsRoot is not Node2D layer || staticModel?.Texture == null)
            {
                return;
            }

            var facing = staticModel.FlipH ? -1f : 1f;
            var height = staticModel.Texture.GetHeight() * staticModel.GlobalScale.Y;
            TrySwapToPose(player.Creature, staticModel, KakarotFormVisuals.ResolveAttackPosePath(player.Creature), 0.45f);
            PlaySfx(visualsRoot, "WhoElseButMeSfx", WaveSfxPath, second ? -3f : -5f, true);
            var fist = staticModel.GlobalPosition + new Vector2(facing * height * 0.42f, -height * 0.11f);
            KakarotSignatureFx.Wave(layer, fist, facing, ResolveFeetWorld(staticModel).Y,
                ReachToFarthestEnemy(player.Creature, fist), height,
                second ? WaveSecondCore : SelfDestructCore, second ? WaveSecondEdge : SelfDestructEdge, second);
            PlayImpactFeedback(second ? ShakeStrength.Medium : ShakeStrength.Weak, ShakeDuration.Short, hitStop: false);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] Who else but me failed: {ex}");
        }
    }

    // ── 气扩散 ────────────────────────────────────────────────
    // 照常切集气姿势、出集气气焰；额外让气化成光点飘到每张会被升级的手牌上。
    private const string KiDiffusionCardId = "KAKAROTMOD-KAKAROT_KI_DIFFUSION";

    private static void TryPlayKiDiffusionVfx(Player player, CardPlay cardPlay, string cardEntryId, Node visualsRoot, Sprite2D staticModel)
    {
        if (!string.Equals(cardEntryId, KiDiffusionCardId, StringComparison.OrdinalIgnoreCase) || visualsRoot is not Node2D layer)
        {
            return;
        }

        try
        {
            var targets = new List<Vector2>();
            var holders = new List<Control>();
            // 手牌界面只显示本机玩家的牌，队友打这张时只播身上的气浪。
            if (LocalContext.IsMe(player) && NPlayerHand.Instance is { } hand)
            {
                var toWorld = layer.GetCanvasTransform().AffineInverse();
                foreach (var card in player.PlayerCombatState.Hand.Cards)
                {
                    if (card == cardPlay.Card || card.IsUpgraded || hand.GetCardHolder(card) is not { } holder)
                    {
                        continue;
                    }

                    targets.Add(toWorld * (holder.GetGlobalTransformWithCanvas() * (holder.Size * 0.5f)));
                    holders.Add(holder);
                }
            }

            var height = staticModel.Texture.GetHeight() * staticModel.GlobalScale.Y;
            KakarotSignatureFx.KiDiffusion(layer, staticModel.ToGlobal(staticModel.GetRect().GetCenter()), height,
                targets.ToArray(), SelfDestructCore, SelfDestructEdge, i =>
                {
                    if (GodotObject.IsInstanceValid(holders[i]))
                    {
                        KakarotSignatureFx.CardGlint(holders[i], holders[i].Size * 0.5f, SelfDestructCore);
                    }
                });
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] Ki diffusion failed: {ex}");
        }
    }

    // ── 天贯拳 ────────────────────────────────────────────────
    // 「贯穿上天」：上勾拳命中后，光柱从敌人脚下直冲屏幕顶。演出本体在 Fx/KakarotSignatureFx。
    public static Node2D CreateHeavenPiercingHitVfx(Creature enemy)
    {
        try
        {
            // TopLevel：坐标直接用画布全局坐标，不受特效容器（Control）位置影响。
            var holder = new Node2D { Name = "KakarotHeavenPiercingFx", TopLevel = true };
            // 怪物大多是骨骼动画，没有 StaticModel 贴图，所以位置一律取引擎的受击框。
            var enemyNode = NCombatRoom.Instance?.GetCreatureNode(enemy);
            if (enemyNode == null)
            {
                return holder;
            }

            var chest = enemyNode.VfxSpawnPosition;
            var groundY = enemyNode.GetBottomOfHitbox().Y;
            var halfWidth = Mathf.Max(enemyNode.Hitbox.Size.X * 0.5f, 60f);
            holder.TreeEntered += () => Callable.From(() =>
            {
                // 引擎的特效容器是 Control，不是 Node2D，所以光柱直接画在命中节点自己身上，播完再释放。
                if (!GodotObject.IsInstanceValid(holder))
                {
                    return;
                }

                var topY = (holder.GetCanvasTransform().AffineInverse() * Vector2.Zero).Y;
                Color core = KiDefaultColor.Lerp(new Color(1f, 1f, 1f), 0.74f);
                KakarotSignatureFx.HeavenPiercing(holder, chest, groundY, topY, halfWidth, core, KiDefaultColor);
                KakarotFxKit.FreeLater(holder, 2.5f);
                PlaySfx(holder, "HeavenPiercingSfx", HeavenPiercingSfxPath, -4f, false);
                PlayImpactFeedback(ShakeStrength.Strong, ShakeDuration.Normal, hitStop: true);
            }).CallDeferred();

            return holder;
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] Heaven piercing failed: {ex}");
            return null;
        }
    }

    // ── 八臂拳 ────────────────────────────────────────────────
    // 「同时八只手」——重点是同一瞬间多个落点，不是连续打很多下。
    // 通用命中层每段只有一个爆点，读起来和普通连击没区别。
    private static int _eightArmedHitIndex;

    public static Node2D CreateEightArmedHitVfx(Creature enemy)
    {
        try
        {
            int index = _eightArmedHitIndex++;

            var holder = new Node2D { Name = "KakarotEightArmedFx", ZIndex = 31 };
            if (TryGetCreatureChestWorld(enemy, out Vector2 chest))
            {
                holder.TreeEntered += () =>
                {
                    if (GodotObject.IsInstanceValid(holder))
                    {
                        holder.GlobalPosition = chest;
                    }
                };
            }

            Color core = KiDefaultColor.Lerp(new Color(1f, 1f, 1f), 0.72f);

            // 一段命中同时开三个落点，沿一段弧排开，逐段换边。
            const int fists = 3;
            float side = index % 2 == 0 ? 1f : -1f;

            for (int i = 0; i < fists; i++)
            {
                float t = fists <= 1 ? 0.5f : i / (float)(fists - 1);
                float spread = Mathf.Lerp(-56f, 56f, t) * side;
                // 半径 18 的横向分量太小，三个落点几乎叠成一条竖线，
                // 读不出「多只手从不同方向来」。拉开成一段真正的弧。
                var at = new Vector2(
                    Mathf.Cos(Mathf.DegToRad(spread)) * 52f - 34f,
                    Mathf.Sin(Mathf.DegToRad(spread)) * 66f);

                var hit = new Sprite2D
                {
                    Texture = GetKiGlowTexture(),
                    Centered = true,
                    Material = CreateAdditiveMaterial(),
                    Modulate = new Color(core.R, core.G, core.B, 1f),
                    Scale = new Vector2(0.16f, 0.16f),
                    Position = at,
                    ZIndex = 2,
                };
                holder.AddChild(hit);

                // 3ms 级的错开：读作「几乎同时」，不是「连着打三下」。
                float delay = i * 0.028f;
                var tw = hit.CreateTween();
                tw.TweenInterval(delay);
                tw.TweenProperty(hit, "scale", new Vector2(0.95f, 0.95f), 0.07)
                    .SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
                tw.Parallel().TweenProperty(hit, "modulate:a", 0f, 0.16)
                    .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
                tw.TweenCallback(Callable.From(() => FreeIfValid(hit)));

                SpawnKiSparks(holder, 3, 0.42f, core,
                    Mathf.DegToRad(spread * 0.5f), Mathf.DegToRad(30f), 90f, 190f, 0.18f);
            }

            holder.AddChild(CreateBurst(
                GetParticleDotTexture(), core, KiDefaultColor,
                amount: 26, lifetime: 0.32f,
                speedMin: 130f, speedMax: 400f,
                scaleMin: 0.5f, scaleMax: 1.3f,
                baseAngle: 0f, halfSpread: Mathf.DegToRad(90f),
                gravity: new Vector2(0f, 300f), damping: 0f));

            return holder;
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] Eight armed failed: {ex}");
            return null;
        }
    }

    // ── 气功弹 ────────────────────────────────────────────────
    // 全卡组出现频率最高的一张（0 费初始牌），原本连专属命中层都没有，
    // 走的是引擎默认表现 —— 玩家看得最多的东西反而最没有身份。
    //
    // 它的机制是「上一张打的是技能就再打一发」。第二发必须和第一发长得不一样，
    // 否则「触发了」这件事只体现在数字上，画面上读不出来。
    // echo = true 就是第二发：更大、更白、外面多一圈扩散环。
    public static Func<Creature, Node2D> KiBlastHit(bool echo)
    {
        return enemy => BuildKiBlastHit(enemy, echo);
    }

    private static Node2D BuildKiBlastHit(Creature enemy, bool echo)
    {
        try
        {
            var holder = new Node2D { Name = echo ? "KakarotKiBlastEchoFx" : "KakarotKiBlastFx", ZIndex = 31 };
            if (TryGetCreatureChestWorld(enemy, out Vector2 chest))
            {
                holder.TreeEntered += () =>
                {
                    if (GodotObject.IsInstanceValid(holder))
                    {
                        holder.GlobalPosition = chest;
                    }
                };
            }

            // 回响那发把芯往白里推，和第一发的橙金拉开一档。
            Color core = KiDefaultColor.Lerp(new Color(1f, 1f, 1f), echo ? 0.88f : 0.68f);
            float size = echo ? 1.30f : 1f;

            // 命中球：小而快，气功弹是「点」不是「面」，不要做成爆炸。
            var ball = new Sprite2D
            {
                Texture = GetKiGlowTexture(),
                Centered = true,
                Material = CreateAdditiveMaterial(),
                Modulate = new Color(core.R, core.G, core.B, 1f),
                Scale = new Vector2(0.14f * size, 0.14f * size),
                ZIndex = 2,
            };
            holder.AddChild(ball);

            var tw = ball.CreateTween();
            tw.TweenProperty(ball, "scale", new Vector2(0.78f * size, 0.78f * size), 0.08)
                .SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
            tw.Parallel().TweenProperty(ball, "modulate:a", 0f, 0.18)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            tw.TweenCallback(Callable.From(() => FreeIfValid(ball)));

            // 第二发独有：一圈向外推的薄环，读作「又来了一下」。
            if (echo)
            {
                SpawnBlastRing(holder, core, KiDefaultColor, 1.7f, 0.62f, 0.26f);
            }

            SpawnKiSparks(holder, echo ? 5 : 3, 0.42f * size, core,
                0f, Mathf.DegToRad(70f), 120f, echo ? 330f : 240f, 0.20f);

            holder.AddChild(CreateBurst(
                GetParticleDotTexture(), core, KiDefaultColor,
                amount: echo ? 24 : 16, lifetime: 0.30f,
                speedMin: 110f, speedMax: echo ? 420f : 320f,
                scaleMin: 0.45f, scaleMax: 1.15f * size,
                baseAngle: 0f, halfSpread: Mathf.DegToRad(90f),
                gravity: new Vector2(0f, 280f), damping: 0f));

            return holder;
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] Ki blast hit failed: {ex}");
            return null;
        }
    }

    // ── 共用图元 ──────────────────────────────────────────────
    private static void SpawnBlastRing(
        Node2D holder, Color core, Color edge, float peak, float squash, float life)
    {
        var ring = new Sprite2D
        {
            Texture = CreateRingTexture(160, 0.045f, core, edge),
            Centered = true,
            Material = CreateAdditiveMaterial(),
            Modulate = new Color(1f, 1f, 1f, 0.72f),
            Scale = new Vector2(peak * 0.16f, peak * 0.16f * squash),
            ZIndex = 3,
        };
        holder.AddChild(ring);

        var tw = ring.CreateTween();
        tw.SetParallel(true);
        tw.TweenProperty(ring, "scale", new Vector2(peak, peak * squash), life)
            .SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(ring, "modulate:a", 0f, life)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tw.Chain().TweenCallback(Callable.From(() => FreeIfValid(ring)));
    }

    private static void SpawnBlastShards(
        Node2D holder, int count, Color core, Color edge,
        float size, float speedMin, float speedMax, float life)
    {
        var tex = CreateShardTexture(64, 16, core, edge);

        for (int i = 0; i < count; i++)
        {
            float angle = Mathf.Tau * (i / (float)count) + GD.Randf() * 0.28f;
            float speed = Mathf.Lerp(speedMin, speedMax, GD.Randf());
            float scale = size * Mathf.Lerp(0.6f, 1.4f, GD.Randf());

            var shard = new Sprite2D
            {
                Texture = tex,
                Centered = true,
                Material = CreateAdditiveMaterial(),
                Rotation = angle,
                Scale = new Vector2(scale * 1.2f, scale * 0.9f),
                ZIndex = 3,
            };
            holder.AddChild(shard);

            var to = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.78f) * speed;

            var tw = shard.CreateTween();
            tw.SetParallel(true);
            tw.TweenProperty(shard, "position", to, life)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(shard, "modulate:a", 0f, life)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
            tw.Chain().TweenCallback(Callable.From(() => FreeIfValid(shard)));
        }
    }
}
