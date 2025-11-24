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

        [HttpPost("chat")]
        public async Task<IActionResult> Chat([FromBody] ChatInputForm form)
        {
            var response = await _bot.GenerateResponse(form.Prompt);
            return Ok(response);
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
