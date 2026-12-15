using FluentAssertions;

using Platform.API.Http;

using Xunit;

namespace Platform.API.Tests.Http;

public sealed class ListQueryTests
{
    [Fact]
    public void ToString_ReturnsPath_WhenNothingAppended()
        => new ListQuery("/v1/x").ToString().Should().Be("/v1/x");

    [Fact]
    public void Add_SkipsNullValues_AndEscapesOthers()
        => new ListQuery("/v1/x").Add("a", null).Add("b", "c d/e").Add("f", "g").ToString()
            .Should().Be("/v1/x?b=c%20d%2Fe&f=g");

    [Fact]
    public void AddEach_AppendsOncePerValue_AndToleratesNull()
        => new ListQuery("/v1/x").AddEach("k[]", null).AddEach("k[]", ["1", "2"]).ToString()
            .Should().Be("/v1/x?k[]=1&k[]=2");

    [Fact]
    public void AddPaging_AppendsInOrder()
        => new ListQuery("/v1/x").AddPaging(["id"], "t+1", 7, returnAll: false).ToString()
            .Should().Be("/v1/x?fields[]=id&page_token=t%2B1&page_size=7");

    [Fact]
    public void AddPaging_SendsUnescapedStar_WhenReturnAll()
        => new ListQuery("/v1/x").AddPaging(["id"], null, null, returnAll: true).ToString()
            .Should().Be("/v1/x?fields[]=id&page_size=*");

    [Fact]
    public void AddPaging_AppendsNothing_WhenAllEmpty()
        => new ListQuery("/v1/x").AddPaging(null, null, null, returnAll: false).ToString()
            .Should().Be("/v1/x");

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void ValidatePaging_AcceptsReturnAll_WithOneToThreeFields(int fieldCount)
    {
        var act = () => ListQuery.ValidatePaging(null, null, true, Enumerable.Range(0, fieldCount).Select(i => $"f{i}").ToList());
        act.Should().NotThrow();
    }

    [Fact]
    public void ValidatePaging_AcceptsDefaults()
    {
        var act = () => ListQuery.ValidatePaging(null, null, false, null);
        act.Should().NotThrow();
    }

    [Fact]
    public void ValidatePaging_Throws_WhenReturnAllHasNoFields()
    {
        var act = () => ListQuery.ValidatePaging(null, null, true, null);
        act.Should().Throw<ArgumentException>().WithParameterName("query").WithMessage("*between 1 and 3 fields*");
    }

    [Fact]
    public void ValidatePaging_Throws_WhenReturnAllHasEmptyFields()
    {
        var act = () => ListQuery.ValidatePaging(null, null, true, []);
        act.Should().Throw<ArgumentException>().WithMessage("*between 1 and 3 fields*");
    }

    [Fact]
    public void ValidatePaging_Throws_WhenReturnAllHasMoreThanThreeFields()
    {
        var act = () => ListQuery.ValidatePaging(null, null, true, ["a", "b", "c", "d"]);
        act.Should().Throw<ArgumentException>().WithMessage("*between 1 and 3 fields*");
    }

    [Fact]
    public void ValidatePaging_Throws_WhenReturnAllCombinedWithPageSize()
    {
        var act = () => ListQuery.ValidatePaging(null, 10, true, ["id"]);
        act.Should().Throw<ArgumentException>().WithParameterName("query").WithMessage("*page size cannot be combined*");
    }

    [Fact]
    public void ValidatePaging_Throws_WhenReturnAllCombinedWithPageToken()
    {
        var act = () => ListQuery.ValidatePaging("tok", null, true, ["id"]);
        act.Should().Throw<ArgumentException>().WithParameterName("query").WithMessage("*page token cannot be combined*");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void ValidatePaging_Throws_WhenPageTokenIsBlank(string pageToken)
    {
        var act = () => ListQuery.ValidatePaging(pageToken, null, false, null);
        act.Should().Throw<ArgumentException>().WithParameterName("query").WithMessage("*empty or whitespace*");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ValidatePaging_Throws_WhenPageSizeIsNotPositive(int pageSize)
    {
        var act = () => ListQuery.ValidatePaging(null, pageSize, false, null);
        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("query").WithMessage("*greater than zero*");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void ValidatePaging_Throws_WhenAFieldIsBlank(string field)
    {
        var act = () => ListQuery.ValidatePaging(null, null, false, ["id", field]);
        act.Should().Throw<ArgumentException>().WithMessage("*Fields cannot contain empty*");
    }
}
