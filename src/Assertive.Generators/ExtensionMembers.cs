using System;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Assertive.Generators
{
  /// <summary>
  /// Members of C# 14 extension blocks (<c>extension(int value) { ... }</c>). Unlike classic
  /// `this` extension methods they are not reduced (ReducedFrom is null) and their containing
  /// type is the unnameable extension block, not the static class. Every such member is
  /// backed by a static method on that class (`IntExtensions.IsOne(value)`,
  /// `IntExtensions.get_IsUnit(value)`), which is what generated code has to call since it
  /// has no using directives.
  /// </summary>
  internal static class ExtensionMembers
  {
    // IMethodSymbol.AssociatedExtensionImplementation only exists from Roslyn 5.0, while the
    // generator compiles against 4.14 to keep supporting older SDKs. Hosts without it can't
    // resolve the static form; callers then degrade.
    private static readonly Func<IMethodSymbol, IMethodSymbol?>? _getImplementation =
      (Func<IMethodSymbol, IMethodSymbol?>?)typeof(IMethodSymbol)
        .GetProperty("AssociatedExtensionImplementation")?.GetMethod
        ?.CreateDelegate(typeof(Func<IMethodSymbol, IMethodSymbol?>));

    public static bool IsBlock(ITypeSymbol? type) => type?.TypeKind == TypeKind.Extension;

    /// <summary>Whether the symbol is declared in an extension block (instance or static).</summary>
    public static bool IsBlockMember(ISymbol? symbol) => IsBlock(symbol?.ContainingType);

    /// <summary>Whether the method is an extension method, however it is represented.</summary>
    public static bool IsExtension(IMethodSymbol? method)
      => method != null && (method.IsExtensionMethod || method.ReducedFrom != null || IsBlockMember(method));

    /// <summary>Whether the method is an extension called on a receiver, in either syntax.</summary>
    public static bool IsReceiverCall(IMethodSymbol method)
      => method.ReducedFrom != null || (!method.IsStatic && IsBlockMember(method));

    /// <summary>The containing type, looking through extension blocks to their static class.</summary>
    public static INamedTypeSymbol DeclaringClass(ISymbol member)
      => IsBlockMember(member) ? member.ContainingType.ContainingType : member.ContainingType;

    /// <summary>
    /// The constructed static method behind an extension method (classic or block) or extension
    /// property read, with the receiver, if any, as its first parameter. Null when the member
    /// is not an extension or its static form can't be determined.
    /// </summary>
    public static IMethodSymbol? StaticForm(ISymbol member)
    {
      if (member is IMethodSymbol { ReducedFrom: not null } reduced)
      {
        return reduced.GetConstructedReducedFrom();
      }

      if (!IsBlockMember(member))
      {
        return null;
      }

      // Depending on the Roslyn version the API returns null for constructed symbols, or an
      // already constructed method: go from definition to definition and apply the type
      // arguments (the block's first, then the method's own) here.
      var definition = member.OriginalDefinition switch
      {
        IMethodSymbol method => method,
        IPropertySymbol property => property.GetMethod,
        _ => null,
      };

      if (definition == null || _getImplementation?.Invoke(definition)?.OriginalDefinition is not { } implementation)
      {
        return null;
      }

      var typeArguments = member.ContainingType.TypeArguments;

      if (member is IMethodSymbol { TypeArguments: var methodTypeArguments })
      {
        typeArguments = typeArguments.AddRange(methodTypeArguments);
      }

      if (implementation.Arity != typeArguments.Length)
      {
        return null;
      }

      return typeArguments.Length == 0 ? implementation : implementation.Construct(typeArguments.ToArray());
    }

    /// <summary>`&lt;int, string&gt;` for a generic method, empty otherwise.</summary>
    public static string TypeArgumentList(IMethodSymbol method, SymbolDisplayFormat format)
      => method.TypeArguments.Length == 0
        ? ""
        : $"<{string.Join(", ", method.TypeArguments.Select(t => t.ToDisplayString(format)))}>";
  }
}
