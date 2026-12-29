using MedicalAI.MCP.Services;

namespace MedicalAI.MCP;

public class AnalyticsMcpServer
{
    private readonly AnalyticsService _analyticsService;

    public AnalyticsMcpServer(AnalyticsService analyticsService)
    {
        _analyticsService = analyticsService;
    }

    public async Task<object> GetLearnerScores()
    {
        var scores = await _analyticsService.GetScoresAsync();

        return new
        {
            totalSessions = scores.Count,
            averageScore = scores.Any()
                ? scores.Average()
                : 0,
            scores
        };
    }

    public async Task<object> GetWeaknessTrends()
    {
        var weaknesses =
            await _analyticsService.GetWeaknessesAsync();

        var grouped =
            weaknesses
                .GroupBy(x => x)
                .Select(x => new
                {
                    weakness = x.Key,
                    count = x.Count()
                });

        return grouped;
    }

    public async Task<object> GetSpecialtyPerformance()
    {
        return await _analyticsService
            .GetSpecialtyPerformanceAsync();
    }

    public async Task<object> SearchPastWeaknesses(string specialty)
    {
        var results =
            await _analyticsService
                .SearchSimilarWeaknessesAsync(specialty);

        return new
        {
            specialty,
            previousWeaknesses = results
        };
    }
}