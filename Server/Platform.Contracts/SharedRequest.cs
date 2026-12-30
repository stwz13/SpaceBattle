namespace Platform.Contracts;

public sealed record SharedRequest(string Target, string Operation, Request? Request = null,
    string? Path = null, string? Destination = null, Guid? Id = null, bool Hosted = false, string Transport = "");
