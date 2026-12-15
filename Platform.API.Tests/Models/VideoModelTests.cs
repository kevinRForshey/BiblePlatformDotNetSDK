using System.Text.Json;

using FluentAssertions;

using Platform.API.Models;

using Xunit;

namespace Platform.API.Tests.Models;

public sealed class VideoRuntimeRangeTests
{
    [Theory]
    [InlineData(0, 60, "0-60")]
    [InlineData(60, 61, "60-61")]
    [InlineData(120, 600, "120-600")]
    public void ToString_FormatsBoundedRange(int min, int max, string expected)
        => new VideoRuntimeRange(min, max).ToString().Should().Be(expected);

    [Theory]
    [InlineData(0, "0-")]
    [InlineData(300, "300-")]
    public void ToString_FormatsOpenEndedRange(int min, string expected)
        => new VideoRuntimeRange(min).ToString().Should().Be(expected);

    [Fact]
    public void Constructor_SetsBounds()
    {
        var range = new VideoRuntimeRange(10, 20);

        range.MinSeconds.Should().Be(10);
        range.MaxSeconds.Should().Be(20);
    }

    [Fact]
    public void Constructor_LeavesMaxNull_WhenOpenEnded()
        => new VideoRuntimeRange(10).MaxSeconds.Should().BeNull();

    [Fact]
    public void Constructor_Throws_WhenMinIsNegative()
    {
        var act = () => new VideoRuntimeRange(-1);

        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("minSeconds")
            .WithMessage("*cannot be negative*");
    }

    [Theory]
    [InlineData(60, 60)]
    [InlineData(60, 59)]
    public void Constructor_Throws_WhenMaxIsNotGreaterThanMin(int min, int max)
    {
        var act = () => new VideoRuntimeRange(min, max);

        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("maxSeconds")
            .WithMessage("*greater than the minimum*");
    }
}

public sealed class VideoOrientationJsonConverterTests
{
    [Theory]
    [InlineData(VideoOrientation.Landscape, "\"landscape\"")]
    [InlineData(VideoOrientation.Portrait, "\"portrait\"")]
    [InlineData(VideoOrientation.Unknown, "\"unknown\"")]
    public void Serialize_WritesWireValue(VideoOrientation value, string expected)
        => JsonSerializer.Serialize(value).Should().Be(expected);

    [Theory]
    [InlineData("\"landscape\"", VideoOrientation.Landscape)]
    [InlineData("\"portrait\"", VideoOrientation.Portrait)]
    [InlineData("\"Landscape\"", VideoOrientation.Unknown)]
    [InlineData("\"\"", VideoOrientation.Unknown)]
    public void Deserialize_MapsWireValue(string json, VideoOrientation expected)
        => JsonSerializer.Deserialize<VideoOrientation>(json).Should().Be(expected);

    [Fact]
    public void Deserialize_NullableNull_IsNull()
        => JsonSerializer.Deserialize<VideoOrientation?>("null").Should().BeNull();
}
