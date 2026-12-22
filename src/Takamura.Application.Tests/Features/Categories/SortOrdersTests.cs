using Takamura.Application.Features.Categories;

namespace Takamura.Application.Tests.Features.Categories;

// UC-011 A6: siblings are always numbered 1, 2, 3… with no gaps or ties.
public sealed class SortOrdersTests
{
    [Theory]
    [InlineData("d", 1, "d a b c")]
    [InlineData("d", 3, "a b d c")]
    [InlineData("a", 3, "b c a d")]
    [InlineData("a", 99, "b c d a")]
    [InlineData("d", null, "a b c d")]
    public void Places_an_item_at_its_new_position_and_renumbers_the_rest(string item, int? position, string expected)
    {
        var orders = new Dictionary<string, int> { ["a"] = 1, ["b"] = 5, ["c"] = 5, ["d"] = 9 };
        var siblings = new List<string> { "a", "b", "c", "d" };

        SortOrders.Place(siblings, item, position, (s, order) => orders[s] = order);

        Assert.Equal(expected.Split(' '), siblings);
        Assert.Equal(Enumerable.Range(1, 4), siblings.Select(s => orders[s]));
    }

    [Fact]
    public void Closing_the_gap_of_a_removed_item_renumbers_what_is_left()
    {
        var orders = new Dictionary<string, int>();
        var siblings = new List<string> { "a", "b", "c" };

        SortOrders.Remove(siblings, "a", (s, order) => orders[s] = order);

        Assert.Equal(["b", "c"], siblings);
        Assert.Equal((1, 2), (orders["b"], orders["c"]));
    }
}
