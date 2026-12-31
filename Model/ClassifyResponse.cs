namespace MistralCpu.Api.Model
{
    public class ClassifyResponse
    {
        public string Status { get; set; } = "success";
        public string Category { get; set; } = "";
        public string Output { get; set; } = "";
    }

    // Root myDeserializedClass = JsonConvert.DeserializeObject<Root>(myJsonResponse);
    public class OutputData
    {
        public string? Intent { get; set; }
        public string? Confidence { get; set; }
    }
}
