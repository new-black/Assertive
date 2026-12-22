using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Assertive.Mocking.Generators
{
  /// <summary>How symbols are spelled in generated code.</summary>
  internal static class SymbolText
  {
    private static readonly SymbolDisplayFormat _patternFormat =
      SymbolDisplayFormat.FullyQualifiedFormat.AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.ExpandValueTuple);

    private static readonly SymbolDisplayFormat _nameOnly = new SymbolDisplayFormat();

    public static string Type(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    /// <summary>The type with its type parameters renamed, or as is when <paramref name="names"/> is null.</summary>
    public static string Type(ITypeSymbol type, TypeParameterNames? names) =>
      names is null ? Type(type) : names.Apply(type, SymbolDisplayFormat.FullyQualifiedFormat);

    /// <summary>
    /// The type as it can be written after <c>is</c> and in <c>typeof</c>: <c>(int, string)</c> would be
    /// read as a positional pattern there, and neither <c>int?</c> nor <c>dynamic</c> is allowed.
    /// </summary>
    public static string Pattern(ITypeSymbol type, TypeParameterNames? names = null)
    {
      type = WithoutNullable(type);

      return type.TypeKind == TypeKind.Dynamic ? "object"
        : names is null ? type.ToDisplayString(_patternFormat)
        : names.Apply(type, _patternFormat);
    }

    /// <summary>The type parameters of a method (<c>&lt;TKey, TValue&gt;</c>), or an empty string.</summary>
    public static string TypeParameterList(IMethodSymbol method) =>
      method.IsGenericMethod ? $"<{string.Join(", ", method.TypeParameters.Select(tp => Identifier(tp.Name)))}>" : "";

    /// <summary>The <c>where</c> clauses of type parameters, starting with a space, or an empty string.</summary>
    /// <param name="inherited">For an override or explicit implementation, which can't repeat most constraints.</param>
    public static string Constraints(IEnumerable<ITypeParameterSymbol> typeParameters, bool inherited, TypeParameterNames? names = null)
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
          constraints.AddRange(typeParameter.ConstraintTypes.Select(t => Type(t, names)));
          if (typeParameter.HasConstructorConstraint) constraints.Add("new()");
          if (typeParameter.AllowsRefLikeType) constraints.Add("allows ref struct");
        }

        if (constraints.Count > 0)
        {
          result += $" where {names?.Of(typeParameter) ?? Identifier(typeParameter.Name)} : {string.Join(", ", constraints)}";
        }
      }

      return result;
    }

    public static ITypeSymbol WithoutNullable(ITypeSymbol type) =>
      type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable
        ? nullable.TypeArguments[0]
        : type;

    /// <summary>A member or parameter name as an identifier: <c>class</c> becomes <c>@class</c>.</summary>
    public static string Identifier(string name) =>
      SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None ? name : "@" + name;

    /// <summary>What follows the return type in a declaration: the method's name, or e.g. <c>operator +=</c>.</summary>
    public static string DeclaredName(IMethodSymbol method) =>
      IsInstanceOperator(method) ? method.ToDisplayString(_nameOnly) : Identifier(method.Name);

    /// <summary>C# 14 compound assignment and increment operators (<c>void operator +=(int x)</c>).</summary>
    public static bool IsInstanceOperator(ISymbol member) =>
      member is IMethodSymbol { MethodKind: MethodKind.UserDefinedOperator, IsStatic: false };

    /// <summary>
    /// Applies an instance operator to <paramref name="target"/>, as a statement. The left side of
    /// <c>+=</c> has to be a variable, and whether the checked form runs depends on the context.
    /// </summary>
    public static string OperatorStatement(string declaredName, string target, string argument)
    {
      var token = declaredName.Substring(declaredName.LastIndexOf(' ') + 1);
      var context = declaredName.Contains(" checked ") ? "checked" : "unchecked";

      return $"{{ var __w = {target}; {context} {{ __w {token} {argument}; }} }}".Replace(" ;", ";");
    }

    /// <summary>The by-ref modifier of a parameter declaration, with a trailing space, or an empty string.</summary>
    public static string Modifier(IParameterSymbol parameter) => parameter.RefKind switch
    {
      RefKind.Out => "out ",
      RefKind.Ref => "ref ",
      RefKind.In => "in ",
      RefKind.RefReadOnlyParameter => "ref readonly ",
      _ => "",
    };

    /// <summary>A parameter passed on to another method; <c>ref readonly</c> is not valid at a call site.</summary>
    public static string Argument(string modifier, string name) =>
      (modifier == "ref readonly " ? "in " : modifier) + name;

    /// <summary>The parameters of a member that is declared as is, including <c>scoped</c>.</summary>
    public static string ParameterList(ImmutableArray<IParameterSymbol> parameters) =>
      string.Join(", ", parameters.Select(p =>
      {
        // `out` is scoped by itself.
        var scoped = p.ScopedKind != ScopedKind.None && p.RefKind != RefKind.Out ? "scoped " : "";
        return $"{scoped}{Modifier(p)}{Type(p.Type)} {Identifier(p.Name)}";
      }));

    public static string ArgumentList(ImmutableArray<IParameterSymbol> parameters) =>
      string.Join(", ", parameters.Select(p => Argument(Modifier(p), Identifier(p.Name))));

    public static string AccessModifier(ISymbol symbol) => symbol.DeclaredAccessibility switch
    {
      Accessibility.Protected => "protected ",
      Accessibility.ProtectedOrInternal => "protected internal ",
      _ => "public ",
    };
  }

  /// <summary>
  /// New names for the type parameters that are in scope in a generic method: those of its containing
  /// types, then its own. A static method that declares all of them can't use the original names,
  /// because an inner type parameter may hide an outer one.
  /// </summary>
  internal sealed class TypeParameterNames
  {
    private readonly ImmutableArray<ITypeParameterSymbol> _typeParameters;

    /// <param name="definition">The original definition of the method.</param>
    public TypeParameterNames(IMethodSymbol definition)
    {
      var typeParameters = definition.TypeParameters;

      for (var type = definition.ContainingType; type is not null; type = type.ContainingType)
      {
        typeParameters = type.TypeParameters.AddRange(typeParameters);
      }

      _typeParameters = typeParameters;
    }

    public ImmutableArray<string> All => _typeParameters.Select(Of).ToImmutableArray();

    public string Constraints => SymbolText.Constraints(_typeParameters, inherited: false, this);

    public string Of(ITypeParameterSymbol typeParameter) =>
      $"__T{_typeParameters.IndexOf(typeParameter, 0, SymbolEqualityComparer.Default)}";

    public string Apply(ITypeSymbol type, SymbolDisplayFormat format) =>
      string.Concat(type.ToDisplayParts(format).Select(part => part.Symbol is ITypeParameterSymbol typeParameter ? Of(typeParameter) : part.ToString()));
  }
}
