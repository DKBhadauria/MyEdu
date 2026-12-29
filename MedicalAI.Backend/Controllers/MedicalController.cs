using Microsoft.AspNetCore.Mvc;
using MedicalAI.Backend.Services;
using MedicalAI.Backend.Models;
using MedicalAI.Backend.Contracts;

namespace MedicalAI.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class MedicalController : ControllerBase
{
    private readonly GeminiService _geminiService;
    private readonly AnalyticsService _analyticsService;

    public MedicalController(GeminiService geminiService, AnalyticsService analyticsService)
    {
        _geminiService = geminiService;
        _analyticsService = analyticsService;
    }

    [HttpGet("recommended-difficulty")]
    public async Task<IActionResult> GetRecommendedDifficulty()
    {
        var result = await _analyticsService.GetRecommendedDifficultyAsync();

        return Ok(result);
    }

    [HttpPost("generate-case")]
    public async Task<IActionResult> GenerateCase(
        [FromBody] GenerateCaseRequest request)
    {
        var medicalCase =
            await _geminiService.GenerateMedicalCaseAsync(request);

        return Ok(medicalCase);
    }

    [HttpPost("generate-questions")]
    public async Task<IActionResult> GenerateQuestions(
        [FromBody] QuestionRequest request)
    {
        var questions =
            await _geminiService.GenerateQuestionsAsync(
                request.MedicalCase);

        return  Ok(questions);
    }

    // [HttpPost("evaluate-session")]
    // public async Task<IActionResult> EvaluateSession(
    // [FromBody] EvaluateSessionRequest request)
    // {
    //    try
    //    {
    //        var client = _httpClientFactory.CreateClient();

    //        var response = await client.PostAsJsonAsync(
    //            "http://localhost:5678/webhook/evaluate-session",
    //            request);

    //        response.EnsureSuccessStatusCode();

    //        var result =
    //            await response.Content.ReadFromJsonAsync<EvaluationWorkflowResponse>();

    //        return Ok(result);
    //    }
    //    catch (Exception ex)
    //    {
    //        return StatusCode(500, ex.Message);
    //    }
    // }

    [HttpPost("evaluate")]
    public async Task<IActionResult> EvaluateAnswers([FromBody] EvaluationRequest request)
    {
        var evaluation =
            await _geminiService.EvaluateAnswersAsync(
                request.MedicalCase,
                request.Questions,
                request.UserAnswers);

        var response =
            new EvaluationResponse
            {
                Evaluation = evaluation
            };

        return Ok(response);
    }
    
    [HttpPost("tutor-guidance")]
    public async Task<IActionResult> GenerateTutorGuidance([FromBody] TutorRequest request)
    {
        var guidance =
            await _geminiService.GenerateTutorGuidanceAsync(
                request.MedicalCase,
                request.Questions,
                request.UserAnswers,
                request.Evaluation,
                request.SemanticMemory);

        var response =
            new TutorResponse
            {
                TutorGuidance = guidance
            };

        return Ok(response);
    } 
    
    [HttpPost("supervisor-review")]
    public async Task<IActionResult> GenerateSupervisorReview(
        [FromBody] SupervisorRequest request)
    {
        var review =
            await _geminiService.GenerateSupervisorReviewAsync(
                request.MedicalCase,
                request.Questions,
                request.Evaluation,
                request.TutorGuidance);

        var response =
            new SupervisorResponse
            {
                SupervisorReview = review
            };

        return Ok(response);
    }

    // [HttpGet("training-session")]
    // public async Task<IActionResult> GenerateTrainingSession()
    // {
    //     var medicalCase =
    //         await _geminiService.GenerateMedicalCaseAsync();

    //     var questions =
    //         await _geminiService.GenerateQuestionsAsync(
    //             medicalCase);

    //     var response =
    //         new MedicalTrainingResponse
    //         {
    //             MedicalCase = medicalCase,
    //             Questions = questions
    //         };

    //     return Ok(response);
    // }

    // [HttpGet("generate-case")]
    // public async Task<IActionResult> GenerateCase()
    // {
    //     var result =
    //         await _geminiService.GenerateMedicalCaseAsync();

    //     return Ok(result);
    // }
}