using System.Runtime.CompilerServices;
using System.Text;

namespace CharsetDetection.Tests;

/// <summary>
/// Test-only module initializer that registers the code-pages provider
/// before any test runs. The library intentionally avoids
/// <see cref="ModuleInitializerAttribute"/> to comply with CA2255, so the
/// test harness installs the provider explicitly.
/// </summary>
internal static class TestInit
{
    [ModuleInitializer]
    public static void Initialize()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }
}
