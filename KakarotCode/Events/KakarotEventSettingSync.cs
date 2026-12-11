using BaseLib.Abstracts;
using HarmonyLib;
using KakarotMod.KakarotCode.Config;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Runs;

namespace KakarotMod.KakarotCode.Events;

/// <summary>
/// 联机时「关闭额外事件」以房主为准：开局 / 读档时房主把自己的设置连同种子广播出去，
/// 各端（含房主自己）都按这份快照判断，事件池才不会分叉。单人照旧读实时设置。
/// </summary>
internal static class KakarotEventSettingSync
{
    private static string _seed;
    private static bool _disabled;

    internal static bool ExtraEventsDisabled(IRunState runState)
    {
        if (RunManager.Instance.IsSingleplayerOrFakeMultiplayer)
        {
            return KakarotModConfig.DisableExtraEvents;
        }

        return _disabled && _seed == runState.Rng.StringSeed;
    }

    internal static void Remember(string seed, bool disabled)
    {
        _seed = seed;
        _disabled = disabled;
    }
}

public sealed class KakarotEventSettingMessage : ICustomMessage
{
    public string Seed;
    public bool Disabled;

    public bool ShouldBroadcast => true;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteString(Seed);
        writer.WriteBool(Disabled);
    }

    public void Deserialize(PacketReader reader)
    {
        Seed = reader.ReadString();
        Disabled = reader.ReadBool();
    }

    public void HandleMessage(ulong senderId) => KakarotEventSettingSync.Remember(Seed, Disabled);
}

// 新开和读档都会走这里，此时 BaseLib 已注册好自定义消息。
[HarmonyPatch(typeof(RunManager), "InitializeRunLobby")]
internal static class KakarotEventSettingBroadcastPatch
{
    private static void Postfix(INetGameService netService, RunState state)
    {
        if (netService.Type != NetGameType.Host)
        {
            return;
        }

        var seed = state.Rng.StringSeed;
        var disabled = KakarotModConfig.DisableExtraEvents;
        KakarotEventSettingSync.Remember(seed, disabled);
        CustomMessageWrapper.Send(new KakarotEventSettingMessage { Seed = seed, Disabled = disabled }, netService);
    }
}
