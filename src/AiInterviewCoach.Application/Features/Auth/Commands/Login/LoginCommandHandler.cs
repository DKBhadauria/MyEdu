using System.Text.RegularExpressions;
using AiInterviewCoach.Application.Common.Interfaces;
using AiInterviewCoach.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AiInterviewCoach.Application.Features.Auth.Commands.Login;

public record LoginCommand(string Email);

public class LoginCommandHandler
{
    private readonly IAppDbContext _context;

    public LoginCommandHandler(IAppDbContext context)
    {
        _context = context;
    }

    public async Task<Guid> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email))
        {
            throw new ArgumentException("Email is required.");
        }

        var emailRegex = new Regex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        if (!emailRegex.IsMatch(request.Email))
        {
            throw new ArgumentException("Invalid email format.");
        }

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();

        var candidate = await _context.Candidates.FirstOrDefaultAsync(c => c.Email == normalizedEmail, cancellationToken);
        if (candidate == null)
        {
            candidate = new Candidate(normalizedEmail);
            _context.Candidates.Add(candidate);
            await _context.SaveChangesAsync(cancellationToken);
        }
        else
        {
            candidate.RecordActivity();
            await _context.SaveChangesAsync(cancellationToken);
        }

        return candidate.Id;
    }
}
