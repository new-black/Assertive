using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Assertive.Mocking.Generators
{
  /// <summary>
  /// Members that can't be recorded or arranged. Arguments and results travel through the mock as
  /// <c>object</c>, which spans and pointers can't be. Such a member must still be declared when the
  /// compiler demands an implementation, or nothing else on the type could be mocked either.
  /// </summary>
  internal static class UnsupportedMembers
  {
    private const string GenericOrRefReturn =
      "Assertive.Mocking: generic and ref-return methods cannot be arranged on source-generated mocks.";

    /// <summary>Why <paramref name="member"/> can't be mocked, or null if it can.</summary>
    public static string? Reason(ISymbol member)
    {
      if (member is IMethodSymbol { IsGenericMethod: true })
      {
        return "it is a generic method";
      }

      if (ReturnRefKind(member) != RefKind.None)
      {
        return "it returns by ref";
      }

      var types = SignatureTypes(member).ToList();

      if (types.Any(ContainsPointer))
      {
        return "it has a pointer in its signature";
      }

      return types.Any(t => t.IsRefLikeType) ? "it has a ref struct (such as Span<T>) in its signature" : null;
    }

    public static bool UsesPointers(ISymbol member) => SignatureTypes(member).Any(ContainsPointer);

    /// <summary>Whether a constructor can be called with arguments that arrive as <c>object</c>.</summary>
    public static bool TakesObjects(IMethodSymbol constructor) =>
      constructor.Parameters.All(p =>
        p.RefKind is not (RefKind.Ref or RefKind.Out) && !p.Type.IsRefLikeType && !ContainsPointer(p.Type));

    /// <summary>
    /// Whether the generated type has to declare an unsupported member. Otherwise the existing body
    /// is left to run. A wrapper passes every call on, so it must not fall back to a default body.
    /// </summary>
    public static bool NeedsDeclaration(ISymbol member, bool isWrapper) =>
      !member.IsStatic
      && (member.IsAbstract
          || (isWrapper && member.IsVirtual)
          || (member is IMethodSymbol { IsGenericMethod: true } && member.ContainingType.TypeKind == TypeKind.Interface));

    /// <summary>Declares an unsupported member: it throws when used, or calls the wrapped object.</summary>
    /// <param name="isExplicit">Implement the interface member explicitly, because its name is taken.</param>
    public static string Declare(ISymbol member, bool isWrapper, bool isExplicit = false)
    {
      var isOverride = member.ContainingType.TypeKind == TypeKind.Class;
      var forwards = isWrapper && member is not IMethodSymbol { IsGenericMethod: true };

      var prefix = isExplicit ? "" : SymbolText.AccessModifier(member) + (isOverride ? "override " : "");
      var type = $"{(UsesPointers(member) ? "unsafe " : "")}{RefPrefix(member)}{ReturnType(member)}";
      var qualifier = isExplicit ? SymbolText.Type(member.ContainingType) + "." : "";

      return member switch
      {
        IMethodSymbol method => $"    {prefix}{type} {qualifier}{DeclareMethod(method, forwards, inheritsConstraints: isOverride || isExplicit)}",
        IPropertySymbol property => $"    {prefix}{type} {qualifier}{DeclareProperty(property, forwards)}",
        _ => "",
      };
    }

    private static string DeclareMethod(IMethodSymbol method, bool forwards, bool inheritsConstraints)
    {
      var typeParameters = method.IsGenericMethod ? $"<{string.Join(", ", method.TypeParameters.Select(tp => tp.Name))}>" : "";
      var signature = $"{SymbolText.DeclaredName(method)}{typeParameters}({SymbolText.ParameterList(method.Parameters)})" +
        Constraints(method.TypeParameters, inheritsConstraints);

      if (forwards && SymbolText.IsInstanceOperator(method))
      {
        return $"{signature} {SymbolText.OperatorStatement(SymbolText.DeclaredName(method), "__wrapped", string.Concat(method.Parameters.Select(p => SymbolText.Identifier(p.Name))))}";
      }

      if (forwards)
      {
        return $"{signature} {Forward(method, $"{SymbolText.Identifier(method.Name)}({SymbolText.ArgumentList(method.Parameters)})", method.ReturnsVoid)}";
      }

      // Assign out params before throwing to satisfy definite-assignment.
      var outAssignments = string.Concat(method.Parameters.Where(p => p.RefKind == RefKind.Out)
        .Select(p => $" {SymbolText.Identifier(p.Name)} = default!;"));

      return outAssignments.Length > 0
        ? $"{signature} {{ {outAssignments} {Throw(method)} }}"
        : $"{signature} {{ {Throw(method)} }}";
    }

    private static string DeclareProperty(IPropertySymbol property, bool forwards)
    {
      var name = property.IsIndexer ? $"this[{SymbolText.ParameterList(property.Parameters)}]" : SymbolText.Identifier(property.Name);
      var target = property.IsIndexer ? $"[{SymbolText.ArgumentList(property.Parameters)}]" : "." + SymbolText.Identifier(property.Name);
      var accessors = new List<string>();

      if (property.GetMethod is { } getter)
      {
        accessors.Add($"{AccessorModifier(getter)}get {(forwards ? Forward(property, target.TrimStart('.'), returnsVoid: false) : $"{{ {Throw(property)} }}")}");
      }

      if (property.SetMethod is { } setter)
      {
        // An init accessor can't assign the wrapped instance's property.
        var body = forwards && !setter.IsInitOnly ? $"{{ __wrapped{target} = value; }}" : $"{{ {Throw(property)} }}";
        accessors.Add($"{AccessorModifier(setter)}{(setter.IsInitOnly ? "init" : "set")} {body}");
      }

      return $"{name} {{ {string.Join(" ", accessors)} }}";

      string AccessorModifier(IMethodSymbol accessor) =>
        accessor.DeclaredAccessibility == property.DeclaredAccessibility ? "" : SymbolText.AccessModifier(accessor);
    }

    private static string Forward(ISymbol member, string call, bool returnsVoid)
    {
      var separator = call.StartsWith("[", System.StringComparison.Ordinal) ? "" : ".";
      var returns = returnsVoid ? "" : ReturnRefKind(member) == RefKind.None ? "return " : "return ref ";

      return $"{{ {ClearMatchers} {returns}__wrapped{separator}{call}; }}";
    }

    // A matcher passed to such a member is never consumed; drop it so that it can't bind to the
    // next arrangement.
    private const string ClearMatchers = "global::Assertive.Mocking.Mock.ClearPendingMatchers();";

    private static string Throw(ISymbol member)
    {
      var message = member is IMethodSymbol { IsGenericMethod: true } || ReturnRefKind(member) != RefKind.None
        ? GenericOrRefReturn
        : $"Assertive.Mocking: {member.ContainingType.Name}.{(member is IPropertySymbol { IsIndexer: true } ? "this[]" : member.Name)} cannot be mocked: {Reason(member)}.";

      return $"{ClearMatchers} throw new global::System.NotSupportedException(\"{message}\");";
    }

    private static string Constraints(ImmutableArray<ITypeParameterSymbol> typeParameters, bool inherited)
    {
      var result = "";

      foreach (var typeParameter in typeParameters)
      {
        var constraints = new List<string>();

        if (typeParameter.HasReferenceTypeConstraint) constraints.Add("class");

        if (inherited)
        {
          // An override inherits its constraints and may only repeat these two, which it needs
          // for `T?` to keep its meaning.
          if (typeParameter.HasValueTypeConstraint) constraints.Add("struct");
        }
        else
        {
          // `unmanaged` implies `struct` and excludes it.
          if (typeParameter.HasUnmanagedTypeConstraint) constraints.Add("unmanaged");
          else if (typeParameter.HasValueTypeConstraint) constraints.Add("struct");
          if (typeParameter.HasNotNullConstraint) constraints.Add("notnull");
          constraints.AddRange(typeParameter.ConstraintTypes.Select(SymbolText.Type));
          if (typeParameter.HasConstructorConstraint) constraints.Add("new()");
          if (typeParameter.AllowsRefLikeType) constraints.Add("allows ref struct");
        }

        if (constraints.Count > 0)
        {
          result += $" where {typeParameter.Name} : {string.Join(", ", constraints)}";
        }
      }

      return result;
    }

    private static RefKind ReturnRefKind(ISymbol member) => member switch
    {
      IMethodSymbol method => method.RefKind,
      IPropertySymbol property => property.RefKind,
      _ => RefKind.None,
    };

    private static string RefPrefix(ISymbol member) => ReturnRefKind(member) switch
    {
      RefKind.None => "",
      RefKind.RefReadOnly => "ref readonly ",
      _ => "ref ",
    };

    private static string ReturnType(ISymbol member) => member switch
    {
      IMethodSymbol { ReturnsVoid: false } method => SymbolText.Type(method.ReturnType),
      IPropertySymbol property => SymbolText.Type(property.Type),
      _ => "void",
    };

    private static IEnumerable<ITypeSymbol> SignatureTypes(ISymbol member) => member switch
    {
      IMethodSymbol method => method.Parameters.Select(p => p.Type).Append(method.ReturnType),
      IPropertySymbol property => property.Parameters.Select(p => p.Type).Append(property.Type),
      _ => Enumerable.Empty<ITypeSymbol>(),
    };

    private static bool ContainsPointer(ITypeSymbol type) => type switch
    {
      IPointerTypeSymbol or IFunctionPointerTypeSymbol => true,
      IArrayTypeSymbol array => ContainsPointer(array.ElementType),
      INamedTypeSymbol named => named.TypeArguments.Any(ContainsPointer),
      _ => false,
    };
  }
}
