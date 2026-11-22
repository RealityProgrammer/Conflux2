namespace Conflux.TestCommon.Attributes;

public sealed class CategoryPrefixDisplayNameAttribute : DisplayNameFormatterAttribute {
    protected override string FormatDisplayName(DiscoveredTestContext testContext) {
        var categories = testContext.TestDetails.Categories;
        var prefix = categories.Count > 0 ? $"[{string.Join(", ", categories)}] " : string.Empty;

        return $"{prefix}{testContext.TestDetails.TestName}";
    }
}