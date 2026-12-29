using MedicalAI.Backend.Contracts;
using MedicalAI.Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace MedicalAI.Backend.Services;

public class AnalyticsService
{
    private readonly ApplicationDbContext _context;

    public AnalyticsService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<RecommendedDifficultyResponse> GetRecommendedDifficultyAsync()
    {
        // var scores = await _context.TrainingAnalytics
        //     .OrderByDescending(x => x.CreatedAt)
        //     .Take(10)
        //     .Select(x => x.Score)
        //     .ToListAsync();

        var latest = await _context.TrainingAnalytics
                .OrderByDescending(x => x.CreatedAt)
                .FirstOrDefaultAsync();

        if (latest == null)
        {
            return new RecommendedDifficultyResponse
            {
                Difficulty = "Easy"
            };
        }
        string difficulty = "Easy";
        //var average = scores.Average();

        if (latest.Score >= 70)
        {
            difficulty = "Hard";
        }
        else if (latest.Score >= 40)
        {
            difficulty = "Moderate";
        }


     return new RecommendedDifficultyResponse
        {
            Difficulty = difficulty,
            Weakness = latest.Weakness ?? "",
            Specialty = latest.Specialty ?? "",
            ImprovementArea = latest.ImprovementArea ?? ""
        };
    }
}