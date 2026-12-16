using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed record OrderFeedbackAccess(IOrderReceiptBook? Book);
