using MedicalAI.Backend.Contracts;
using MedicalAI.Backend.Data;
using MedicalAI.Backend.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MedicalAI.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AnalyticsController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public AnalyticsController(ApplicationDbContext context)
    {
        _context = context;
    }

    [HttpPost("save")]
    public async Task<IActionResult> SaveAnalytics(
        [FromBody] SaveAnalyticsRequest request)
    {
        var analytics = new TrainingAnalytics
        {
            Specialty = request.Specialty,
            Score = request.Score,
            Weakness = request.Weakness,           
            Difficulty = request.Difficulty,
            ImprovementArea = request.ImprovementArea,
            RecommendedNextCase = request.RecommendedNextCase,
            CreatedAt = DateTime.UtcNow,
        };

        _context.TrainingAnalytics.Add(analytics);

        await _context.SaveChangesAsync();

        return Ok(new
        {
            success = true
        });
    }

    [HttpGet("all")]
    public async Task<IActionResult> GetAll()
    {
        var data =
            await _context.TrainingAnalytics
                .OrderBy(x => x.CreatedAt)
                .ToListAsync();

        return Ok(data);
    }
}