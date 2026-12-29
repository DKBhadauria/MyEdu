using Microsoft.Extensions.DependencyInjection;

namespace AiInterviewCoach.Application;

/// <summary>
/// Registers Application layer services into the DI container.
/// Called from the Web host's Program.cs.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        // Application services will be registered here as phases progress.
        // Phase 5+: Resume analysis use cases
        // Phase 6+: JD analysis use cases
        // Phase 7+: Question engine use cases
        // Phase 8+: Agent orchestration use cases
        services.AddScoped<AiInterviewCoach.Application.Features.Auth.Commands.Login.LoginCommandHandler>();
        services.AddScoped<AiInterviewCoach.Application.Features.Candidates.Queries.GetCandidateProfile.GetCandidateProfileQueryHandler>();
        services.AddScoped<AiInterviewCoach.Application.Features.Candidates.Commands.UpdateCandidateProfile.UpdateCandidateProfileCommandHandler>();
        services.AddScoped<AiInterviewCoach.Application.Features.Candidates.Commands.UploadAndAnalyzeResume.UploadAndAnalyzeResumeCommandHandler>();
        services.AddScoped<AiInterviewCoach.Application.Features.Candidates.Queries.GetCandidateResume.GetCandidateResumeQueryHandler>();
        services.AddScoped<AiInterviewCoach.Application.Features.Candidates.Commands.CreateJobDescription.CreateJobDescriptionCommandHandler>();
        services.AddScoped<AiInterviewCoach.Application.Features.Candidates.Queries.GetJobDescriptions.GetJobDescriptionsQueryHandler>();
        services.AddScoped<AiInterviewCoach.Application.Features.Candidates.Queries.GetSkillGapAnalysis.GetSkillGapAnalysisQueryHandler>();

        services.AddSingleton<AiInterviewCoach.Application.Features.Questions.Services.IQuestionBank, AiInterviewCoach.Application.Features.Questions.Services.QuestionBank>();
        services.AddSingleton<AiInterviewCoach.Application.Features.Questions.Services.IQuestionSelector, AiInterviewCoach.Application.Features.Questions.Services.QuestionSelector>();
        services.AddScoped<AiInterviewCoach.Application.Features.Questions.Queries.GenerateQuestionSetQueryHandler>();

        services.AddScoped<AiInterviewCoach.Application.Features.Interviews.IAgentTool, AiInterviewCoach.Application.Features.Interviews.Tools.GetCandidateProfileTool>();
        services.AddScoped<AiInterviewCoach.Application.Features.Interviews.IAgentTool, AiInterviewCoach.Application.Features.Interviews.Tools.AnalyzeResumeTool>();
        services.AddScoped<AiInterviewCoach.Application.Features.Interviews.IAgentTool, AiInterviewCoach.Application.Features.Interviews.Tools.AnalyzeJobDescriptionTool>();
        services.AddScoped<AiInterviewCoach.Application.Features.Interviews.IAgentTool, AiInterviewCoach.Application.Features.Interviews.Tools.GetCandidateProgressTool>();
        services.AddScoped<AiInterviewCoach.Application.Features.Interviews.IAgentTool, AiInterviewCoach.Application.Features.Interviews.Tools.GetLastFiveEvaluationsTool>();
        services.AddScoped<AiInterviewCoach.Application.Features.Interviews.IAgentTool, AiInterviewCoach.Application.Features.Interviews.Tools.CalculatePerformanceTrendTool>();
        services.AddScoped<AiInterviewCoach.Application.Features.Interviews.IAgentTool, AiInterviewCoach.Application.Features.Interviews.Tools.CreateInterviewQuestionTool>();
        services.AddScoped<AiInterviewCoach.Application.Features.Interviews.IAgentTool, AiInterviewCoach.Application.Features.Interviews.Tools.EvaluateAnswerTool>();
        services.AddScoped<AiInterviewCoach.Application.Features.Interviews.IAgentTool, AiInterviewCoach.Application.Features.Interviews.Tools.SaveCandidateProgressTool>();
        services.AddScoped<AiInterviewCoach.Application.Features.Interviews.IAgentTool, AiInterviewCoach.Application.Features.Interviews.Tools.GenerateInterviewReportTool>();
        services.AddScoped<AiInterviewCoach.Application.Features.Reports.ReportService>();
        services.AddScoped<AiInterviewCoach.Application.Features.Interviews.IAgentTool, AiInterviewCoach.Application.Features.Interviews.Tools.SearchKnowledgeBaseTool>();
        services.AddScoped<AiInterviewCoach.Application.Features.Interviews.Agent.InterviewCoachAgent>();
        services.AddScoped<AiInterviewCoach.Application.Features.Memory.CandidateMemoryService>();
        services.AddScoped<AiInterviewCoach.Application.Features.Knowledge.KnowledgeService>();
        services.AddScoped<AiInterviewCoach.Application.Features.Knowledge.RagService>();
        services.AddScoped<AiInterviewCoach.Application.Features.Knowledge.KnowledgeSeeder>();

        return services;
    }
}
