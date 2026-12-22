using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;
using static Assertive.DSL;

namespace LanguageFeatures;

/// <summary>What the generator reports about call sites and types that it can't support.</summary>
public partial class LanguageDiagnosticsTests
{
  private const string Usings = "using System; using Assertive.Mocking; using static Assertive.Mocking.Mock;\n";

  private const string Repository =
    """
    public interface IRepository { int Get(int id); T Convert<T>(int id); int Read(Span<byte> buffer); int this[int index] { get; set; } }
    public class Concrete { public int Get(int id) => id; }
    public static class Extensions { public static int GetTwice(this IRepository r, int id) => r.Get(id) * 2; }

    """;

  [Theory]
  [InlineData("m[Any<int>(x => x > 3)].Returns(5);")]
  [InlineData("m?[Any<int>()].Returns(5);")]
  [InlineData("When(() => m[Any<int>()] = 1).Throws(new Exception());")]
  [InlineData("Received(() => { _ = m[Any<int>()]; });")]
  public void Matcher_in_an_indexer_is_an_error(string statement)
  {
    var diagnostics = Diagnose(statement);

    Assert(() => diagnostics.Single().Id == "MOCK006" && diagnostics.Single().Severity == DiagnosticSeverity.Error);
  }

  [Theory]
  [InlineData("m.GetTwice(Any<int>()).Returns(5);", "it is an extension method")]
  [InlineData("m?.Convert<int>(Any<int>()).Returns(5);", "it is a generic method")]
  [InlineData("m.Read(default).Returns(5);", "it has a ref struct")]
  public void Arrangement_that_cannot_work_is_a_warning(string statement, string reason)
  {
    var diagnostics = Diagnose(statement);

    Assert(() => diagnostics.Single().Id == "MOCK003" && diagnostics.Single().GetMessage(null).Contains(reason));
  }

  [Fact]
  public void Null_conditional_arrangement_of_a_non_virtual_member_is_an_error()
  {
    var diagnostics = Diagnose("A<Concrete>(c => c?.Get(1).Returns(5));");

    Assert(() => diagnostics.Single().Id == "MOCK002");
  }

  [Theory]
  [InlineData("m[3].Returns(5);")]
  [InlineData("m.GetTwice(3).Returns(5);")]
  [InlineData("m.GetTwice(default).Returns(5);")]
  [InlineData("m?.Get(Any<int>()).Returns(5);")]
  public void Arrangement_that_works_is_not_reported(string statement)
  {
    var diagnostics = Diagnose(statement);

    Assert(() => diagnostics.Count == 0);
  }

  [Theory]
  [InlineData("A<IPointers>();")]
  [InlineData("Wrap<IPointers>(null!);")]
  public void Pointers_need_a_project_that_allows_unsafe_code(string statement)
  {
    var library = Library("public unsafe interface IPointers { void Fill(int* target); }");

    var diagnostics = Run(statement, library).Diagnostics;
    var (allowed, errors) = Run(statement, library, allowUnsafe: true);

    Assert(() => diagnostics.Single().Id == "MOCK001" && diagnostics.Single().GetMessage(null).Contains("AllowUnsafeBlocks"));
    Assert(() => allowed.Count == 0);
    Assert(() => errors.Count == 0);
  }

  [Fact]
  public void Returned_type_that_cannot_be_implemented_is_not_mocked()
  {
    var library = Library(
      "public unsafe interface IPointers { void Fill(int* target); } public interface IOwner { IPointers Get(); }");

    var (diagnostics, errors) = Run("A<IOwner>();", library);

    Assert(() => diagnostics.Count == 0);
    Assert(() => errors.Count == 0);
  }

  private static IReadOnlyList<Diagnostic> Diagnose(string statement) =>
    Run($"IRepository m = A<IRepository>(); {statement}", declarations: Repository).Diagnostics;

  /// <summary>Generates mocks for a statement; Errors are those of the resulting compilation.</summary>
  private static (IReadOnlyList<Diagnostic> Diagnostics, IReadOnlyList<Diagnostic> Errors) Run(
    string statement, MetadataReference? library = null, string declarations = "", bool allowUnsafe = false,
    LanguageVersion languageVersion = LanguageVersion.Default)
  {
    var options = new CSharpParseOptions(languageVersion)
      .WithFeatures([new("InterceptorsNamespaces", "Assertive.Mocking.Generated")]);
    var source = $"{Usings}class Test {{ void Run() {{ {statement} }} }}\n{declarations}";
    var references = library is null ? References() : References().Append(library);

    var compilation = CSharpCompilation.Create(
      "TestAssembly",
      [CSharpSyntaxTree.ParseText(source, options, "Test.cs", System.Text.Encoding.UTF8)],
      references,
      new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: allowUnsafe));

    CSharpGeneratorDriver
      .Create([new Assertive.Mocking.Generators.MockGenerator().AsSourceGenerator()], parseOptions: options)
      .RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);

    return (diagnostics, output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList());
  }

  private static MetadataReference Library(string source, LanguageVersion languageVersion = LanguageVersion.Default)
  {
    var compilation = CSharpCompilation.Create(
      "Library",
      [CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(languageVersion))],
      References(),
      new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));

    using var stream = new MemoryStream();
    var result = compilation.Emit(stream);

    Assert(() => result.Success);

    return MetadataReference.CreateFromImage(stream.ToArray());
  }

  private static IEnumerable<MetadataReference> References() =>
    ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
      // Its types would be ambiguous with those of the test's source.
      .Where(path => path != typeof(LanguageDiagnosticsTests).Assembly.Location)
      .Select(path => MetadataReference.CreateFromFile(path));
}
