using Adapters.Execution;
using Microsoft.AspNetCore.Http;
using System.Text;

namespace Adapters.Http;

/// <summary>Mount behind node authentication on a dedicated, trusted control network.</summary>
public sealed class RegistryBridge(IJournalStore storage)
{
    public async Task Handle(HttpContext context)
    {
        if (!storage.Durable || context.User.Identity?.IsAuthenticated != true || !context.User.IsInRole("node"))
        {
            context.Response.StatusCode = 403;
            return;
        }
        using var reader = new StreamReader(context.Request.Body, Encoding.UTF8);
        var call = Wire.Read<RegistryCall>(await reader.ReadToEndAsync(context.RequestAborted));
        var response = storage.Transact<RegistryRead?>(call.Address, current =>
        {
            var revision = current == null ? "empty" : Wire.Hash(current);
            if (call.Proposed is not Journal next) return (new(revision, current), null);
            if (call.Expected != revision || next.Address != call.Address) return (null, null);
            if (current != null && (next.Package != current.Package || next.Version < current.Version ||
                next.Entries.Count < current.Entries.Count || next.Owner != current.Owner && !ValidMove(current, next)))
                return (null, null);
            return (new(Wire.Hash(next), null), next);
        });
        if (response == null) context.Response.StatusCode = 409;
        else await context.Response.WriteAsync(Wire.Write(response));
    }

    private static bool ValidMove(Journal current, Journal next) => current.Preparing is Move move &&
        next.Owner == new Owner(move.Target, checked(current.Owner.Generation + 1)) && next.Preparing == null &&
        next.Decisions.GetValueOrDefault(move.Id) == move && current.State == next.State && current.Version == next.Version;
}
