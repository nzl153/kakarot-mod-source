using System;
using Godot;
using KakarotMod.KakarotCode.Characters.Fx;
using MegaCrit.Sts2.Core.Entities.Creatures;

namespace KakarotMod.KakarotCode.Characters;

// 纯表现节点：不返回 Task，也不进入任何战斗结算链。
internal sealed partial class KakarotAuraVfx : Node2D
{
    private Sprite2D _staticModel;
    private Node2D _frontRoot;
    private Creature _creature;
    private ShaderMaterial _backMaterial;
    private ShaderMaterial _frontMaterial;
    private ShaderMaterial _kaiokenOuterMaterial;
    private Sprite2D _kaiokenOuterAura;
    private LightningBolt[] _lightningBolts = [];
    private CpuParticles2D _backParticles;
    private CpuParticles2D _frontParticles;
    private KakarotParticleStyle _particleStyle;

    private KakarotAuraPalette _fromPalette;
    private KakarotAuraPalette _targetPalette;
    private KakarotAuraForm _targetForm;
    private float _elapsed;
    private float _duration;
    private float _colorElapsed;
    private float _lightningElapsed;
    private float _lightningNextFlashDelay;
    private float _lightningFlashDuration;
    private float _currentIntensity;
    private float _visualActivity;
    private float _burstStartIntensity;
    private float _retireStartIntensity;
    private float _retireElapsed;
    private int _lightningStep;
    private int _activeLightningBoltCount;
    private bool _formRefreshPending;
    private bool _burstActive;
    private bool _retiring;

    internal static void TryPlay(Sprite2D staticModel, Creature creature, string cardEntryId)
    {
        try
        {
            if (!IsUsable(staticModel, creature) ||
                !KakarotAuraFormResolver.TryResolvePlayback(
                    cardEntryId,
                    creature,
                    out var playback,
                    out var target,
                    out var waitForSuccessfulForm) ||
                staticModel.GetParent() is not Node2D parent)
            {
                return;
            }

            var aura = parent.GetNodeOrNull<KakarotAuraVfx>(KakarotAuraConfig.NodeName);
            if (aura == null)
            {
                aura = new KakarotAuraVfx { Name = KakarotAuraConfig.NodeName };
                parent.AddChild(aura);
                if (!aura.Initialize(staticModel, creature))
                {
                    aura.FreeLayers();
                    return;
                }
            }

            aura.Restart(playback, target, waitForSuccessfulForm);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] KakarotAuraVfx.TryPlay failed: {ex.Message}");
        }
    }

    internal static void NotifyFormChangedDeferred(Sprite2D staticModel, Creature creature)
    {
        try
        {
            if (!IsUsable(staticModel, creature) || staticModel.GetParent() is not Node parent)
            {
                return;
            }

            var form = KakarotAuraFormResolver.ResolveCurrent(creature);
            var aura = parent.GetNodeOrNull<KakarotAuraVfx>(KakarotAuraConfig.NodeName);
            if (aura == null && KakarotAuraConfig.IsPersistent(form))
            {
                aura = new KakarotAuraVfx { Name = KakarotAuraConfig.NodeName };
                parent.AddChild(aura);
                if (!aura.Initialize(staticModel, creature))
                {
                    aura.FreeLayers();
                    return;
                }

                aura.StartPersistent(form);
            }

            if (aura != null)
            {
                // 下一帧再读取 Power，保持通知完全脱离结算调用栈。
                aura._formRefreshPending = true;
            }
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] KakarotAuraVfx.NotifyFormChangedDeferred failed: {ex.Message}");
        }
    }

    internal static void Stop(Sprite2D staticModel)
    {
        try
        {
            if (staticModel == null || !GodotObject.IsInstanceValid(staticModel) ||
                staticModel.GetParent() is not Node parent)
            {
                return;
            }

            parent.GetNodeOrNull<KakarotAuraVfx>(KakarotAuraConfig.NodeName)?.FreeLayers();
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Kakarot][Vfx] KakarotAuraVfx.Stop failed: {ex.Message}");
        }
    }

    public override void _Process(double delta)
    {
        if (!IsUsable(_staticModel, _creature))
        {
            FreeLayers();
            return;
        }

        if (_formRefreshPending)
        {
            _formRefreshPending = false;
            HandleFormRefresh(KakarotAuraFormResolver.ResolveCurrent(_creature));
        }

        float dt = (float)Math.Max(delta, 0.0);
        _elapsed += dt;
        _colorElapsed += dt;
        _lightningElapsed += dt;
        if (_retiring)
        {
            _retireElapsed += dt;
        }

        if (_burstActive && _elapsed >= _duration)
        {
            CompleteBurst();
            if (IsQueuedForDeletion())
            {
                return;
            }
        }

        if (_retiring && _retireElapsed >= KakarotAuraConfig.FadeOutDuration)
        {
            FreeLayers();
            return;
        }

        SyncToModel();
        UpdatePalette();
        UpdateVisibility();
        UpdateLightning();
        UpdateParticles();
    }

    // 界王拳和自在极意的常驻粒子，跟着当前形态切换，人物隐藏或退场时停发。
    private void UpdateParticles()
    {
        var style = _retiring || !Visible ? KakarotParticleStyle.None : _targetForm switch
        {
            KakarotAuraForm.Kaioken or KakarotAuraForm.SuperSaiyanBlueKaioken => KakarotParticleStyle.Kaioken,
            KakarotAuraForm.UltraInstinctOmen => KakarotParticleStyle.UltraInstinctOmen,
            KakarotAuraForm.PerfectUltraInstinct => KakarotParticleStyle.PerfectUltraInstinct,
            _ => KakarotParticleStyle.None,
        };
        if (style == _particleStyle)
        {
            return;
        }

        _particleStyle = style;
        KakarotFormParticles.Apply(_backParticles, style, 0.5f);
        KakarotFormParticles.Apply(_frontParticles, style, 0.5f);
    }

    private bool Initialize(Sprite2D staticModel, Creature creature)
    {
        if (!ResourceLoader.Exists(KakarotAuraConfig.ShaderPath) ||
            !ResourceLoader.Exists(KakarotAuraConfig.TexturePath))
        {
            return false;
        }

        var shader = ResourceLoader.Load<Shader>(KakarotAuraConfig.ShaderPath);
        var texture = ResourceLoader.Load<Texture2D>(KakarotAuraConfig.TexturePath);
        if (shader == null || texture == null)
        {
            return false;
        }

        _staticModel = staticModel;
        _creature = creature;
        _backMaterial = CreateMaterial(
            shader,
            false,
            KakarotAuraConfig.BackOpacity,
            0f,
            KakarotAuraConfig.BackFlowSpeed);
        _frontMaterial = CreateMaterial(
            shader,
            true,
            KakarotAuraConfig.FrontOpacity,
            KakarotAuraConfig.FrontPhaseOffset,
            KakarotAuraConfig.FrontFlowSpeed);

        _kaiokenOuterMaterial = CreateMaterial(
            shader, false, KakarotAuraConfig.KaiokenOuterOpacity,
            KakarotAuraConfig.FrontPhaseOffset, KakarotAuraConfig.BackFlowSpeed);
        SetPalette(_kaiokenOuterMaterial, KakarotAuraConfig.GetPalette(KakarotAuraForm.Kaioken));
        _kaiokenOuterAura = CreateAuraLayer("KaiokenOuterAura", texture, _kaiokenOuterMaterial);
        _kaiokenOuterAura.Scale *= KakarotAuraConfig.KaiokenOuterScale;
        _kaiokenOuterAura.Position = KakarotAuraConfig.KaiokenOuterOffset;
        AddChild(_kaiokenOuterAura);
        AddChild(CreateAuraLayer("BackAura", texture, _backMaterial));
        _frontRoot = new Node2D { Name = KakarotAuraConfig.FrontNodeName };
        _frontRoot.AddChild(CreateAuraLayer("FrontAura", texture, _frontMaterial));
        _backParticles = KakarotFormParticles.Create("BackParticles");
        _frontParticles = KakarotFormParticles.Create("FrontParticles");
        AddChild(_backParticles);
        _frontRoot.AddChild(_frontParticles);
        CreateLightningArcs();

        // 前后层靠树顺序夹住人物，不抬 ZIndex，否则会盖住选牌等弹层。
        if (GetParent() is Node parent)
        {
            parent.MoveChild(this, staticModel.GetIndex());
            parent.AddChild(_frontRoot);
            parent.MoveChild(_frontRoot, staticModel.GetIndex() + 1);
        }

        SyncToModel();

        SetProcess(true);
        return true;
    }

    private void Restart(KakarotAuraPlayback playback, KakarotAuraForm target, bool waitForSuccessfulForm)
    {
        _burstStartIntensity = _currentIntensity;
        _burstActive = true;
        _retiring = false;
        _retireElapsed = 0f;
        _elapsed = 0f;
        _duration = waitForSuccessfulForm
            ? KakarotAuraConfig.SuccessfulFormWaitDuration
            : playback == KakarotAuraPlayback.Transform
                ? KakarotAuraConfig.TransformDuration
                : KakarotAuraConfig.ChargeDuration;
        _colorElapsed = KakarotAuraConfig.ColorTransitionDuration;
        _lightningElapsed = KakarotAuraConfig.PersistentLightningMaxInterval;
        _lightningNextFlashDelay = 0f;
        _formRefreshPending = false;

        var currentForm = KakarotAuraFormResolver.ResolveCurrent(_creature);
        _fromPalette = KakarotAuraConfig.GetPalette(currentForm);
        _targetPalette = _fromPalette;
        _targetForm = currentForm;

        if (!waitForSuccessfulForm && target != currentForm)
        {
            BeginPaletteTransition(target);
        }

        SetLayersVisible(true);
        UpdatePalette();
        UpdateVisibility();
    }

    private void StartPersistent(KakarotAuraForm form)
    {
        _fromPalette = KakarotAuraConfig.GetPalette(form);
        _targetPalette = _fromPalette;
        _targetForm = form;
        _colorElapsed = KakarotAuraConfig.ColorTransitionDuration;
        _lightningElapsed = KakarotAuraConfig.PersistentLightningMaxInterval;
        _lightningNextFlashDelay = 0f;
        _burstActive = false;
        _retiring = false;
        _currentIntensity = KakarotAuraConfig.PersistentIntensity;
        SetLayersVisible(true);
        UpdatePalette();
        UpdateVisibility();
    }

    private void HandleFormRefresh(KakarotAuraForm form)
    {
        BeginPaletteTransition(form);
        if (_burstActive)
        {
            return;
        }

        if (KakarotAuraConfig.IsPersistent(form))
        {
            _retiring = false;
            _retireElapsed = 0f;
            return;
        }

        BeginRetire();
    }

    private void CompleteBurst()
    {
        _burstActive = false;
        _elapsed = 0f;

        var currentForm = KakarotAuraFormResolver.ResolveCurrent(_creature);
        BeginPaletteTransition(currentForm);
        if (KakarotAuraConfig.IsPersistent(currentForm))
        {
            _retiring = false;
            _retireElapsed = 0f;
            _currentIntensity = KakarotAuraConfig.PersistentIntensity;
            return;
        }

        FreeLayers();
    }

    private void BeginRetire()
    {
        if (_retiring)
        {
            return;
        }

        _retiring = true;
        _retireElapsed = 0f;
        _retireStartIntensity = _currentIntensity;
    }

    private void BeginPaletteTransition(KakarotAuraForm form)
    {
        if (form == _targetForm)
        {
            return;
        }

        _fromPalette = InterpolatePalette();
        _targetPalette = KakarotAuraConfig.GetPalette(form);
        _targetForm = form;
        _colorElapsed = 0f;
        if (_targetPalette.HasLightning)
        {
            _lightningElapsed = KakarotAuraConfig.PersistentLightningMaxInterval;
            _lightningNextFlashDelay = 0f;
        }
    }

    private void SyncToModel()
    {
        float scaleRatio = Math.Abs(_staticModel.Scale.X) / KakarotAuraConfig.ReferenceModelScale;
        if (!float.IsFinite(scaleRatio) || scaleRatio <= 0.01f)
        {
            scaleRatio = 1f;
        }

        Position = _staticModel.Position + KakarotAuraConfig.Offset * scaleRatio;
        Scale = Vector2.One * scaleRatio;
        Rotation = _staticModel.Rotation;
        ZIndex = _staticModel.ZIndex;
        SetLayersVisible(_staticModel.Visible && !_creature.IsDead);

        _frontRoot.Position = Position;
        _frontRoot.Scale = Scale;
        _frontRoot.Rotation = Rotation;
        _frontRoot.ZIndex = ZIndex;
    }

    private void SetLayersVisible(bool visible)
    {
        Visible = visible;
        _frontRoot.Visible = visible;
    }

    private void FreeLayers()
    {
        if (_frontRoot != null && GodotObject.IsInstanceValid(_frontRoot))
        {
            _frontRoot.QueueFree();
        }

        QueueFree();
    }

    private void UpdatePalette()
    {
        var palette = InterpolatePalette();
        SetPalette(_backMaterial, palette);
        SetPalette(_frontMaterial, palette);
    }

    private void UpdateVisibility()
    {
        float intensity;
        float activity;
        if (_burstActive)
        {
            float fadeIn = SmoothStep(Math.Clamp(
                _elapsed / KakarotAuraConfig.FadeInDuration,
                0f,
                1f));
            float remaining = _duration - _elapsed;
            float fadeOut = SmoothStep(Math.Clamp(
                remaining / KakarotAuraConfig.FadeOutDuration,
                0f,
                1f));
            activity = Math.Min(fadeIn, fadeOut);

            float endIntensity = KakarotAuraConfig.IsPersistent(
                KakarotAuraFormResolver.ResolveCurrent(_creature))
                ? KakarotAuraConfig.PersistentIntensity
                : 0f;
            intensity = _elapsed < KakarotAuraConfig.FadeInDuration
                ? Mathf.Lerp(_burstStartIntensity, 1f, fadeIn)
                : remaining < KakarotAuraConfig.FadeOutDuration
                    ? Mathf.Lerp(endIntensity, 1f, fadeOut)
                    : 1f;
        }
        else if (_retiring)
        {
            float retireProgress = SmoothStep(Math.Clamp(
                _retireElapsed / KakarotAuraConfig.FadeOutDuration,
                0f,
                1f));
            intensity = Mathf.Lerp(_retireStartIntensity, 0f, retireProgress);
            activity = 0f;
        }
        else
        {
            intensity = KakarotAuraConfig.PersistentIntensity;
            activity = 0f;
        }

        _currentIntensity = intensity;
        _visualActivity = activity;

        _backMaterial.SetShaderParameter("intensity", intensity);
        _frontMaterial.SetShaderParameter("intensity", intensity);
        _kaiokenOuterAura.Visible = _targetForm == KakarotAuraForm.SuperSaiyanBlueKaioken;
        _kaiokenOuterMaterial.SetShaderParameter("intensity", intensity);
        float flowScale = Mathf.Lerp(
            KakarotAuraConfig.PersistentFlowSpeedScale,
            1f,
            activity);
        _backMaterial.SetShaderParameter("flow_speed", KakarotAuraConfig.BackFlowSpeed * flowScale);
        _frontMaterial.SetShaderParameter("flow_speed", KakarotAuraConfig.FrontFlowSpeed * flowScale);
        _kaiokenOuterMaterial.SetShaderParameter("flow_speed", KakarotAuraConfig.BackFlowSpeed * flowScale);
    }

    private KakarotAuraPalette InterpolatePalette()
    {
        float progress = GetColorProgress();
        return new KakarotAuraPalette(
            _fromPalette.Primary.Lerp(_targetPalette.Primary, progress),
            _fromPalette.Secondary.Lerp(_targetPalette.Secondary, progress),
            _fromPalette.Lightning.Lerp(_targetPalette.Lightning, progress),
            _targetPalette.HasLightning);
    }

    private float GetColorProgress() => SmoothStep(Math.Clamp(
        _colorElapsed / KakarotAuraConfig.ColorTransitionDuration,
        0f,
        1f));

    private static Sprite2D CreateAuraLayer(
        string name,
        Texture2D texture,
        ShaderMaterial material) =>
        new()
        {
            Name = name,
            Texture = texture,
            Scale = KakarotAuraConfig.SpriteScale,
            Material = material,
        };

    private static ShaderMaterial CreateMaterial(
        Shader shader,
        bool frontLayer,
        float opacity,
        float phaseOffset,
        float flowSpeed)
    {
        var material = new ShaderMaterial { Shader = shader };
        material.SetShaderParameter("opacity", opacity);
        material.SetShaderParameter("flow_speed", flowSpeed);
        material.SetShaderParameter("front_layer", frontLayer ? 1f : 0f);
        material.SetShaderParameter("phase_offset", phaseOffset);
        material.SetShaderParameter("intensity", 0f);
        return material;
    }

    private static void SetPalette(ShaderMaterial material, KakarotAuraPalette palette)
    {
        material.SetShaderParameter("primary_color", palette.Primary);
        material.SetShaderParameter("secondary_color", palette.Secondary);
    }

    private static bool IsUsable(Sprite2D staticModel, Creature creature) =>
        staticModel != null &&
        GodotObject.IsInstanceValid(staticModel) &&
        creature != null &&
        !creature.IsDead;

    private static float SmoothStep(float value) => value * value * (3f - 2f * value);
}
