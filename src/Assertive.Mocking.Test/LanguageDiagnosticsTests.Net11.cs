using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;
using static Assertive.DSL;

namespace LanguageFeatures;

public partial class LanguageDiagnosticsTests
{
  [Fact]
  public void Closed_class_of_another_assembly_cannot_be_mocked()
  {
    var library = Library(
      "public closed class Shape { public virtual int Area => 1; } public class Square : Shape; public interface IFactory { Shape Get(); }");

    var diagnostics = Run("A<Shape>();", library).Diagnostics;
    var (returned, errors) = Run("A<IFactory>();", library);

    Assert(() => diagnostics.Single().Id == "MOCK001" && diagnostics.Single().GetMessage(null).Contains("closed class"));
    Assert(() => returned.Count == 0);
    Assert(() => errors.Count == 0);
  }

  [Fact]
  public void Instance_operators_need_a_language_version_that_has_them()
  {
    var library = Library("public interface ICounter { void operator +=(int amount); }");

    var diagnostics = Run("A<ICounter>();", library, languageVersion: LanguageVersion.CSharp13).Diagnostics;
    var (supported, errors) = Run("A<ICounter>();", library, languageVersion: LanguageVersion.CSharp14);

    Assert(() => diagnostics.Single().Id == "MOCK001" && diagnostics.Single().GetMessage(null).Contains("operator +="));
    Assert(() => supported.Count == 0);
    Assert(() => errors.Count == 0);
  }
}
