namespace MedicalAI.Backend.Models;

public class SupervisorResponse
{
    //public string SupervisorReview { get; set; } = string.Empty;
      public SupervisorReviewResponse SupervisorReview { get; set; }
        = new();
}