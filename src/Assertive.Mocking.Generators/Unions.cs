using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Assertive.Generators;
using Microsoft.CodeAnalysis;

namespace Assertive.Mocking.Generators
{
  /// <summary>
  /// C# 15 unions (<c>union Pet(Cat, Dog)</c>). A <c>Cat</c> converts to <c>Pet</c>, but a boxed one can't
  /// be cast to it, so generated code has to create the union from the case value itself.
  /// </summary>
  internal static class Unions
  {
    /// <summary>The union behind <paramref name="type"/> (which may be nullable), or null.</summary>
    public static INamedTypeSymbol? Find(ITypeSymbol? type) =>
      type is not null && SymbolText.WithoutNullable(type) is INamedTypeSymbol named && UnionShape.Matches(named)
        ? named
        : null;

    /// <summary>The case types, each before the types it derives from, so that the first match is the closest.</summary>
    public static ImmutableArray<ITypeSymbol> CaseTypes(INamedTypeSymbol union)
    {
      var result = new List<ITypeSymbol>();

      foreach (var constructor in union.InstanceConstructors)
      {
        if (constructor is not { DeclaredAccessibility: Accessibility.Public, Parameters: { Length: 1 } parameters }
            || SymbolEqualityComparer.Default.Equals(parameters[0].Type, union))
        {
          continue;
        }

        var type = parameters[0].Type;
        var index = result.FindIndex(existing => MockGenerator.IsAssignableTo(type, existing));
        result.Insert(index < 0 ? result.Count : index, type);
      }

      return result.ToImmutableArray();
    }

    /// <summary>The case of <paramref name="union"/> that a value of type <paramref name="type"/> becomes, or null.</summary>
    public static ITypeSymbol? CaseFor(INamedTypeSymbol union, ITypeSymbol type) =>
      CaseTypes(union).FirstOrDefault(c => MockGenerator.IsAssignableTo(type, c));
  }
}
