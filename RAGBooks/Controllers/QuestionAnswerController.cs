using Chapter7.ChatWithRetrieval.Models;
using Chapter7.ChatWithRetrieval.Services;
using Microsoft.AspNetCore.Mvc;
using Qdrant.Client;

namespace RAGBooks.Controllers
{
    [ApiController]
    [Route("api")]
    public class QuestionAnswerController : Controller
    {
        private readonly QuestionAnsweringBot _bot;
        private readonly QdrantClient _qdrant;

        public QuestionAnswerController(QuestionAnsweringBot bot, QdrantClient qdrant)
        {
            _bot = bot;
            _qdrant = qdrant;
        }

        [HttpPost("chat/stream")]
        public async Task Chat([FromBody] ChatInputForm form, [FromHeader(Name ="session-id")] string sessionId)
        {
            //var response = await _bot.GenerateResponse(form.Prompt, sessionId);
            //return Ok(response);
            if (form == null || string.IsNullOrWhiteSpace(form.Prompt))
            {
                Response.StatusCode = 400;
                await Response.WriteAsync("Prompt cannot be empty.");
                return;
            }
            Response.ContentType = "text/plain"; // Or "text/event-stream" for SSE
            await foreach (var token in _bot.GenerateResponse(form.Prompt, sessionId))
            {
                if (string.IsNullOrEmpty(token))
                    continue; // skip null tokens
                var buffer = System.Text.Encoding.UTF8.GetBytes(token);
                await Response.Body.WriteAsync(buffer, 0, buffer.Length);
                await Response.Body.FlushAsync();
            }

            // Optionally, stream top questions after chat
            await foreach (var question in _bot.GetTopQuestions(sessionId))
            {
                if (string.IsNullOrEmpty(question))
                    continue;
                var buffer = System.Text.Encoding.UTF8.GetBytes(question);
                await Response.Body.WriteAsync(buffer, 0, buffer.Length);
                await Response.Body.FlushAsync();
            }
        }


        [HttpGet("chunk/{id}")]
        public async Task<IActionResult> GetChunk(ulong id)
        {
            var pointId = new Qdrant.Client.Grpc.PointId { Num = id };
            var points = await _qdrant.RetrieveAsync("Deep-work1", pointId.Num);

            if (points == null || points.Count == 0)
                return NotFound("Chunk not found");

            var result = points[0];
            string text = result.Payload.TryGetValue("Content", out var value)
                ? value.StringValue
                : "[No text]";

            return Ok(new { Id = result.Id, Text = text });

        }
    }
    }
