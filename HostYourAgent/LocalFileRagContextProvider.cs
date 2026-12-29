using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace HostYourAgent;

// ============================================================================
// Custom RAG AIContextProvider using AdvancedServiceMemoryProvider's Core Pattern
// ============================================================================
public sealed class LocalFileRagContextProvider : AIContextProvider
{
    private readonly string _knowledgeFolder;

    public LocalFileRagContextProvider(string knowledgeFolder) : base(null, null)
    {
        _knowledgeFolder = knowledgeFolder;
        Directory.CreateDirectory(_knowledgeFolder);
    }

    protected override async ValueTask<AIContext> InvokingCoreAsync(
        InvokingContext context,
        CancellationToken cancellationToken = default)
    {
        // 1. Filter strictly to External user input (just like AdvancedServiceMemoryProvider)
        var userQuery = string.Join(" ",
            context.AIContext.Messages?
                .Where(m => m.GetAgentRequestMessageSourceType() == AgentRequestMessageSourceType.External)
                .Select(m => m.Text) ?? []);

        if (string.IsNullOrWhiteSpace(userQuery))
        {
            return context.AIContext;
        }

        // 2. Search local .md and .txt files for matching keywords
        var keywords = userQuery
            .Split([' ', '?', '.', ',', '!', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length > 3)
            .Select(w => w.ToLowerInvariant())
            .Distinct()
            .ToArray();

        var matchedChunks = new List<string>();
        foreach (string file in Directory.EnumerateFiles(_knowledgeFolder, "*.*")
                     .Where(f => f.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ||
                                 f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)))
        {
            string content = await File.ReadAllTextAsync(file, cancellationToken);
            if (keywords.Any(k => content.Contains(k, StringComparison.OrdinalIgnoreCase)))
            {
                matchedChunks.Add($"[Source: {Path.GetFileName(file)}]\n{content}");
            }
        }

        if (matchedChunks.Count == 0)
        {
            return context.AIContext;
        }

        // 3. Stamp injected RAG message with AIContextProvider source metadata
        var ragMessage = new ChatMessage(
                ChatRole.User,
                "Relevant knowledge base documents:\n\n" + string.Join("\n\n---\n\n", matchedChunks))
            .WithAgentRequestMessageSource(AgentRequestMessageSourceType.AIContextProvider, GetType().FullName!);

        // 4. Merge into existing AIContext without overwriting existing messages/tools
        return new AIContext
        {
            Instructions = context.AIContext.Instructions,
            Messages = (context.AIContext.Messages ?? []).Concat([ragMessage]),
            Tools = context.AIContext.Tools
        };
    }
}
