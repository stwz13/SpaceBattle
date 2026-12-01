using System.Text.Json.Serialization;

namespace SpaceBattle.Lib;

[JsonConverter(typeof(JsonStringEnumConverter<OrderExecutionStatus>))]
public enum OrderExecutionStatus { Queued, Running, Executed, Rejected, Failed }
