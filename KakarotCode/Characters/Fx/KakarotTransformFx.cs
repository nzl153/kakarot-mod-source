using System;
using Godot;

namespace KakarotMod.KakarotCode.Characters.Fx;

// 变身演出：下沉蓄力 → 新旧发色来回闪 → 白闪爆开 → 定住新形态的蓄力姿势 → 回到站姿。
// 内敛型（超赛神、自在极意）身体不动、不闪头发、不扬尘，细光往身上收，新形态淡入时只亮一层柔光。
// 挂在立绘的父节点上，自己用 _Process 推时间线；新形态的贴图要等 Power 结算后由外部 SetTarget 送进来。
public sealed partial class KakarotTransformFx : Node2D
{
    public const string NodeName = "KakarotTransformFx";

    private const float SinkEnd = 0.14f;
    private const float MinHold = 0.62f;
    private const float GiveUp = 1.6f;
    private const float FlashFade = 0.22f;
    private const float BurstSeconds = 0.08f;
    private const float SettleSeconds = 0.26f;
    private const float HoldNew = 0.5f;
    private const float CrossfadeSeconds = 0.14f;
    private const float RestrainedFadeSeconds = 0.35f;
    private const float RestrainedFlash = 0.3f;

    // 新、旧、新、旧……交替，越闪越快，最后一下落在新形态上。
    private static readonly float[] FlickerFrames = { 0.07f, 0.09f, 0.06f, 0.07f, 0.05f, 0.05f, 0.04f };

    private Sprite2D _model;
    private Sprite2D _flash;
    private Vector2 _restPos;
    private Vector2 _restScale;
    private Texture2D _oldIdle;
    private Texture2D _oldCharge;
    private Texture2D _newIdle;
    private Texture2D _newCharge;
    private Texture2D _pendingIdle;
    private Texture2D _pendingCharge;
    private Color _pendingTint;
    private Color _tint = new(1f, 0.85f, 0.35f);
    private float _t;
    private float _targetAt = -1f;
    private float _flickerAt = -1f;
    private float _flashAt = -1f;
    private float _nextDebris = 0.2f;
    private bool _crossfaded;
    private bool _restrained;
    private float _nextMote = 0.1f;
    private RandomNumberGenerator _rng;
    private bool _done;

    public event Action Flashed;
    public event Action<Texture2D> Finished;

    public bool IsActive => !_done;

    public Texture2D OldIdle => _oldIdle;

    public bool Restrained => _restrained;

    public static KakarotTransformFx Begin(Sprite2D model, Vector2 restPos, Vector2 restScale, Texture2D oldIdle, Texture2D oldCharge, bool restrained = false, Color? tint = null)
    {
        if (model?.GetParent() is not Node2D parent)
        {
            return null;
        }

        parent.GetNodeOrNull<KakarotTransformFx>(NodeName)?.FinishNow();

        var fx = new KakarotTransformFx
        {
            Name = NodeName,
            _model = model,
            _restPos = restPos,
            _restScale = restScale,
            _oldIdle = oldIdle,
            _oldCharge = oldCharge ?? oldIdle,
            _restrained = restrained,
            _tint = tint ?? new Color(1f, 0.85f, 0.35f),
            _rng = new RandomNumberGenerator { Seed = model.GetInstanceId() },
        };
        parent.AddChild(fx);

        model.Texture = fx._oldCharge;
        model.Rotation = 0f;
        fx._flash = KakarotFxKit.CopyLook(model);
        fx._flash.Material = KakarotFxKit.Silhouette(Colors.White, 0f);
        model.AddChild(fx._flash);

        if (!restrained)
        {
            KakarotFxKit.SpawnGroundDust(parent, fx.Ground, 6, 110f, new Color(0.8f, 0.74f, 0.64f, 0.16f), 0.7f);
        }

        return fx;
    }

    private Vector2 Ground => new(_restPos.X, 0f);

    public void SetTarget(Texture2D newIdle, Texture2D newCharge, Color tint)
    {
        if (newIdle == null)
        {
            return;
        }

        _pendingIdle = null;
        _newIdle = newIdle;
        _newCharge = newCharge ?? newIdle;
        _tint = tint;
        if (_done)
        {
            _model.Texture = newIdle;
            return;
        }

        if (_targetAt < 0f)
        {
            _targetAt = _t;
        }
    }

    // 变身卡结算途中会先摘掉旧形态，那一下的贴图不是目标形态，先记着；到放弃时间还没等到目标形态才用它。
    public void SetPending(Texture2D newIdle, Texture2D newCharge, Color tint)
    {
        _pendingIdle = newIdle;
        _pendingCharge = newCharge;
        _pendingTint = tint;
    }

    public void ClearTarget()
    {
        _pendingIdle = null;
        if (_done)
        {
            return;
        }

        if (_flashAt >= 0f)
        {
            _newIdle = _oldIdle;
            _newCharge = _oldCharge;
            return;
        }

        _newIdle = null;
        _newCharge = null;
        _targetAt = -1f;
        _flickerAt = -1f;
        SetTexture(_oldCharge);
        SetFlash(0f);
    }

    // 被别的动作打断时直接落到最终状态。
    public void FinishNow()
    {
        if (_done)
        {
            return;
        }

        if (_flashAt < 0f && _newIdle != null)
        {
            Flashed?.Invoke();
        }

        Finish();
    }

    public override void _Process(double delta)
    {
        if (_done || !GodotObject.IsInstanceValid(_model))
        {
            QueueFree();
            return;
        }

        _t += (float)delta;

        if (_flickerAt < 0f)
        {
            if (_targetAt >= 0f)
            {
                _flickerAt = Mathf.Max(MinHold, _targetAt + 0.08f);
            }
            else if (_t >= GiveUp && _pendingIdle != null)
            {
                SetTarget(_pendingIdle, _pendingCharge, _pendingTint);
            }
            else if (_t >= GiveUp)
            {
                // 没变成（比如超赛神还差次数），只当一次聚气。
                Finish();
                return;
            }
        }

        UpdateFlicker();
        UpdateBody();
        UpdateDebris();

        if (_flashAt >= 0f && !_crossfaded && _t >= _flashAt + HoldNew)
        {
            _crossfaded = true;
            Crossfade(_newCharge, _newIdle, CrossfadeSeconds);
        }

        if (_flashAt >= 0f && _t >= _flashAt + HoldNew + CrossfadeSeconds)
        {
            Finish();
        }
    }

    private void UpdateFlicker()
    {
        if (_flickerAt < 0f || _t < _flickerAt)
        {
            return;
        }

        if (_flashAt < 0f && _restrained)
        {
            StartFlash();
        }
        else if (_flashAt < 0f)
        {
            var local = _t - _flickerAt;
            var frame = 0;
            while (frame < FlickerFrames.Length && local >= FlickerFrames[frame])
            {
                local -= FlickerFrames[frame];
                frame++;
            }

            if (frame >= FlickerFrames.Length)
            {
                StartFlash();
            }
            else
            {
                var isNew = frame % 2 == 0;
                SetTexture(isNew ? _newCharge : _oldCharge);
                SetFlash(isNew ? 0.45f * (1f - local / FlickerFrames[frame]) : 0f);
            }
        }

        if (_flashAt >= 0f)
        {
            SetFlash(_restrained
                ? RestrainedFlash * Mathf.Sin(Mathf.Pi * Mathf.Clamp((_t - _flashAt) / (RestrainedFadeSeconds * 1.6f), 0f, 1f))
                : Mathf.Clamp(1f - (_t - _flashAt) / FlashFade, 0f, 1f));
        }
    }

    private void StartFlash()
    {
        _flashAt = _t;
        if (_restrained)
        {
            Crossfade(_oldCharge, _newCharge, RestrainedFadeSeconds);
        }
        else
        {
            SetTexture(_newCharge);
            SetFlash(1f);
        }

        if (GetParent() is Node2D parent)
        {
            if (_restrained)
            {
                SoftBloom(parent);
            }
            else
            {
                KakarotFxKit.SpawnGroundRing(parent, Ground, new Color(_tint.R, _tint.G, _tint.B, 0.75f), 330f, 0.32f);
                KakarotFxKit.SpawnGroundRing(parent, Ground + new Vector2(0f, -4f), new Color(1f, 1f, 1f, 0.5f), 200f, 0.2f);
                KakarotFxKit.SpawnGroundDust(parent, Ground, 14, 240f, new Color(0.84f, 0.77f, 0.66f, 0.24f), 0.8f);
                KakarotFxKit.SpawnDebris(parent, Ground, 14, 150f, 260f, 0.75f, 0.04f);
            }
        }

        Flashed?.Invoke();
    }

    private void UpdateBody()
    {
        _flash.FlipH = _model.FlipH;
        if (_restrained)
        {
            _model.Scale = _restScale;
            _model.Position = _restPos;
            return;
        }

        float sx, sy;
        if (_flashAt >= 0f)
        {
            var since = _t - _flashAt;
            if (since < BurstSeconds)
            {
                var p = Ease(since / BurstSeconds);
                sx = Mathf.Lerp(1.03f, 0.98f, p);
                sy = Mathf.Lerp(0.94f, 1.05f, p);
            }
            else
            {
                var p = Mathf.Clamp((since - BurstSeconds) / SettleSeconds, 0f, 1f);
                p = 0.5f - 0.5f * Mathf.Cos(Mathf.Pi * p);
                sx = Mathf.Lerp(0.98f, 1f, p);
                sy = Mathf.Lerp(1.05f, 1f, p);
            }
        }
        else if (_t < SinkEnd)
        {
            var p = Ease(_t / SinkEnd);
            sx = 1f + 0.03f * p;
            sy = 1f - 0.045f * p;
        }
        else
        {
            var p = Mathf.Clamp((_t - SinkEnd) / 0.8f, 0f, 1f);
            sx = 1.03f;
            sy = Mathf.Lerp(0.955f, 0.94f, p);
        }

        _model.Scale = new Vector2(_restScale.X * sx, _restScale.Y * sy);
        _model.Position = new Vector2(_restPos.X, _restPos.Y * sy);
    }

    private void UpdateDebris()
    {
        if (_flashAt >= 0f || GetParent() is not Node2D parent)
        {
            return;
        }

        if (_restrained)
        {
            UpdateMotes(parent);
            return;
        }

        if (_t < _nextDebris)
        {
            return;
        }

        _nextDebris = _t + 0.14f;
        KakarotFxKit.SpawnDebris(parent, Ground, 2, 110f, 90f, 0.9f, 0.1f);
    }

    // 内敛型：细光从四周往胸口收。
    private void UpdateMotes(Node2D parent)
    {
        if (_t < _nextMote)
        {
            return;
        }

        _nextMote = _t + 0.06f;
        var height = _model.Texture.GetHeight() * _restScale.Y;
        var chest = _restPos + new Vector2(0f, -height * 0.12f);
        for (var i = 0; i < 2; i++)
        {
            var angle = _rng.RandfRange(0f, Mathf.Tau);
            var start = chest + Vector2.FromAngle(angle) * height * _rng.RandfRange(0.45f, 0.7f);
            var mote = new Sprite2D
            {
                Texture = KakarotFxKit.SoftDot,
                Material = KakarotFxKit.Additive(),
                Modulate = new Color(_tint, 0f),
                Scale = new Vector2(0.09f, 0.22f) * _rng.RandfRange(0.9f, 1.4f),
            };
            parent.AddChild(mote);
            mote.Position = start;
            // 拉长的光点，长轴朝向胸口，看得出是在往里收。
            mote.Rotation = (chest - start).Angle() + Mathf.Pi / 2f;
            var tw = mote.CreateTween().SetParallel(true);
            tw.TweenProperty(mote, "position", chest, 0.38f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            tw.TweenProperty(mote, "modulate:a", 0.6f, 0.12f);
            tw.TweenProperty(mote, "scale", mote.Scale * 0.4f, 0.38f);
            KakarotFxKit.FreeLater(mote, 0.4f);
        }
    }

    // 内敛型的白闪：不炸地面，胸口一团柔光慢慢散开。
    private void SoftBloom(Node2D parent)
    {
        var height = _model.Texture.GetHeight() * _restScale.Y;
        var glow = new Sprite2D
        {
            Texture = KakarotFxKit.SoftDot,
            Material = KakarotFxKit.Additive(),
            Modulate = new Color(_tint, 0.4f),
            Scale = Vector2.One * height / 256f,
        };
        parent.AddChild(glow);
        glow.Position = _restPos + new Vector2(0f, -height * 0.1f);
        var tw = glow.CreateTween().SetParallel(true);
        tw.TweenProperty(glow, "scale", Vector2.One * height * 1.4f / 256f, 0.7f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(glow, "modulate:a", 0f, 0.7f);
        KakarotFxKit.FreeLater(glow, 0.75f);
    }

    private void SetTexture(Texture2D texture)
    {
        if (texture != null && _model.Texture != texture)
        {
            _model.Texture = texture;
            _flash.Texture = texture;
        }
    }

    private void SetFlash(float amount)
    {
        ((ShaderMaterial)_flash.Material).SetShaderParameter("amount", amount);
    }

    private void Crossfade(Texture2D from, Texture2D to, float seconds)
    {
        if (from == to || to == null)
        {
            return;
        }

        var overlay = KakarotFxKit.CopyLook(_model);
        overlay.Texture = from;
        _model.AddChild(overlay);
        SetTexture(to);
        var tw = overlay.CreateTween();
        tw.TweenProperty(overlay, "modulate:a", 0f, seconds);
        KakarotFxKit.FreeLater(overlay, seconds + 0.05f);
    }

    private void Finish()
    {
        if (_done)
        {
            return;
        }

        _done = true;
        var final = _newIdle ?? _oldIdle;
        if (GodotObject.IsInstanceValid(_model))
        {
            _model.Texture = final;
            _model.Position = _restPos;
            _model.Scale = _restScale;
        }

        if (GodotObject.IsInstanceValid(_flash))
        {
            _flash.QueueFree();
        }

        // 先让出名字，紧接着开始的下一段演出才能按名字找到。
        Name = NodeName + "Done";
        Finished?.Invoke(final);
        QueueFree();
    }

    private static float Ease(float p) => 1f - (1f - p) * (1f - p);
}
