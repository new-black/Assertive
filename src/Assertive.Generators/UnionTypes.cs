using System.Linq;
using Microsoft.CodeAnalysis;

namespace Assertive.Generators
{
  /// <summary>
  /// C# 15 unions (<c>union Pet(Cat, Dog)</c>). Patterns look through a union at the case
  /// value it holds, so that value is what a failed pattern should report, not the union.
  /// Recognized by shape: the generator compiles against a Roslyn without a union API.
  /// </summary>
  internal static class UnionTypes
  {
    public static bool IsUnion(ITypeSymbol? type) => Unwrap(type) is { } named && HasUnionShape(named);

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

    private static bool HasUnionShape(INamedTypeSymbol type)
      => (type.AllInterfaces.Any(i => IsCompilerServicesType(i, "IUnion"))
          || type.GetAttributes().Any(a => IsCompilerServicesType(a.AttributeClass, "UnionAttribute")))
         && type.GetMembers("Value").Any(m => m is IPropertySymbol
         {
           IsStatic: false, DeclaredAccessibility: Accessibility.Public, Type.SpecialType: SpecialType.System_Object
         });

    private static bool IsCompilerServicesType(INamedTypeSymbol? type, string name)
      => type != null && type.Name == name && type.ContainingNamespace is
      {
        Name: "CompilerServices",
        ContainingNamespace: { Name: "Runtime", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } }
      };
  }
}
