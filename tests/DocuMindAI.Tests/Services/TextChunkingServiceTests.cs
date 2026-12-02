using DocuMindAI.Web.Services;

namespace DocuMindAI.Tests.Services;

public class TextChunkingServiceTests
{
    [Fact]
    public void Empty_text_produces_no_chunks()
    {
        var service = new TextChunkingService(TestSupport.Rag());
        Assert.Empty(service.Chunk([new ExtractedSegment("  ", null, null)]));
    }

    [Fact]
    public void Short_text_stays_in_one_ordered_chunk_with_metadata()
    {
        var service = new TextChunkingService(TestSupport.Rag(chunkSize: 5, overlap: 1));
        var chunks = service.Chunk([new ExtractedSegment("one two three", 4, "Scope")]);
        var chunk = Assert.Single(chunks);
        Assert.Equal(0, chunk.Index);
        Assert.Equal("one two three", chunk.Content);
        Assert.Equal(4, chunk.PageNumber);
        Assert.Equal("Scope", chunk.SectionTitle);
    }

    [Fact]
    public void Long_text_has_configured_overlap_and_no_empty_chunks()
    {
        var service = new TextChunkingService(TestSupport.Rag(chunkSize: 4, overlap: 1));
        var chunks = service.Chunk([new ExtractedSegment("one two three four five six seven eight nine", null, null)]);
        Assert.Equal(3, chunks.Count);
        Assert.Equal("one two three four", chunks[0].Content);
        Assert.Equal("four five six seven", chunks[1].Content);
        Assert.Equal("seven eight nine", chunks[2].Content);
        Assert.All(chunks, chunk => Assert.False(string.IsNullOrWhiteSpace(chunk.Content)));
        Assert.Equal(new[] { 0, 1, 2 }, chunks.Select(chunk => chunk.Index));
    }

    [Fact]
    public void Every_original_word_is_represented_in_at_least_one_chunk()
    {
        var service = new TextChunkingService(TestSupport.Rag(chunkSize: 3, overlap: 1));
        var original = "alpha beta gamma delta epsilon zeta eta".Split(' ');
        var output = string.Join(' ', service.Chunk([new ExtractedSegment(string.Join(' ', original), null, null)]).Select(chunk => chunk.Content)).Split(' ');
        Assert.All(original, word => Assert.Contains(word, output));
    }
}
