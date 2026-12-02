using System.Text.RegularExpressions;
using DocuMindAI.Web.Models.Configuration;
using Microsoft.Extensions.Options;

namespace DocuMindAI.Web.Services;

public sealed class TextChunkingService(IOptions<RagOptions> options)
{
    private static readonly Regex WordPattern = new(@"\S+", RegexOptions.Compiled);

    public IReadOnlyList<TextChunk> Chunk(IEnumerable<ExtractedSegment> segments)
    {
        var settings = options.Value;
        var chunkSize = Math.Max(1, settings.ChunkTokenEstimate);
        var overlap = Math.Clamp(settings.ChunkOverlapTokenEstimate, 0, chunkSize - 1);
        var chunks = new List<TextChunk>();
        var index = 0;

        foreach (var segment in segments)
        {
            var words = WordPattern.Matches(segment.Text).Select(match => match.Value).ToArray();
            for (var start = 0; start < words.Length;)
            {
                var length = Math.Min(chunkSize, words.Length - start);
                var content = string.Join(' ', words, start, length).Trim();
                if (content.Length > 0)
                {
                    chunks.Add(new TextChunk(index++, content, segment.PageNumber, segment.SectionTitle));
                }

                if (start + length >= words.Length) break;
                start += Math.Max(1, length - overlap);
            }
        }

        return chunks;
    }
}

public sealed record TextChunk(int Index, string Content, int? PageNumber, string? SectionTitle);
