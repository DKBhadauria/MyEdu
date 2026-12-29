using Microsoft.EntityFrameworkCore;
using MedicalAI.Backend.Models;

namespace MedicalAI.Backend.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<TrainingAnalytics> TrainingAnalytics => Set<TrainingAnalytics>();
}