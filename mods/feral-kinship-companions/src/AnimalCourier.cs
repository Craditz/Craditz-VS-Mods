#nullable enable
using System.Collections.Generic;
using System.Text;
using ProtoBuf;

namespace FeralKinshipCompanions;

[ProtoContract]
public sealed class AnimalCourierJob
{
    [ProtoMember(1)] public string Token = "";
    [ProtoMember(2)] public string Stage = "";
    [ProtoMember(3)] public string SenderUid = "";
    [ProtoMember(4)] public string RecipientUid = "";
    [ProtoMember(5)] public string SenderName = "";
    [ProtoMember(6)] public string RecipientName = "";
    [ProtoMember(7)] public long NativeId;
    [ProtoMember(8)] public string EntityCode = "";
    [ProtoMember(9)] public long DueUtcMs;
    [ProtoMember(10)] public long PhaseStartedUtcMs;
    [ProtoMember(11)] public long OfferExpiresUtcMs;
    [ProtoMember(12)] public string OfferSignature = "";
    [ProtoMember(13)] public string PreviousActivity = "atease";
    [ProtoMember(14)] public string Outcome = "";
    [ProtoMember(15)] public bool Hidden;
    [ProtoMember(16)] public double X;
    [ProtoMember(17)] public double Y;
    [ProtoMember(18)] public double Z;
    [ProtoMember(19)] public int Dimension;
    [ProtoMember(20)] public double SenderX;
    [ProtoMember(21)] public double SenderY;
    [ProtoMember(22)] public double SenderZ;
    [ProtoMember(23)] public string LatestOwnerMessage = "";
    [ProtoMember(24)] public long NoticeVersion;
    [ProtoMember(25)] public long LastOwnerNotice;
    [ProtoMember(26)] public bool NotifyRecipientOnReturn;
    [ProtoMember(27)] public bool HandedOver;
    [ProtoMember(28)] public double DepartX;
    [ProtoMember(29)] public double DepartZ;
    [ProtoMember(30)] public long TravelMs;
    [ProtoMember(31)] public string Failure = "";
    [ProtoMember(32)] public string DeliveryMessage = "";
    public bool Active => Stage is not ("" or "complete");
}
public partial class FoxPackRecordV2
{
    [ProtoMember(211)] public AnimalCourierJob? Courier;
}
[ProtoContract]
public sealed class AnimalCourierRequest
{
    [ProtoMember(1)] public string Action = "";
    [ProtoMember(2)] public long EntityId;
    [ProtoMember(3)] public string PeerUid = "";
    [ProtoMember(4)] public string Token = "";
    [ProtoMember(5)] public string DeliveryMessage = "";
}
[ProtoContract]
public sealed class AnimalCourierReply
{
    [ProtoMember(1)] public string Stage = "";
    [ProtoMember(2)] public long EntityId;
    [ProtoMember(3)] public string Token = "";
    [ProtoMember(4)] public string Title = "";
    [ProtoMember(5)] public string Message = "";
    [ProtoMember(6)] public List<string> Items = new();
    [ProtoMember(7)] public List<PackPlayerChoice> Players = new();
    [ProtoMember(8)] public string DeliveryMessage = "";
}

internal static class CourierMessage
{
    internal const int MaxLength = 240;

    // Plain text only. Bound and normalize on the server too; never split a surrogate pair.
    internal static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var text = new StringBuilder(MaxLength);
        bool space = false;
        foreach (Rune rune in value.EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(rune)) { space = text.Length > 0; continue; }
            if (Rune.IsControl(rune)) continue;
            int required = rune.Utf16SequenceLength + (space ? 1 : 0);
            if (text.Length + required > MaxLength) break;
            if (space) text.Append(' ');
            text.Append(rune.ToString());
            space = false;
        }
        return text.ToString();
    }
}
