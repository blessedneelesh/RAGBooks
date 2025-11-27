using Chapter7.ChatWithRetrieval.Models;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.VectorData;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.AzureOpenAI;
using Microsoft.SemanticKernel.Data;
using Microsoft.SemanticKernel.Embeddings;
using System.Collections.Concurrent;
using System.Text;

namespace Chapter7.ChatWithRetrieval.Services;

public class QuestionAnsweringBot(
    Kernel kernel, VectorStore vectorStore,
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
    IChatCompletionService chatCompletions,
    ILogger<QuestionAnsweringBot> logger)
{
    private static readonly ConcurrentDictionary<string, ChatHistory> _chatHistories = new();

    // Add a sessionId parameter to the GenerateResponse method to fix CS0103
    public async IAsyncEnumerable<string> GenerateResponse(string prompt, string sessionId)
    {
        logger.LogInformation("SessionId: {SessionId}, Question: {Question}", sessionId, prompt);

        var citationsFilter = new CitationCapturingFilter();
            var textCollection = vectorStore.GetCollection<ulong, TextUnit>("Deep-work1");


            var textSearch = new VectorStoreTextSearch<TextUnit>(
                textCollection,
                embeddingGenerator,
                new CitationsTextUnitStringMapper(),
                //new TextUnitStringMapper(),
                new TextUnitTextSearchResultMapper());

            //kernel.Plugins.AddFromObject(textSearch.CreateWithSearch("SearchPlugin"));
            //kernel.Plugins.Add(textSearch.CreateWithSearch("SearchPlugin"));
            if (!kernel.Plugins.Contains("SearchPlugin"))
            {
                kernel.Plugins.Add(textSearch.CreateWithSearch("SearchPlugin"));
            }

            kernel.FunctionInvocationFilters.Add(citationsFilter);

            //var chatHistory = new ChatHistory();
            var chatHistory = _chatHistories.GetOrAdd(sessionId, _ =>
            {
                var history = new ChatHistory();
                history.AddSystemMessage("You're a friendly assistant. Your name is Ricardo. Answer only from the provided context," +
                    "unless explicitly specified and don't make up your answer. Add citations to the relevant chunk IDs.");
                return history;
            });

            chatHistory.AddUserMessage(prompt);

            var executionSettings = new AzureOpenAIPromptExecutionSettings
            {
                Temperature = 0.6,
                FrequencyPenalty = 0.0,
                PresencePenalty = 0.0,
                MaxTokens = 2000,
                FunctionChoiceBehavior = FunctionChoiceBehavior.Auto()
            };

        var responseStream = chatCompletions.GetStreamingChatMessageContentsAsync(
        chatHistory, executionSettings, kernel);

        var buffer = new StringBuilder();
        const int CHUNK_SIZE = 40; // adjust as needed
        string content = "";
        await foreach (var token in responseStream)
        {
            if (!string.IsNullOrEmpty(token.Content))
            {
                buffer.Append(token.Content);
                content += token.Content;

                // If buffer reached threshold → send one chunk
                if (buffer.Length >= CHUNK_SIZE)
                {
                    var chunk = buffer.ToString();
                    buffer.Clear();

                    // return JSON serialized chunk to handle special characters
                    yield return $"data: {{\"content\": {System.Text.Json.JsonSerializer.Serialize(chunk)}}}\n\n";
                }
            }
        }

        // Flush leftover content
        if (buffer.Length > 0)
        {
            // return JSON serialized buffer to handle special characters
            yield return $"data: {{\"content\": {System.Text.Json.JsonSerializer.Serialize(buffer)}}}\n\n";
        }
        // Add assistant response to history
        chatHistory.AddAssistantMessage(content);

            // Truncate: keep system message + last 6 user/assistant messages (exclude tool/function messages)
            var systemMsg = chatHistory[0];
            var lastMessages = chatHistory
                .Skip(1)
                .Where(m =>
                {
                    return m.Role == AuthorRole.User ||
                            m.Role != null && m.Role.ToString() == "assistant" ||
                            m.Role == AuthorRole.System;
                })
                .TakeLast(5) // 5 + 1 system = 6
                .ToList();
            chatHistory.Clear();
            chatHistory.Add(systemMsg);
            foreach (var msg in lastMessages)
                chatHistory.Add(msg);
    }
}