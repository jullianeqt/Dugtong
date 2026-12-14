namespace Dugtong.Tests.Infrastructure;

/// <summary>
/// Small NUnit helpers for assertions that also hand back a value (NUnit's <c>Assert.That</c> returns nothing).
/// </summary>
public static class AssertEx
{
    /// <summary>Asserts the sequence has exactly one item and returns it.</summary>
    public static T Single<T>(IEnumerable<T> items)
    {
        var list = items.ToList();
        Assert.That(list, Has.Count.EqualTo(1), "Expected exactly one item.");
        return list[0];
    }

    /// <summary>Asserts exactly one item matches <paramref name="predicate"/> and returns it.</summary>
    public static T Single<T>(IEnumerable<T> items, Func<T, bool> predicate)
    {
        var matches = items.Where(predicate).ToList();
        Assert.That(matches, Has.Count.EqualTo(1), "Expected exactly one matching item.");
        return matches[0];
    }

    /// <summary>Asserts <paramref name="value"/> is exactly of type <typeparamref name="T"/> and returns it cast.</summary>
    public static T IsType<T>(object? value)
    {
        Assert.That(value, Is.TypeOf<T>());
        return (T)value!;
    }

    /// <summary>Runs <paramref name="check"/> on every item (it should assert).</summary>
    public static void All<T>(IEnumerable<T> items, Action<T> check)
    {
        foreach (var item in items)
            check(item);
    }
}
