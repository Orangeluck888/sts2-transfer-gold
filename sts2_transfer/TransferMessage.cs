using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;

namespace Transfer;

public struct TransferMessage : INetMessage, IPacketSerializable
{
    public ulong targetPlayerId;
    public int amount;

    public bool ShouldBroadcast => true;

    public NetTransferMode Mode => NetTransferMode.Reliable;

    public LogLevel LogLevel => LogLevel.Info;

    public void Serialize(PacketWriter writer)
    {
        // 当前 API 上没有 WriteUInt64 / WriteInt32，统一按字符串序列化，保持兼容性
        writer.WriteString(targetPlayerId.ToString());
        writer.WriteString(amount.ToString());
    }

    public void Deserialize(PacketReader reader)
    {
        var idStr = reader.ReadString();
        var amountStr = reader.ReadString();

        if (!ulong.TryParse(idStr, out targetPlayerId))
            targetPlayerId = 0;

        if (!int.TryParse(amountStr, out amount))
            amount = 0;
    }
}
