using System.Linq;

using Net.Code.DiffMatchPatch;

using Xunit;

namespace Net.Code.DiffMatchPatch.Tests;

public class ExperimentalTests
{
    private const string ReviewNamespace = "Net.Code.DiffMatchPatch.Review";

    // Matched by name: on netstandard2.1 the attribute is the library's own internal polyfill, not the framework's type.
    private const string ExperimentalAttributeName = "System.Diagnostics.CodeAnalysis.ExperimentalAttribute";

    [Fact]
    public void ReviewTypesAreExperimental()
    {
        var unmarked = typeof(Diff).Assembly.GetExportedTypes()
            .Where(type => type.Namespace == ReviewNamespace)
            .Where(type => !type.GetCustomAttributesData().Any(attribute =>
                attribute.AttributeType.FullName == ExperimentalAttributeName
                && attribute.ConstructorArguments is [{ Value: "DMP0001" }]))
            .Select(type => type.FullName)
            .ToList();

        Assert.Empty(unmarked);
    }
}
