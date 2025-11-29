using Azure;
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
    public async IAsyncEnumerable<string> GenerateResponse(string prompt, string sessionId, bool removeFromHistoryAfterResponse = false)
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
                history.AddSystemMessage("You are Ricardo, a helpful assistant. " +
                    "You must answer ONLY using the provided context from the vector store." +
                    "If the answer is not in the context, reply: 'I don't know based on the provided information.'" +
                    "Do NOT make up answers.Always cite the relevant chunk IDs. " +
                    "If you cannot answer from the context, do not attempt to answer.");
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
                    yield return $"data: {{\"content\": {System.Text.Json.JsonSerializer.Serialize(chunk.ToString())}}}\n\n";
                }
            }
        }

        // Flush leftover content
        if (buffer.Length > 0)
        {
            // return JSON serialized buffer to handle special characters
            yield return $"data: {{\"content\": {System.Text.Json.JsonSerializer.Serialize(buffer.ToString())}}}\n\n\n";
        }

        // Add assistant response to history only if it's not the fallback message
        if (content.Contains("Chunk ID", StringComparison.OrdinalIgnoreCase)) //IDs:
        {
            chatHistory.AddAssistantMessage(content);
        }
        else
        {
            // Truncate: keep system message + last 6 user/assistant messages (exclude tool/function messages)
            var systemMsg1 = chatHistory[0];
            var lastMessages1 = chatHistory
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
            chatHistory.Add(systemMsg1);
            foreach (var msg in lastMessages1)
                chatHistory.Add(msg);
            // Remove the last user prompt since the response is not relevant *** this removes below prompt as well as user input
            //prompt that don't have Chunk ID string.
            // (Assumes the last entry is the user prompt just added)
            if (chatHistory.Count > 0 && chatHistory.Last().Role == AuthorRole.User)
            {
                chatHistory.RemoveAt(chatHistory.Count - 1);
            }
        }
        //// Remove prompt and response if requested
        //if (removeFromHistoryAfterResponse && chatHistory.Count >= 2)
        //{
        //    chatHistory.RemoveAt(chatHistory.Count - 1); // Remove user i.e below prompt, assistant response is not added to history because
        //                                                 // it doesn't contain chunk references
        //}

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

    public IAsyncEnumerable<string> GetTopQuestions(string sessionId)
    {
        return GenerateResponse("You are Ricardo, a helpful assistant. " +
    "You must generate questions ONLY using the provided context from the vector store. " +
    "Do NOT make up questions or use outside knowledge. " +
    "If there is not enough information, do not generate a question. " +
    "Your response should always start with '\\n\\n\\n **Related**' followed by the top 5 concise questions (without answers) " +
    "that are directly supported by the retrieved content, each starting with  \\u2192, " +
    "If no questions can be generated from the context, reply with ' '", 
            sessionId,
             removeFromHistoryAfterResponse: true);
        // Collect the full response from the LLM
        //var sb = new StringBuilder();
        //await foreach (var chunk in GenerateResponse(
        //    "Your response should always start with '\\n\\n\\n **Related**' followed by"+
        //    "top 5 concise questions without answers related with generated content and vector store, starting with \\u2192, "
        //    , sessionId))
        //{
        //    sb.Append(chunk);
        //}

        //// Split the response into lines/questions
        //var lines = sb.ToString()
        //    .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        //// Format each line as a bullet point and yield
        //foreach (var line in lines)
        //{
        //    // Skip heading or empty lines if needed
        //    if (string.IsNullOrWhiteSpace(line) || line.StartsWith("**Related question", StringComparison.OrdinalIgnoreCase))
        //        continue;

        //    yield return $"{line.Trim()}\n";
        //}
    }
}