using KannadaTutor.Api.Services;
using KannadaTutor.Api.Services.Llm;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient();

builder.Services.AddTransient<GeminiProvider>();
builder.Services.AddTransient<GroqProvider>();
builder.Services.AddTransient<CohereProvider>();
builder.Services.AddTransient<HuggingFaceProvider>();

builder.Services.AddSingleton<LlmOrchestrator>(sp =>
{
    var providers = new List<ILlmProvider>
    {
        sp.GetRequiredService<GeminiProvider>(),
        sp.GetRequiredService<GroqProvider>(),
        sp.GetRequiredService<CohereProvider>(),
        sp.GetRequiredService<HuggingFaceProvider>()
    };
    return new LlmOrchestrator(providers,
        sp.GetRequiredService<Microsoft.Extensions.Caching.Memory.IMemoryCache>(),
        sp.GetRequiredService<ILogger<LlmOrchestrator>>());
});

builder.Services.AddTransient<TranslationService>();
builder.Services.AddTransient<TtsService>();
builder.Services.AddSingleton<PhrasesService>();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

var app = builder.Build();

app.UseCors();
app.MapControllers();

app.MapGet("/health", () => Results.Ok(new { status = "healthy", timestamp = DateTime.UtcNow }));

app.Run();
