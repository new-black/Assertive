using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Assertive.Test.Generators.FailureReports;

namespace Assertive.Test.Generators.ExtensionMembers
{
  using Assertive.Test.Generators.ExtensionMembers.Declarations;
  using Assert = Xunit.Assert;
  using AssertiveAssert = Assertive.Assert;

  /// <summary>
  /// C# 14 extension blocks (https://github.com/new-black/Assertive/issues/14). The extensions
  /// live in a separate namespace on purpose: the generated file doesn't import it, so every
  /// use has to be rewritten to a static call or left out — that this file compiles at all is
  /// half of what is tested here.
  /// </summary>
  public class ExtensionMemberTests
  {
    private class Hidden
    {
      public int Value = 3;
    }

    [Fact]
    public void Passing_assertion_from_the_issue()
    {
      AssertiveAssert.That(() => 1.IsOne());
    }

    [Fact]
    public void Methods()
    {
      var x = 2;

      AssertFailsDegraded(() => AssertiveAssert.That(() => x.IsOne()), "x.IsOne()");
      AssertFails(() => AssertiveAssert.That(() => x.Plus(3) == 6), "x.Plus(3): 6", "x.Plus(3): 5");
      AssertFails(() => AssertiveAssert.That(() => x.Combine(b: 1, a: 2) == 6),
        "x.Combine(b: 1, a: 2): 6", "x.Combine(b: 1, a: 2): 23");
    }

    [Fact]
    public void Properties()
    {
      var x = 2;

      AssertFails(() => AssertiveAssert.That(() => x.IsUnit), "x.IsUnit: true", "false");
      AssertFails(() => AssertiveAssert.That(() => x.Doubled == 5), "x.Doubled: 5", "x.Doubled: 4");
      AssertFails(() => AssertiveAssert.That(() => x.Plus(1).Doubled.Plus(1) == 8),
        "x.Plus(1).Doubled.Plus(1): 8", "x.Plus(1).Doubled.Plus(1): 7");
      AssertFails(() => AssertiveAssert.That(() => $"{x.Doubled}-{x.Plus(1)}" == "a"),
        "$\"{x.Doubled}-{x.Plus(1)}\": \"a\"", "$\"{x.Doubled}-{x.Plus(1)}\": \"4-3\"");
    }

    [Fact]
    public void Generic_blocks()
    {
      var list = new List<int> { 1, 2 };

      AssertFails(() => AssertiveAssert.That(() => list.Second() == 3), "list.Second(): 3", "list.Second(): 2");
      AssertFails(() => AssertiveAssert.That(() => list.FirstAs<int, long>() == 3L),
        "list.FirstAs<int, long>(): 3L", "list.FirstAs<int, long>(): 1");
      AssertFails(() => AssertiveAssert.That(() => list.Head == 3), "list.Head: 3", "list.Head: 1");
    }

    [Fact]
    public void Static_members()
    {
      AssertFails(() => AssertiveAssert.That(() => int.Make(3) == 4), "int.Make(3): 4", "int.Make(3): 3");
      AssertFails(() => AssertiveAssert.That(() => int.Magic == 4), "int.Magic: 4", "int.Magic: 42");
      AssertFails(() => AssertiveAssert.That(() => List<int>.CreateDefault() == 4),
        "List<int>.CreateDefault(): 4", "List<int>.CreateDefault(): 0");
    }

    [Fact]
    public void Property_patterns()
    {
      var number = new Number(1);

      AssertFails(() => AssertiveAssert.That(() => number is { Next: 7 }), "number.Next: 7", "number.Next: 2");
      AssertFails(() => AssertiveAssert.That(() => number is { Self: { Next: 7 } }),
        "number.Self.Next: 7", "number.Self.Next: 2");
      AssertFailsDegraded(() => AssertiveAssert.That(() => number is { Self.Next: 7 }), "number is { Self.Next: 7 }");
    }

    [Fact]
    public void Receivers_that_are_read_reflectively()
    {
      var hidden = new Hidden();

      AssertFails(() => AssertiveAssert.That(() => hidden.Value.Plus(1) == 9),
        "hidden.Value.Plus(1): 9", "hidden.Value.Plus(1): 4");
      AssertFails(() => AssertiveAssert.That(() => hidden.Value.Doubled == 9),
        "hidden.Value.Doubled: 9", "hidden.Value.Doubled: 6");
    }

    [Fact]
    public void Inside_lambdas_and_local_functions()
    {
      var x = 2;
      var list = new List<int> { 1, 2 };

      int Local(int value) => value.Plus(1).Doubled;

      AssertFails(() => AssertiveAssert.That(() => list.All(i => i.IsOne())),
        "All items of list should match the filter i.IsOne()", "This item did not: \n2");
      AssertFails(() => AssertiveAssert.That(() => Local(x) == 4), "Local(x): 4", "Local(x): 6");
    }

    [Fact]
    public void Null_receiver_is_not_blamed_for_an_exception_thrown_by_the_extension()
    {
      string? text = null;

      var method = Assert.ThrowsAny<Exception>(() => AssertiveAssert.That(() => text.Size() == 4));
      var property = Assert.ThrowsAny<Exception>(() => AssertiveAssert.That(() => text.Extent == 4));

      Assert.DoesNotContain("on text which was null", StripAnsi(method.Message));
      Assert.DoesNotContain("on text which was null", StripAnsi(property.Message));
    }

    [Fact]
    public void Forms_without_a_static_equivalent_degrade()
    {
      var x = 2;
      string? text = null;
      var list = new List<int> { 1, 2 };
      var one = new Number(1);
      var two = new Number(2);

      AssertFailsDegraded(() => AssertiveAssert.That(() => text?.Size() == 4), "text?.Size() == 4");
      AssertFailsDegraded(() => AssertiveAssert.That(() => text?.Extent == 4), "text?.Extent == 4");
      AssertFailsDegraded(() => AssertiveAssert.That(() => (one + two).Value == 9), "(one + two).Value == 9");
      AssertFailsDegraded(() => AssertiveAssert.That(() => list.Any(list.Has) == false), "list.Any(list.Has) == false");
      AssertFailsDegraded(() => AssertiveAssert.That(() => list.Any(list.ClassicHas) == false), "list.Any(list.ClassicHas) == false");

      AssertFailsDegraded(() => AssertiveAssert.That(() => x.Increment() == 99), "x.Increment() == 99");
      Assert.Equal(3, x); // evaluated once: reporting must not mutate the receiver again
    }

    [Fact]
    public void Extensions_the_language_calls_implicitly_degrade()
    {
      var x = 1;
      var pair = new Pair();

      AssertFailsDegraded(() => AssertiveAssert.That(() => new Bag { 1, 2 }.Sum == 6), "new Bag { 1, 2 }.Sum == 6");
      AssertFailsDegraded(() => AssertiveAssert.That(() => Bag.SumOf([1, 2]) == 6), "Bag.SumOf([1, 2]) == 6");
      AssertFailsDegraded(() => AssertiveAssert.That(() => x == 1 && pair is (1, 2)), "pair is (1, 2)");
      AssertFailsDegraded(() => AssertiveAssert.That(() => Call(() => { var (a, b) = pair; return a + b; }) == 6), "Call(");
      AssertFailsDegraded(() => AssertiveAssert.That(() => Call(() => { foreach (var i in pair) { return i; } return 0; }) == 6), "Call(");
    }

    internal static int Call(Func<int> function) => function();

#if NET11_0_OR_GREATER
    [Fact]
    public void Indexers_degrade()
    {
      var number = new Number(1);

      AssertFailsDegraded(() => AssertiveAssert.That(() => number[1] == 6), "number[1] == 6");
      AssertFailsDegraded(() => AssertiveAssert.That(() => number?[1] == 6), "number?[1] == 6");
      AssertFailsDegraded(() => AssertiveAssert.That(() => new Number(1) { [1] = 2 }.Value == 6), "new Number(1) { [1] = 2 }.Value == 6");
    }
#endif
  }
}

namespace Assertive.Test.Generators.ExtensionMembers.Declarations
{
  public class Number(int value)
  {
    public int Value => value;
  }

  public class Pair;

  public class Bag : IEnumerable<int>
  {
    public int Sum;
    public static int SumOf(Bag bag) => bag.Sum;
    public IEnumerator<int> GetEnumerator() => Enumerable.Empty<int>().GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
  }

  public static class Extensions
  {
    public static void Add(this Bag bag, int item) => bag.Sum += item;
    public static void Deconstruct(this Pair pair, out int first, out int second) => (first, second) = (1, 3);
    public static IEnumerator<int> GetEnumerator(this Pair pair) => new List<int> { 1 }.GetEnumerator();

    public static bool ClassicHas(this List<int> list, int item) => list.Contains(item);

    extension(int value)
    {
      public bool IsOne() => value == 1;
      public int Plus(int other) => value + other;
      public int Combine(int a, int b) => value + a * 10 + b;
      public bool IsUnit => value == 1;
      public int Doubled => value * 2;
      public static int Make(int result) => result;
      public static int Magic => 42;
    }

    extension(ref int value)
    {
      public int Increment() => ++value;
    }

    extension(string? text)
    {
      public int Size() => text!.Length;
      public int Extent => text!.Length;
    }

    extension(List<int> list)
    {
      public bool Has(int item) => list.Contains(item);
    }

    extension<T>(IEnumerable<T> items)
    {
      public T Second() => items.Skip(1).First();
      public TResult FirstAs<TResult>() => (TResult)Convert.ChangeType(items.First(), typeof(TResult))!;
      public T Head => items.First();
    }

    extension<T>(List<T>)
    {
      public static T? CreateDefault() => default;
    }

    extension(Number number)
    {
      public int Next => number.Value + 1;
      public Number Self => number;
      public static Number operator +(Number left, Number right) => new(left.Value + right.Value);
#if NET11_0_OR_GREATER
      public int this[int index] { get => index; set { } }
#endif
    }
  }
}
