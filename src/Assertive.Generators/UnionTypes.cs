using Microsoft.CodeAnalysis;

namespace Assertive.Generators
{
  /// <summary>
  /// C# 15 unions (<c>union Pet(Cat, Dog)</c>). Patterns look through a union at the case
  /// value it holds, so that value is what a failed pattern should report, not the union.
  /// </summary>
  internal static class UnionTypes
  {
    public static bool IsUnion(ITypeSymbol? type) => Unwrap(type) is { } named && UnionShape.Matches(named);

    /// <summary>Reads the case value off a compiled union; other operands are returned as they are.</summary>
    public static string CaseValue(string source, ITypeSymbol? type, Compilation compilation)
    {
      if (!IsUnion(type) || !CallSiteAnalyzer.IsUsableType(type!, compilation))
      {
        return source;
      }

      // Boxed and unboxed again when it is already typed: display only, and it makes
      // reflectively read operands work the same way.
      var typed = $"(({type!.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)})({source}))";
      var canBeNull = type.IsReferenceType || CallSiteAnalyzer.IsNullableValueType(type);

      return $"{typed}{(canBeNull ? "?" : "")}.Value";
    }

    private static INamedTypeSymbol? Unwrap(ITypeSymbol? type)
      => CallSiteAnalyzer.IsNullableValueType(type)
        ? ((INamedTypeSymbol)type!).TypeArguments[0] as INamedTypeSymbol
        : type as INamedTypeSymbol;
  }
}
