namespace Takamura.Application.Features.Categories;

/// <summary>UC-011 A6: siblings are numbered 1, 2, 3… with no gaps or ties, whatever the numbers were before.</summary>
public static class SortOrders
{
    /// <summary>
    /// Puts <paramref name="item"/> at <paramref name="position"/> (1 is first, past the end or none is last) among
    /// <paramref name="siblings"/>, in their current order, and renumbers them all.
    /// </summary>
    public static void Place<T>(List<T> siblings, T item, int? position, Action<T, int> setOrder)
    {
        siblings.Remove(item);
        siblings.Insert(Math.Min(position ?? int.MaxValue, siblings.Count + 1) - 1, item);
        Renumber(siblings, setOrder);
    }

    /// <summary>Takes <paramref name="item"/> out and closes its gap.</summary>
    public static void Remove<T>(List<T> siblings, T item, Action<T, int> setOrder)
    {
        siblings.Remove(item);
        Renumber(siblings, setOrder);
    }

    private static void Renumber<T>(List<T> siblings, Action<T, int> setOrder)
    {
        for (var index = 0; index < siblings.Count; index++)
        {
            setOrder(siblings[index], index + 1);
        }
    }
}
