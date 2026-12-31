using CampusJob.Application.Common.Geo;
using Xunit;

namespace CampusJob.Application.Tests;

public sealed class PolylineCodecTests
{
    private const string Sample = "_p~iF~ps|U_ulLnnqC_mqNvxq`@";

    private static readonly (double Latitude, double Longitude)[] SamplePoints =
        [(38.5, -120.2), (40.7, -120.95), (43.252, -126.453)];

    [Fact]
    public void Encode_MatchesPublishedSample() => Assert.Equal(Sample, PolylineCodec.Encode(SamplePoints));

    [Fact]
    public void Encode_EmptyListGivesEmptyString() => Assert.Equal(string.Empty, PolylineCodec.Encode([]));

    [Fact]
    public void Decode_ReturnsOriginalPoints()
    {
        var points = PolylineCodec.Decode(Sample);

        Assert.Equal(SamplePoints.Length, points.Count);
        for (var i = 0; i < points.Count; i++)
        {
            Assert.Equal(SamplePoints[i].Latitude, points[i].Latitude, 5);
            Assert.Equal(SamplePoints[i].Longitude, points[i].Longitude, 5);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("_p~iF")]
    public void Decode_BrokenInputDoesNotThrow(string? encoded) => Assert.Empty(PolylineCodec.Decode(encoded));
}
