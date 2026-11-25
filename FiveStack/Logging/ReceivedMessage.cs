using System.Text.Json;
using System.Text.Json.Serialization;
using FiveStack.Messaging;

namespace FiveStack.Logging;

/// <summary>A snapshot of the complete concrete message, before a mutable payload can change.</summary>
public sealed record ReceivedMessage(
    Guid MessageId, DateTime TimestampUtc, string Source, string? DeviceId,
    MessageType MessageType, string PayloadJson)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
    };

    internal static ReceivedMessage Capture(Message message) => new(
        message.MessageId, message.TimestampUtc, message.Source, message.DeviceId,
        message.MessageType, JsonSerializer.Serialize(message, message.GetType(), Options));
}
