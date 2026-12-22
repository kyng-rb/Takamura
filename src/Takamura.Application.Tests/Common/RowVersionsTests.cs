using Takamura.Application.Common;

namespace Takamura.Application.Tests.Common;

// C10: a write on an existing row needs If-Match: missing is 428, stale is 412.
public sealed class RowVersionsTests
{
    [Theory]
    [InlineData("6001")]
    [InlineData("\"6001\"")]
    [InlineData(" W/\"6001\" ")]
    public void The_current_version_passes(string ifMatch) => Assert.True(RowVersions.Check(6001, ifMatch, "Gone").IsSuccess);

    [Fact]
    public void A_missing_version_is_required() =>
        Assert.Equal("If-Match is required", Assert.IsType<PreconditionRequiredError>(Assert.Single(RowVersions.Check(6001, null, "Gone").Errors)).Message);

    [Fact]
    public void A_stale_version_fails_with_the_message_given() =>
        Assert.Equal("Gone", Assert.IsType<PreconditionFailedError>(Assert.Single(RowVersions.Check(6001, "\"6000\"", "Gone").Errors)).Message);
}
