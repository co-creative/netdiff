#if !NET8_0_OR_GREATER
namespace System.Diagnostics.CodeAnalysis;

/// <summary>
/// Marks an API as experimental. The compiler recognizes the attribute by name, so this internal copy gives
/// netstandard2.1 callers the same diagnostic as the framework's attribute does on net8.0 and later.
/// </summary>
[AttributeUsage(
    AttributeTargets.Assembly | AttributeTargets.Module | AttributeTargets.Class | AttributeTargets.Struct
    | AttributeTargets.Enum | AttributeTargets.Constructor | AttributeTargets.Method | AttributeTargets.Property
    | AttributeTargets.Field | AttributeTargets.Event | AttributeTargets.Interface | AttributeTargets.Delegate,
    Inherited = false)]
internal sealed class ExperimentalAttribute : Attribute
{
    /// <summary>Initializes the attribute with the diagnostic id the compiler reports.</summary>
    public ExperimentalAttribute(string diagnosticId) => DiagnosticId = diagnosticId;

    /// <summary>The diagnostic id the compiler reports when the API is used.</summary>
    public string DiagnosticId { get; }

    /// <summary>A URL format for the diagnostic's documentation, with <c>{0}</c> for the diagnostic id.</summary>
    public string? UrlFormat { get; set; }

    /// <summary>A message the compiler reports with the diagnostic.</summary>
    public string? Message { get; set; }
}
#endif
