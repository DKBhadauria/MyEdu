using LLama;
using LLama.Common;
using System.Text;

namespace MistralCpu.Api.Services;

public class LlmService
{
    //private readonly InteractiveExecutor _executor;
    private readonly StatelessExecutor _executor;

    public LlmService(ILogger<LlmService> logger)
    {
        var modelParams = new ModelParams(
            @"C:\\NOUS_DK\\POCs\\AI-POCs\\Mistral-v0.1\\Model\\mistral-7b-instruct-v0.1.Q4_K_M.gguf")
        {
            ContextSize = 512,
            GpuLayerCount = 0,   // ✅ CPU only
            UseMemoryLock = false,
            UseMemorymap = false,
            Threads =Convert.ToUInt32( Math.Max(1, Environment.ProcessorCount / 2))
        };

        //var weights = LLamaWeights.LoadFromFile(parameters);
        //var context = weights.CreateContext(parameters);


        // Load weights ONCE
        var weights = LLamaWeights.LoadFromFile(modelParams);    

        try
        {
            //_executor = new InteractiveExecutor(context);
            // Create executor correctly
            _executor = new StatelessExecutor(weights, modelParams, logger);
        }
        catch (Exception ex)
        {
            throw;
        }
    }

    public async Task<string> RunAsync(string prompt, int maxTokens)
    {
        var inferenceParams = new InferenceParams
        {
            MaxTokens = maxTokens,
            Temperature = 0.2f,
            TopP = 0.9f
        };

        var sb = new StringBuilder();

        await foreach (var token in _executor.InferAsync(prompt, inferenceParams))
        {
            sb.Append(token);
        }

        return sb.ToString();
    }
}
