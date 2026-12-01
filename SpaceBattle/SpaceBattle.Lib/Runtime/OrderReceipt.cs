using System.Text.Json.Serialization;

namespace SpaceBattle.Lib;

public sealed record OrderReceipt(Guid OrderId, OrderExecutionStatus Status, string? Reason = null);
