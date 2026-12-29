using MedicalAI.Backend.Configurations;
using MedicalAI.Backend.Services;
using Microsoft.EntityFrameworkCore;
using MedicalAI.Backend.Data;

var builder = WebApplication.CreateBuilder(args);

// Add services
builder.Services.AddControllers();

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen();

// Configure Gemini settings
builder.Services.Configure<GeminiSettings>(
    builder.Configuration.GetSection("GeminiSettings"));
builder.Services.AddSingleton<PromptService>();
// Register HttpClient
builder.Services.AddHttpClient<GeminiService>();
builder.Services.AddScoped<AnalyticsService>();
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite("Data Source=MedicalAI.SqLiteDB.db"));
var app = builder.Build();

// Enable Swagger ALWAYS
app.UseSwagger();

app.UseSwaggerUI();

app.UseAuthorization();

app.MapControllers();

app.Run();