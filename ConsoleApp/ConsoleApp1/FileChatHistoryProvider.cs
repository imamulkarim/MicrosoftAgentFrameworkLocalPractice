using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using System.Text.Json;
using static ConsoleApp1.FileChatHistoryProvider;


namespace ConsoleApp1
{
    public sealed class FileChatHistoryProvider : ChatHistoryProvider
    {
        private readonly ProviderSessionState<StoreState> _tracker;
        private readonly string _dir;

        public override IReadOnlyList<string> StateKeys => [_tracker.StateKey];

        public FileChatHistoryProvider(string dir, Func<AgentSession?, StoreState>? init = null)
        {
            _dir = dir;
            Directory.CreateDirectory(_dir);
            _tracker = new ProviderSessionState<StoreState>(
                init ?? (_ => new StoreState(Guid.NewGuid().ToString("N"))),
                GetType().Name);
        }

        private string GetHistoryFilePath(AgentSession? session)
        {
            // Calling GetOrInitializeState populates session.StateBag with StoreState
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
}
