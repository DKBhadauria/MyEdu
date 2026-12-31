using MistralCpu.Api.Services;
using MistralCpu.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddSingleton<PromptService>();
builder.Services.AddSingleton<LlmService>();

var app = builder.Build();

app.MapControllers();
app.Run();