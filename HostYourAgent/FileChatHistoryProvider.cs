using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using System.Text.Json;

namespace HostYourAgent;

// ============================================================================
// FileChatHistoryProvider with per-request conversationId binding
// ============================================================================
public sealed class FileChatHistoryProvider : ChatHistoryProvider
{
    private readonly ProviderSessionState<StoreState> _tracker;
    private readonly string _dir;
    private static readonly AsyncLocal<string?> CurrentConversationId = new();
    public override IReadOnlyList<string> StateKeys => [_tracker.StateKey];

    public FileChatHistoryProvider(string dir)
    {
        _dir = dir;
        Directory.CreateDirectory(_dir);
        //_tracker = new ProviderSessionState<StoreState>(
        //    _ => new StoreState(Guid.NewGuid().ToString("N")),
        //    GetType().Name);

        _tracker = new ProviderSessionState<StoreState>(
            _ => new StoreState(CurrentConversationId.Value ?? Guid.NewGuid().ToString("N")),
            GetType().Name);
    }

    // Explicitly sets the filename key in session.StateBag for this HTTP request
    public void BindConversationId(AgentSession session, string conversationId)
    {
        CurrentConversationId.Value = conversationId;
        // Triggers stateInitializer immediately so conversationId is locked into session.StateBag
        _ = _tracker.GetOrInitializeState(session);
    }

    private string GetHistoryFilePath(AgentSession? session)
    {
        var state = _tracker.GetOrInitializeState(session);
        return Path.Combine(_dir, $"{state.FileId}.json");
    }

    protected override async ValueTask<IEnumerable<ChatMessage>> ProvideChatHistoryAsync(
        InvokingContext context,
        CancellationToken cancellationToken = default)
    {
        string path = GetHistoryFilePath(context.Session);
        if (!File.Exists(path))
        {
            return [];
        }

        string json = await File.ReadAllTextAsync(path, cancellationToken);
        return JsonSerializer.Deserialize<List<ChatMessage>>(json, AIJsonUtilities.DefaultOptions) ?? [];
    }

    protected override async ValueTask StoreChatHistoryAsync(
        InvokedContext context,
        CancellationToken cancellationToken = default)
    {
        string path = GetHistoryFilePath(context.Session);
        List<ChatMessage> history = [];

        if (File.Exists(path))
        {
            string existingJson = await File.ReadAllTextAsync(path, cancellationToken);
            history = JsonSerializer.Deserialize<List<ChatMessage>>(existingJson, AIJsonUtilities.DefaultOptions) ?? [];
        }

        history.AddRange(context.RequestMessages);
        if (context.ResponseMessages is not null)
        {
            history.AddRange(context.ResponseMessages);
        }

        string updatedJson = JsonSerializer.Serialize(history, AIJsonUtilities.DefaultOptions);
        await File.WriteAllTextAsync(path, updatedJson, cancellationToken);
    }

    public sealed record StoreState(string FileId);
}