using DocuMindAI.Web.Services;

namespace DocuMindAI.Tests.Services;

public class VectorSimilarityServiceTests
{
    private readonly VectorSimilarityService _service = new();

    [Fact] public void Identical_vectors_have_similarity_one() => Assert.Equal(1d, _service.CosineSimilarity([1, 2, 3], [1, 2, 3]), 8);
    [Fact] public void Orthogonal_vectors_have_similarity_zero() => Assert.Equal(0d, _service.CosineSimilarity([1, 0], [0, 1]), 8);
    [Fact] public void Opposite_vectors_have_similarity_negative_one() => Assert.Equal(-1d, _service.CosineSimilarity([1, 2], [-1, -2]), 8);
    [Fact] public void Zero_or_mismatched_vectors_are_rejected() { Assert.True(double.IsNaN(_service.CosineSimilarity([0, 0], [0, 0]))); Assert.True(double.IsNaN(_service.CosineSimilarity([1], [1, 2]))); }
    [Fact] public void Non_finite_values_are_rejected() => Assert.True(double.IsNaN(_service.CosineSimilarity([float.NaN], [1])));
}
