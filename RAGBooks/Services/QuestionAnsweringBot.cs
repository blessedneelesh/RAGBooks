using Chapter7.ChatWithRetrieval.Models;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.VectorData;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.AzureOpenAI;
using Microsoft.SemanticKernel.Data;
using Microsoft.SemanticKernel.Embeddings;
using System.Collections.Concurrent;

namespace Chapter7.ChatWithRetrieval.Services;

public class QuestionAnsweringBot(
    Kernel kernel, VectorStore vectorStore,
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
    IChatCompletionService chatCompletions)
{
    private static readonly ConcurrentDictionary<string, ChatHistory> _chatHistories = new();

    // Add a sessionId parameter to the GenerateResponse method to fix CS0103
    public async IAsyncEnumerable<string> GenerateResponse(string prompt, string sessionId)
    {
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
                history.AddSystemMessage("  \"You're a friendly assistant. Your name is Ricardo. Answer only from the provided context," +
                    "unless explicitly specified. Add citations to the relevant chunk IDs.");
                return history;
            });

            chatHistory.AddUserMessage(prompt);

            var executionSettings = new AzureOpenAIPromptExecutionSettings
            {
                Temperature = 0.6,
                FrequencyPenalty = 0.0,
                PresencePenalty = 0.0,
                MaxTokens = 2500,
                FunctionChoiceBehavior = FunctionChoiceBehavior.Auto()
            };

            var responseStream = chatCompletions.GetStreamingChatMessageContentsAsync(
                chatHistory, executionSettings, kernel);

            string content = "";

            await foreach (var token in responseStream)
            {
                content += token.Content;
                yield return token.Content!; // Stream each token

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