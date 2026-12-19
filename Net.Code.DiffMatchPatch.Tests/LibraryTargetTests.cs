using System.Reflection;
using System.Runtime.Versioning;

using Net.Code.DiffMatchPatch;

using Xunit;

namespace Net.Code.DiffMatchPatch.Tests;

/// <summary>
/// The suite runs against each build of the library: by default the net10.0 build, and with
/// <c>-p:LibraryTargetFramework=netstandard2.1</c> the netstandard2.1 build. This test proves the switch took effect.
/// </summary>
public class LibraryTargetTests
{
#if LIBRARY_NETSTANDARD2_1
    private const string Expected = ".NETStandard,Version=v2.1";
#else
    private const string Expected = ".NETCoreApp,Version=v10.0";
#endif

    [Fact]
    public void TestsRunAgainstTheRequestedBuild()
    {
        var framework = typeof(Diff).Assembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName;

        Assert.Equal(Expected, framework);
    }
}
