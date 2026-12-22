using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Assertive.Test.Generators.FailureReports;

namespace Assertive.Test.Generators.LanguageFeatures
{
  using Assert = Xunit.Assert;
  using AssertiveAssert = Assertive.Assert;

  public record Cat(string Name);

  public record Dog(int Age);

  public record Holder(object? Value);

  public record Escaped(int @class);

  public readonly record struct Point(int X, int Y);

  public record Shape(Point Origin, Point? Center);

  public delegate bool Parser(string text, out int result);

  /// <summary>
  /// Source forms that can't be pasted into the generated file as written. That this file
  /// compiles is half of the test: each of these used to break the build of the test project.
  /// </summary>
  public class LanguageFeatureTests
  {
    private const int Six = 6;

    private int _secret = 1;

    private class Hidden
    {
      public int Number = 1;
      public int[] Numbers = [1];
    }

    private class WithFieldKeyword
    {
      public int Number
      {
        get
        {
          AssertFails(() => AssertiveAssert.That(() => field == 3), "field: 3", "field: 0");
          AssertFails(() => AssertiveAssert.That(() => Math.Abs(field) == 3), "Math.Abs(field): 3", "Math.Abs(field): 0");
          return field;
        }
        set;
      }

      public string Text
      {
        get
        {
          var one = 1;
          AssertFails(() => AssertiveAssert.That(() => one == 1 && field == "b"), "field: \"b\"", "field: \"a\"");
          AssertFails(() => AssertiveAssert.That(() => field is { Length: 3 }), "field.Length: 3", "field.Length: 1");
          return field;
        }
        set;
      } = "a";

      public static int Shared
      {
        get
        {
          AssertFails(() => AssertiveAssert.That(() => field == 3), "field: 3", "field: 0");
          return field;
        }
        set;
      }
    }

    internal static int Parse(string text, Parser parser) => parser(text, out var result) ? result : -1;

    internal static int Configure(Action<List<int>> configure)
    {
      var list = new List<int> { 1 };
      configure(list);
      return list.Count;
    }

    [Fact]
    public void Field_keyword()
    {
      _ = new WithFieldKeyword().Number;
      _ = new WithFieldKeyword().Text;
      _ = WithFieldKeyword.Shared;
    }

    [Fact]
    public void Spans()
    {
      var text = "abc";
      var array = new[] { 1, 2 };

      AssertFails(() => AssertiveAssert.That(() => text.AsSpan().Length == 9),
        "text.AsSpan() should have a Length equal to 9.", "Length: 3.");
      AssertFails(() => AssertiveAssert.That(() => array.AsSpan()[1] == 9), "array.AsSpan()[1]: 9", "array.AsSpan()[1]: 2");
      AssertFailsDegraded(() => AssertiveAssert.That(() => text.AsSpan().SequenceEqual("abd")), "text.AsSpan().SequenceEqual(\"abd\")");
    }

    [Fact]
    public void Lambdas()
    {
      var list = new List<int> { 1 };

      AssertFails(() => AssertiveAssert.That(() => Parse("5", (string s, out int r) => int.TryParse(s, out r)) == 6),
        "Parse(\"5\", (string s, out int r) => int.TryParse(s, out r)): 6", "Parse(\"5\", (string s, out int r) => int.TryParse(s, out r)): 5");
      AssertFails(() => AssertiveAssert.That(() => LanguageFeatureTests.Parse("5", (s, out r) => int.TryParse(s, out r)) == 6),
        "LanguageFeatureTests.Parse(\"5\", (s, out r) => int.TryParse(s, out r)): 6",
        "LanguageFeatureTests.Parse(\"5\", (s, out r) => int.TryParse(s, out r)): 5");
      AssertFails(() => AssertiveAssert.That(() => LanguageFeatureTests.Configure(l => l.Clear()) == 6),
        "LanguageFeatureTests.Configure(l => l.Clear()): 6", "LanguageFeatureTests.Configure(l => l.Clear()): 0");
      AssertFails(() => AssertiveAssert.That(() => list.Sum(i => Math.Abs(i++)) == 6),
        "list.Sum(i => Math.Abs(i++)): 6", "list.Sum(i => Math.Abs(i++)): 1");
    }

    [Fact]
    public void Var_inside_statement_bodies()
    {
      int Local(int value)
      {
        var next = value + 1;
        return next;
      }

      AssertFails(() => AssertiveAssert.That(() => Local(1) == 6), "Local(1): 6", "Local(1): 2");
      AssertFails(() => AssertiveAssert.That(() => Math.Abs(new Func<int>(() => { var sum = 0; foreach (var i in new[] { 1, 2 }) { sum += i; } return sum; })()) == 6),
        "Math.Abs(new Func<int>(() => { var sum = 0; foreach (var i in new[] { 1, 2 }) { sum += i; } return sum; })()): 6",
        "Math.Abs(new Func<int>(() => { var sum = 0; foreach (var i in new[] { 1, 2 }) { sum += i; } return sum; })()): 3");
    }

    [Fact]
    public void Negated_type_patterns()
    {
      object value = new Cat("x");
      var one = 1;

      AssertFailsDegraded(() => AssertiveAssert.That(() => value is not Cat), "value is not Cat");
      AssertFailsDegraded(() => AssertiveAssert.That(() => value is not LanguageFeatures.Cat), "value is not LanguageFeatures.Cat");
      AssertFailsDegraded(() => AssertiveAssert.That(() => one == 1 && value is not Cat), "value is not Cat");
      AssertFailsDegraded(() => AssertiveAssert.That(() => value is not null and Dog), "value is not null and Dog");
      AssertiveAssert.That(() => value is not Dog);
    }

    [Fact]
    public void Patterns_over_object()
    {
      object value = 5;
      var holder = new Holder(5);
      var array = new object[] { 1, "b" };

      AssertFails(() => AssertiveAssert.That(() => value is > 6 and < 9), "value should be greater than 6.", "value: 5.");
      AssertFails(() => AssertiveAssert.That(() => holder is { Value: 6 }), "holder.Value: 6", "holder.Value: 5");
      AssertFails(() => AssertiveAssert.That(() => new Escaped(1) is { @class: 5 }), "new Escaped(1).class: 5", "new Escaped(1).class: 1");
      AssertFails(() => AssertiveAssert.That(() => array is [1, "c"]), "array[1]: \"c\"", "array[1]: \"b\"");
      AssertFailsDegraded(() => AssertiveAssert.That(() => holder is { Value: Cat }), "holder is { Value: Cat }");
    }

    [Fact]
    public void Patterns_over_structs()
    {
      var shape = new Shape(new Point(1, 2), new Point(3, 4));
      Point? point = new Point(1, 2);
      Point? none = null;

      AssertFails(() => AssertiveAssert.That(() => shape is { Origin: { X: 5 } }), "shape.Origin.X: 5", "shape.Origin.X: 1");
      AssertFails(() => AssertiveAssert.That(() => shape is { Center: { X: 5 } }), "shape.Center.X: 5", "shape.Center.X: 3");
      AssertFails(() => AssertiveAssert.That(() => point is { X: 5 }), "point.X: 5", "point.X: 1");
      AssertFails(() => AssertiveAssert.That(() => none is { X: 0 }), "none should not be null.", "null");
    }

    [Fact]
    public void Null_pattern_subjects_are_reported_as_null()
    {
      string? text = null;
      int[]? array = null;

      AssertFails(() => AssertiveAssert.That(() => text is { Length: 5 }), "text should not be null.", "null");
      AssertFails(() => AssertiveAssert.That(() => array is [1]), "array should not be null.", "null");
    }

    [Fact]
    public void Patterns_over_members_the_generated_code_cannot_name()
    {
      var hidden = new Hidden();
      var self = this;
      LanguageFeatureTests? maybe = this;
      var holder = new Holder(5);
      object text = "abc";
      var anonymous = new { Number = 1 };

      AssertFails(() => AssertiveAssert.That(() => hidden.Numbers is [2]), "hidden.Numbers[0]: 2", "hidden.Numbers[0]: 1");
      AssertFails(() => AssertiveAssert.That(() => holder is { Value: Six }), "holder.Value: 6", "holder.Value: 5");
      AssertFails(() => AssertiveAssert.That(() => (string)text is { Length: 2 }), "(string)text.Length: 2", "(string)text.Length: 3");
      AssertFailsDegraded(() => AssertiveAssert.That(() => hidden is { Number: 5 }), "hidden is { Number: 5 }");
      AssertFailsDegraded(() => AssertiveAssert.That(() => self is { _secret: 5 }), "self is { _secret: 5 }");
      AssertFailsDegraded(() => AssertiveAssert.That(() => anonymous is { Number: 5 }), "anonymous is { Number: 5 }");
      AssertFailsDegraded(() => AssertiveAssert.That(() => maybe?._secret == 5), "maybe?._secret == 5");
    }
  }

#if NET11_0_OR_GREATER
  public union Pet(Cat, Dog);

  public union Number(int, string);

  public record NumberHolder(Number Number);

  /// <summary>C# 15 unions: patterns apply to the case value, so that is what gets reported.</summary>
  public class UnionTests
  {
    [Fact]
    public void Type_patterns()
    {
      Pet pet = new Cat("x");

      AssertFails(() => AssertiveAssert.That(() => pet is Dog), "pet should be of type Dog.", "Type: Cat.");
      AssertFails(() => AssertiveAssert.That(() => pet is Cat { Name: "y" }), "pet.Name: \"y\"", "pet.Name: \"x\"");
      AssertFailsDegraded(() => AssertiveAssert.That(() => pet is not Cat), "pet is not Cat");
    }

    [Fact]
    public void Value_patterns()
    {
      Number number = 5;
      Number? maybe = number;
      Number empty = default;
      var holder = new NumberHolder(5);
      var array = new Number[] { 1, "b" };

      AssertFails(() => AssertiveAssert.That(() => number is 6), "number: 6", "number: 5");
      AssertFails(() => AssertiveAssert.That(() => maybe is 6), "maybe: 6", "maybe: 5");
      AssertFails(() => AssertiveAssert.That(() => number is > 6), "number should be greater than 6.", "number: 5.");
      AssertFails(() => AssertiveAssert.That(() => number is > 1 and < 4), "number should be less than 4.", "number: 5.");
      AssertFails(() => AssertiveAssert.That(() => number is null), "number should be null.", "5");
      AssertFails(() => AssertiveAssert.That(() => empty is not null), "empty should not be null.", "null");
      AssertFails(() => AssertiveAssert.That(() => holder is { Number: 6 }), "holder.Number: 6", "holder.Number: 5");
      AssertFails(() => AssertiveAssert.That(() => holder is { Number: null }), "holder.Number should be null.", "5");
      AssertFails(() => AssertiveAssert.That(() => array is [1, "c"]), "array[1]: \"c\"", "array[1]: \"b\"");
    }
  }
#endif
}
