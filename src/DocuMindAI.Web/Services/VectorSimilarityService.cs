namespace DocuMindAI.Web.Services;

public sealed class VectorSimilarityService
{
    public double CosineSimilarity(IReadOnlyList<float>? first, IReadOnlyList<float>? second)
    {
        if (first is null || second is null || first.Count == 0 || first.Count != second.Count)
        {
            return double.NaN;
        }

        double dotProduct = 0;
        double firstMagnitude = 0;
        double secondMagnitude = 0;
        for (var index = 0; index < first.Count; index++)
        {
            var left = first[index];
            var right = second[index];
            if (!float.IsFinite(left) || !float.IsFinite(right))
            {
                return double.NaN;
            }

            dotProduct += left * right;
            firstMagnitude += left * left;
            secondMagnitude += right * right;
        }

        if (firstMagnitude <= 0 || secondMagnitude <= 0)
        {
            return double.NaN;
        }

        var similarity = dotProduct / (Math.Sqrt(firstMagnitude) * Math.Sqrt(secondMagnitude));
        return double.IsFinite(similarity) ? similarity : double.NaN;
    }
}
