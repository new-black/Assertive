using System.Linq;
using Microsoft.CodeAnalysis;

namespace Assertive.Generators
{
  /// <summary>
  /// Recognizes C# 15 unions (<c>union Pet(Cat, Dog)</c>) by shape, because the generators
  /// compile against a Roslyn without a union API. Also compiled into Assertive.Mocking.Generators.
  /// </summary>
  internal static class UnionShape
  {
    public static bool Matches(INamedTypeSymbol type)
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
