using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using MedicalAI.Backend.Configurations;
using Newtonsoft.Json;
using MedicalAI.Backend.Models;
using Polly;
using System.Net;
using MedicalAI.Backend.Contracts;

namespace MedicalAI.Backend.Services;

public class GeminiService
{
    private readonly HttpClient _httpClient;
    private readonly GeminiSettings _settings;
    private readonly PromptService _promptService;
   private readonly ILogger<GeminiService> _logger;
    public GeminiService(
        HttpClient httpClient,PromptService promptService,
        IOptions<GeminiSettings> options, ILogger<GeminiService> logger)
    {
        _httpClient = httpClient;
        _settings = options.Value;
        _promptService = promptService;
        _logger = logger;
    }

    public async Task<string> GenerateMedicalCaseAsync(GenerateCaseRequest request)
    {
        var url =
            $"{_settings.BaseUrl}/models/{_settings.Model}:generateContent?key={_settings.ApiKey}";

        var adaptiveContext = $@"

            Adaptive Learning Context

            Recommended Difficulty:
            {request.Difficulty}

            Previous Clinical Weaknesses & Learning History:
            {request.SemanticMemory}

            IMPORTANT:
            Generate a NEW medical case that targets
            the learner's previous mistakes and weaknesses.

            Avoid repeating identical diseases.
            Increase reasoning complexity progressively.
            ";

        var requestBody = new
        {
            contents = new[]
            {
                new
                {
                    parts = new[]
                    {
                        new
                        {
                            text = _promptService.GetPrompt("medical-case-prompt.txt")
                            + "\n\n" + adaptiveContext                                                                               
                        }
                    }
                }
            }
        };
        
        for (int attempt = 1; attempt <= _settings.RetryCount; attempt++)
        {
            try
            {
                 _logger.LogInformation(
                    "Calling Gemini API - Attempt {Attempt}",
                    attempt);

                var response = await _httpClient.PostAsync(url, 
                    new StringContent(JsonConvert.SerializeObject(requestBody), Encoding.UTF8, "application/json"));

                var responseContent = await response.Content.ReadAsStringAsync();

                _logger.LogInformation(
                    "Gemini Response: {Response}",
                    responseContent);

                if (response.IsSuccessStatusCode)
                {                 
                    using var document = JsonDocument.Parse(responseContent);
                    var root = document.RootElement;
                    // Check if Gemini returned error
                    if (root.TryGetProperty("error", out var error))
                    {
                        return $"Gemini API Error: {error}";
                    }
                    // Check candidates exists
                    if (!root.TryGetProperty("candidates", out var candidates))
                    {
                        return "Gemini API Error: No candidates returned.";
                    }

                    var result = candidates[0]
                                .GetProperty("content")
                                .GetProperty("parts")[0]
                                .GetProperty("text")
                                .GetString();

                    return result ?? "No response generated.";
                }
                  _logger.LogWarning(
                    "Gemini API failed. Attempt {Attempt}. Response: {Response}",
                    attempt,
                    responseContent);

                if (attempt < _settings.RetryCount)
                {
                    await Task.Delay(
                        TimeSpan.FromSeconds(
                            _settings.RetryDelaySeconds));
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Attempt {Attempt}: Exception while calling Gemini API", attempt);
                 if (attempt < _settings.RetryCount)
                {
                    await Task.Delay(
                        TimeSpan.FromSeconds(
                            _settings.RetryDelaySeconds));
                }
            }   
        }
    return "AI service temporarily unavailable after retries.";
    }

    public async Task<QuestionGenerationResult> GenerateQuestionsAsync(
    string medicalCase)
    {
        var prompt =
            $"{_promptService.GetPrompt("question-generation-prompt.txt")}\n\nMedical Case:\n{medicalCase}";

        var url =
            $"{_settings.BaseUrl}/models/{_settings.Model}:generateContent?key={_settings.ApiKey}";

        var requestBody = new
        {
            contents = new[]
            {
                new
                {
                    parts = new[]
                    {
                        new
                        {
                            text = prompt
                        }
                    }
                }
            }
        };

        var retryPolicy = Policy
            .Handle<HttpRequestException>()
            .OrResult<HttpResponseMessage>(r =>
                r.StatusCode == HttpStatusCode.ServiceUnavailable)
            .WaitAndRetryAsync(
                3,
                retryAttempt => TimeSpan.FromSeconds(retryAttempt * 2)
            );

        var response = await retryPolicy.ExecuteAsync(() =>
        _httpClient.PostAsync(
            url,
            new StringContent(
                JsonConvert.SerializeObject(requestBody),
                Encoding.UTF8,
                "application/json")));
    
        var responseContent =
            await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            return new QuestionGenerationResult
            {
                Success = false,
                ErrorMessage = $"Question Generation Error: {responseContent}"
            };
        }

        using var document =
            JsonDocument.Parse(responseContent);

        var root = document.RootElement;

            // Check if Gemini returned error
            if (root.TryGetProperty("error", out var error))
            {
                 return new QuestionGenerationResult
                    {
                        Success = false,
                        ErrorMessage = $"Gemini API Error: {error}"
                    };
            }

            // Check candidates exists
            if (!root.TryGetProperty("candidates", out var candidates))
            {
                 return new QuestionGenerationResult
                    {
                        Success = false,
                        ErrorMessage = $"Gemini API Error: No candidates returned"
                    };
            }

            var result = candidates[0]
                .GetProperty("content")
                .GetProperty("parts")[0]
                .GetProperty("text")
                .GetString();

        result = result!
            .Replace("```json", "")
            .Replace("```", "")
            .Trim();

        if (string.IsNullOrWhiteSpace(result))
        {
            return new QuestionGenerationResult();
        }

        var parsed =
            JsonConvert.DeserializeObject<QuestionGenerationResult>(result);

        if (parsed == null)
        {
            return new QuestionGenerationResult
            {
                Success = false,
                ErrorMessage = "Failed to parse Gemini response."
            };
        }

        parsed.Success = true;

        return parsed;
    }

public async Task<string> EvaluateAnswersAsync(
    string medicalCase,
    List<string> questions,
    List<string> userAnswers)
    {       
        var formattedQuestions =
            string.Join("\n", 
            questions.Select((q, i) =>
            $"Question {i + 1}: {q}"));

        var formattedAnswers = 
            string.Join( "\n\n",
            userAnswers.Select((answer, index) =>
                $"Answer {index + 1}:\n{answer}")
            );

     var prompt = $@"
        {_promptService.GetPrompt("evaluation-prompt.txt")}        
        Medical Case:
        {medicalCase}

        Questions:
        {formattedQuestions}

        User Answers:
        {formattedAnswers}
        ";

    var url =
        $"{_settings.BaseUrl}/models/{_settings.Model}:generateContent?key={_settings.ApiKey}";

    var requestBody = new
    {
        contents = new[]
        {
            new
            {
                parts = new[]
                {
                    new
                    {
                        text = prompt
                    }
                }
            }
        }
    };

    var retryPolicy = Policy
        .Handle<HttpRequestException>()
        .OrResult<HttpResponseMessage>(r =>
            r.StatusCode == HttpStatusCode.ServiceUnavailable)
        .WaitAndRetryAsync(
            3,
            retryAttempt => TimeSpan.FromSeconds(retryAttempt * 2)
        );
    
    var response = await retryPolicy.ExecuteAsync(() =>
    _httpClient.PostAsync(
        url,
        new StringContent(
            JsonConvert.SerializeObject(requestBody),
            Encoding.UTF8,
            "application/json")));

    var responseContent =
        await response.Content.ReadAsStringAsync();

    if (!response.IsSuccessStatusCode)
    {
        return $"Evaluation Error: {responseContent}";
    }

    using var document =
        JsonDocument.Parse(responseContent);

    var root = document.RootElement;

    // Check if Gemini returned error
    if (root.TryGetProperty("error", out var error))
    {
        return $"Gemini API Error: {error}";
    }

    // Check candidates exists
    if (!root.TryGetProperty("candidates", out var candidates))
    {
        return "Gemini API Error: No candidates returned.";
    }

    var result = candidates[0]
        .GetProperty("content")
        .GetProperty("parts")[0]
        .GetProperty("text")
        .GetString();

    return result ?? "No evaluation generated.";
    }

    public async Task<string> GenerateTutorGuidanceAsync(
    string medicalCase,
    string questions,
    string userAnswers,
    string evaluation,
    string semanticMemory)
    {
        var prompt = $@"
            {_promptService.GetPrompt("tutor-guidance-prompt.txt")}
    
            Medical Case:
            {medicalCase}
    
            Questions:
            {questions}
    
            User Answers:
            {userAnswers}
    
            Evaluation:
            {evaluation}
    
            Previous Similar Weaknesses:
            {semanticMemory}
            ";
    
        var url =
            $"{_settings.BaseUrl}/models/{_settings.Model}:generateContent?key={_settings.ApiKey}";
    
        var requestBody = new
        {
            contents = new[]
            {
                new
                {
                    parts = new[]
                    {
                        new
                        {
                            text = prompt
                        }
                    }
                }
            }
        };
    
     var retryPolicy = Policy
        .Handle<HttpRequestException>()
        .OrResult<HttpResponseMessage>(r =>
            r.StatusCode == HttpStatusCode.ServiceUnavailable)
        .WaitAndRetryAsync(
            3,
            retryAttempt => TimeSpan.FromSeconds(retryAttempt * 2)
        );
    
    var response = await retryPolicy.ExecuteAsync(() =>
    _httpClient.PostAsync(
        url,
        new StringContent(
            JsonConvert.SerializeObject(requestBody),
            Encoding.UTF8,
            "application/json")));

        var responseContent =
            await response.Content.ReadAsStringAsync();
    
        if (!response.IsSuccessStatusCode)
        {
            return $"Tutor Guidance Error: {responseContent}";
        }
    
        using var document =
            JsonDocument.Parse(responseContent);
    
      var root = document.RootElement;

        // Check if Gemini returned error
        if (root.TryGetProperty("error", out var error))
        {
            return $"Gemini API Error: {error}";
        }

        // Check candidates exists
        if (!root.TryGetProperty("candidates", out var candidates))
        {
            return "Gemini API Error: No candidates returned.";
        }

        var result = candidates[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString();
            
        return result ?? "No tutor guidance generated.";
    }

    public async Task<SupervisorReviewResponse> GenerateSupervisorReviewAsync(
    string medicalCase,
    string questions,
    string evaluation,
    string tutorGuidance)
    {
        var prompt = $@"
    {_promptService.GetPrompt("supervisor-review-prompt.txt")}

    Medical Case:
    {medicalCase}

    Questions:
    {questions}

    Evaluation:
    {evaluation}

    Tutor Guidance:
    {tutorGuidance}
    ";

        var url =
            $"{_settings.BaseUrl}/models/{_settings.Model}:generateContent?key={_settings.ApiKey}";

        var requestBody = new
        {
            contents = new[]
            {
                new
                {
                    parts = new[]
                    {
                        new
                        {
                            text = prompt
                        }
                    }
                }
            }
        };

     var retryPolicy = Policy
        .Handle<HttpRequestException>()
        .OrResult<HttpResponseMessage>(r =>
            r.StatusCode == HttpStatusCode.ServiceUnavailable)
        .WaitAndRetryAsync(
            3,
            retryAttempt => TimeSpan.FromSeconds(retryAttempt * 2)
        );
    
    var response = await retryPolicy.ExecuteAsync(() =>
        _httpClient.PostAsync(
        url,
        new StringContent(
            JsonConvert.SerializeObject(requestBody),
            Encoding.UTF8,
            "application/json")));

        var responseContent =
            await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            return new SupervisorReviewResponse();
        }

        using var document =
            JsonDocument.Parse(responseContent);
        var root = document.RootElement;

            // Check if Gemini returned error
        if (root.TryGetProperty("error", out var error))
        {
            return new SupervisorReviewResponse()
            {
                SupervisorReview = $"Gemini API Error: {error}"
            };
        }

        // Check candidates exists
        if (!root.TryGetProperty("candidates", out var candidates))
        {
            return new SupervisorReviewResponse()
            {
                SupervisorReview = "Gemini API Error: No candidates returned."
            };
        }

        var result = candidates[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString();

       if (string.IsNullOrWhiteSpace(result))
        {
            return new SupervisorReviewResponse()
            {
                SupervisorReview = "No supervisor review generated."
            };
        }

        try
        {
            var parsedResult =
                JsonConvert.DeserializeObject<SupervisorReviewResponse>(result);

            return parsedResult ?? new SupervisorReviewResponse()
            {
                SupervisorReview = "Failed to parse supervisor response."
            };
        }
        catch (Exception ex)
        {
            return new SupervisorReviewResponse()
            {
                Score = 0,
                Weakness = "Parsing Error",
                Specialty = "Unknown",
                Difficulty = "Unknown",
                ImprovementArea = "Supervisor response parsing failed",
                RecommendedNextCase = "Retry similar case",
                SupervisorReview = $"Parsing Exception: {ex.Message}"
            };
        }
    }

}
