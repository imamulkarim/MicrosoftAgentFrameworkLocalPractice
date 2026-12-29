using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using System.Text.Json;

namespace ConsoleApp1;

internal sealed class ObservableFileHistoryProvider : ChatHistoryProvider
{
    private readonly string _folderPath;
    private readonly ProviderSessionState<FileState> _sessionState;
    private IReadOnlyList<string>? _stateKeys;

    public ObservableFileHistoryProvider(string folderPath)
    {
        _folderPath = folderPath;
        Directory.CreateDirectory(_folderPath);

        _sessionState = new ProviderSessionState<FileState>(
            _ => new FileState(Guid.NewGuid().ToString("N")),
            GetType().Name);
    }

    public ObservableFileHistoryProvider(string folderPath, Func<AgentSession?, FileState>? init = null)
    {
        _folderPath = folderPath;
        Directory.CreateDirectory(_folderPath);
        _sessionState = new ProviderSessionState<FileState>(init ?? (_ => new FileState(Guid.NewGuid().ToString("N"))), GetType().Name);
    }

    public override IReadOnlyList<string> StateKeys => _stateKeys ??= [_sessionState.StateKey];

    private string GetFilePath(AgentSession? session)
    {
        var state = _sessionState.GetOrInitializeState(session);
        return Path.Combine(_folderPath, $"{state.SessionId}.json");
    }

    // Hook 1: Automatically called by AIAgent BEFORE sending the request to the model
    protected override async ValueTask<IEnumerable<ChatMessage>> ProvideChatHistoryAsync(
        InvokingContext context,
        CancellationToken cancellationToken = default)
    {
        var path = GetFilePath(context.Session);
        if (!File.Exists(path))
        {
            Console.WriteLine("[Hook: ProvideChatHistoryAsync] No previous history file found.");
            return [];
        }

        var json = await File.ReadAllTextAsync(path, cancellationToken);
        var history = JsonSerializer.Deserialize<List<ChatMessage>>(json, AIJsonUtilities.DefaultOptions) ?? [];

        Console.WriteLine($"[Hook: ProvideChatHistoryAsync] Loaded {history.Count} past messages from disk.");
        return history;
    }

    // Hook 2: Automatically called by AIAgent AFTER receiving the response from the model
    protected override async ValueTask StoreChatHistoryAsync(
        InvokedContext context,
        CancellationToken cancellationToken = default)
    {
        var path = GetFilePath(context.Session);

        var existing = File.Exists(path)
            ? JsonSerializer.Deserialize<List<ChatMessage>>(
                await File.ReadAllTextAsync(path, cancellationToken),
                AIJsonUtilities.DefaultOptions) ?? []
            : [];

        var newMessages = context.RequestMessages.Concat(context.ResponseMessages ?? []).ToList();
        existing.AddRange(newMessages);

        var json = JsonSerializer.Serialize(existing, AIJsonUtilities.DefaultOptions);
        await File.WriteAllTextAsync(path, json, cancellationToken);

        Console.WriteLine($"[Hook: StoreChatHistoryAsync] Saved {newMessages.Count} new messages (Total: {existing.Count}) to {path}");
    }

    public sealed class FileState(string sessionId)
    {
        public string SessionId { get; } = sessionId;
    }
}
