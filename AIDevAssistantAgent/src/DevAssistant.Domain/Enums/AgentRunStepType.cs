
namespace DevAssistant.Domain.Enums;

public enum AgentRunStepType
{
    Initialize = 0,
    ValidateRequest = 1,
    PrepareContext = 2,
    ModelExecution = 3,
    ValidateOutput = 4,
    Finalize = 5
}
