namespace DocuMindAI.Web.Models.Configuration;

public sealed class RagOptions
{
    public const string SectionName = "Rag";
    public long UploadLimitBytes { get; set; } = 15 * 1024 * 1024;
    public int ChunkTokenEstimate { get; set; } = 800;
    public int ChunkOverlapTokenEstimate { get; set; } = 120;
    public int TopK { get; set; } = 5;
    public double MinimumRelevance { get; set; } = 0.28;
}
