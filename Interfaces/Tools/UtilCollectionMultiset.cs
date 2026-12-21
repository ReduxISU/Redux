using SPADE;

namespace API.Interfaces;

/// <summary>Reading a certificate whose collections may repeat an element (#628).</summary>
internal static class UtilCollectionMultisetExtension {
    /// <summary>
    /// The elements of <paramref name="collection"/> as written, repeats kept: a set read from text (<c>{7,7}</c>) is read
    /// as SPADE's multiset, so it gives two 7s; a list (<c>(7,7)</c>) already keeps them.
    /// </summary>
    public static List<UtilCollection> ElementsAsWritten(this UtilCollection collection) =>
        collection.IsUnordered() && !collection.IsValue() ? collection.AsMultiset().ToList() : collection.ToList();
}
