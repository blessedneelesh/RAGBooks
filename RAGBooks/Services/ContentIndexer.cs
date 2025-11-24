using System.Diagnostics.SymbolStore;
using Chapter7.ChatWithRetrieval.Models;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.VectorData;
using Microsoft.SemanticKernel.Embeddings;
using Microsoft.SemanticKernel.Text;
using OpenAI.Chat;

namespace Chapter7.ChatWithRetrieval.Services;

public class ContentIndexer(
    VectorStore vectorStore,
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
    ILogger<ContentIndexer> logger)
{
    public async Task ProcessContentAsync()
    {
        logger.LogInformation("Processing content");

        ulong currentIdentifier = 1L;
        var files = Directory.GetFiles("Content", "Cal-Newport-DeepWork.md",
            SearchOption.AllDirectories);
        var textUnits = new List<TextUnit>();

        var collection = vectorStore.GetCollection<ulong, TextUnit>("Deep-work1");

        await collection.EnsureCollectionExistsAsync();

        foreach (var file in files)
        {
            logger.LogInformation("Processing {OriginalFileName}", file);

            var lines = await File.ReadAllLinesAsync(file);

#pragma warning disable SKEXP0050 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
            var chunks = TextChunker.SplitMarkdownParagraphs(
                lines, maxTokensPerParagraph: 1000);
#pragma warning restore SKEXP0050 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.

            logger.LogInformation("Found {Count} chunks", chunks.Count);

            foreach (var chunk in chunks)
            {
                bool success = false;
                while (!success)
                {
                    try
                    {
                        var embedding = await embeddingGenerator.GenerateAsync(chunk);

                        var textUnit = new TextUnit
                        {
                            Content = chunk,
                            Embedding = embedding.Vector,
                            OriginalFileName = file,
                            Id = currentIdentifier++
                        };

                        await collection.UpsertAsync(textUnit);
                        success = true;
                    }
                    catch (Exception ex) when (ex.Message.Contains("rate limit"))
                    {
                        await Task.Delay(18000); // Wait 18 seconds before retrying
                    }


                    logger.LogInformation(
                        "Processed {OriginalFileName} with {ChunkCount} chunks",
                        file, chunks.Count);
                }
            }
        }
    }
}