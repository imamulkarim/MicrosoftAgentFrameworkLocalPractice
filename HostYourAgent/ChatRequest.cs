namespace HostYourAgent;

public sealed record ChatRequest(string Prompt, string? SessionId = null,
    string? Model = null);
