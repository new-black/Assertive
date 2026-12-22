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

    /// <summary>
    /// The type as it can be written after <c>is</c> and in <c>typeof</c>: <c>(int, string)</c> would be
    /// read as a positional pattern there, and neither <c>int?</c> nor <c>dynamic</c> is allowed.
    /// </summary>
    public static string Pattern(ITypeSymbol type)
    {
      type = WithoutNullable(type);

      return type.TypeKind == TypeKind.Dynamic ? "object" : type.ToDisplayString(_patternFormat);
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
    public static string ParameterList(System.Collections.Immutable.ImmutableArray<IParameterSymbol> parameters) =>
      string.Join(", ", parameters.Select(p =>
      {
        // `out` is scoped by itself.
        var scoped = p.ScopedKind != ScopedKind.None && p.RefKind != RefKind.Out ? "scoped " : "";
        return $"{scoped}{Modifier(p)}{Type(p.Type)} {Identifier(p.Name)}";
      }));

    public static string ArgumentList(System.Collections.Immutable.ImmutableArray<IParameterSymbol> parameters) =>
      string.Join(", ", parameters.Select(p => Argument(Modifier(p), Identifier(p.Name))));

    public static string AccessModifier(ISymbol symbol) => symbol.DeclaredAccessibility switch
    {
      Accessibility.Protected => "protected ",
      Accessibility.ProtectedOrInternal => "protected internal ",
      _ => "public ",
    };
  }
}
