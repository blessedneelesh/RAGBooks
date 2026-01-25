using Chapter7.ChatWithRetrieval.Models;
using Chapter7.ChatWithRetrieval.Services;
using Microsoft.SemanticKernel;
using Qdrant.Client;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(options =>
{
    options.AddPolicy("CorsPolicy", builder =>
            builder.AllowAnyOrigin().
            WithExposedHeaders("X-Pagination").
            AllowAnyMethod().
            AllowAnyHeader());
});


var kernelBuilder = builder.Services.AddKernel()
    .AddAzureOpenAIChatCompletion(
        deploymentName: builder.Configuration["LanguageModel:CompletionModel"]!,
        endpoint: builder.Configuration["LanguageModel:Endpoint"]!,
        apiKey: builder.Configuration["LanguageModel:ApiKey"]!
    )
    .AddAzureOpenAIEmbeddingGenerator(
        deploymentName: builder.Configuration["LanguageModel:EmbeddingModel"]!,
        endpoint: builder.Configuration["LanguageModel:Endpoint"]!,
        apiKey: builder.Configuration["LanguageModel:ApiKey"]!
    );

// Add Serilog configuration
Log.Logger = new LoggerConfiguration()
    .WriteTo.File("Logs/qa-bot-log.txt", rollingInterval: RollingInterval.Day)
    .CreateLogger();

// Add services to the container.
builder.Services.AddQdrantVectorStore("localhost", 6334, false);

builder.Services.AddSingleton<QuestionAnsweringBot>();
builder.Services.AddSingleton<ContentIndexer>();

builder.Services.AddSingleton<QuestionAnsweringBot>();
builder.Services.AddSingleton<ContentIndexer>();
// Configure QdrantClient
builder.Services.AddSingleton<QdrantClient>(sp =>
{
    // QdrantClient can be constructed directly with the URL string
    return new QdrantClient("localhost", 6334, false); // or your Qdrant URL
});


builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Host.UseSerilog();

var app = builder.Build();

var scope = app.Services.CreateScope();
var indexer = scope.ServiceProvider.GetRequiredService<ContentIndexer>();

await indexer.ProcessContentAsync();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseCors("CorsPolicy");

app.UseAuthorization();

app.MapControllers();

app.Run();
