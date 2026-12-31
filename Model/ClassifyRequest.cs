namespace MistralCpu.Api.Model
{
    public class ClassifyRequest
    {
        public string Category { get; set; } = "";
        public string Utterance { get; set; } = "";
    }
}
