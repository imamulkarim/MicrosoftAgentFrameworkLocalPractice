using Microsoft.Extensions.AI;
using SmartComponents.LocalEmbeddings;

namespace HostYourAgent;

public sealed class LocalOnnxEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
{
    private readonly LocalEmbedder _embedder = new();

    public EmbeddingGeneratorMetadata Metadata { get; } =
        new("SmartComponents.LocalEmbeddings", defaultModelId: "bge-micro-v2", defaultModelDimensions: 384);

    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values,
        EmbeddingGenerationOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var results = new GeneratedEmbeddings<Embedding<float>>();

        foreach (string text in values)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // Compute 384-float embedding locally on CPU via ONNX
            EmbeddingF32 localVec = _embedder.Embed(text);
            results.Add(new Embedding<float>(localVec.Values.ToArray()));
        }

        return Task.FromResult(results);
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() => _embedder.Dispose();
}
