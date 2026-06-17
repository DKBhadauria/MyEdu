using KannadaTutor.App.Models;
using Microsoft.EntityFrameworkCore;

namespace KannadaTutor.App.Data;

public class AppDbContext : DbContext
{
    public DbSet<ConversationEntry> Conversations { get; set; }
    public DbSet<Phrase> Phrases { get; set; }

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }
}
