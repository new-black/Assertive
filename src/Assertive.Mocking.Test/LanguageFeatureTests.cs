using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Assertive.Mocking;
using Xunit;
using static Assertive.DSL;
using static Assertive.Mocking.Mock;

namespace LanguageFeatures;

public interface IPet;

public record Cat(string Name) : IPet;

public record Dog(int Age) : IPet;

public interface ISpans
{
  int Id { get; }
  int Read(byte[] buffer);
  int Read(Span<byte> buffer);
  int Sum(params ReadOnlySpan<int> values);
  bool TryRead(scoped ReadOnlySpan<char> text, out int value);
  ReadOnlySpan<char> Text { get; }
  Span<int> this[int index] { get; set; }
}

public interface ISpanWithDefault
{
  int Read(byte[] buffer);
  int Read(Span<byte> buffer) => Read(buffer.ToArray());
}

public abstract class SpanReader
{
  private readonly string _text = "";

  protected SpanReader()
  {
  }

  protected SpanReader(ReadOnlySpan<char> text) => _text = text.ToString();

  public abstract Span<byte> Buffer { get; protected set; }
  public abstract int Read(Span<byte> buffer);
  public virtual int Skip(ReadOnlySpan<byte> bytes) => bytes.Length;
  public virtual int Position => _text.Length;
}

public interface ITuples
{
  (int Id, string Name) Named();
  (int, string)? Optional();
  (int, string) WithOut(out int count);
  (int Id, string Name) Property { get; }
  (int, int) this[(int, int) key] { get; }
  dynamic Anything { get; }
}

public class TupleHolder((int, string) value)
{
  public (int, string) Value => value;
  public virtual int Count => 1;
}

public interface ICounter
{
  void operator +=(int amount);
  void operator checked +=(int amount);
  void operator ++();
}

public abstract class CounterBase
{
  public int Increments { get; private set; }
  public abstract void operator +=(int amount);
  public virtual void operator ++() => Increments++;
}

public class RealCounter : ICounter
{
  public int Total { get; private set; }
  public int Checked { get; private set; }
  public void operator +=(int amount) => Total += amount;
  public void operator checked +=(int amount) => Checked += amount;
  public void operator ++() => Total++;
}

public interface IByRef
{
  int Id { get; }
  int Length(ref readonly int value);
  ref int Find(int index);
  ref readonly int First { get; }
  ref int this[int index] { get; }
  int this[in long index] { get; }
  int Overloaded(int value);
  int Overloaded(ref int value);
}

public class ByRefReader
{
  private int _value = 4;

  public virtual ref int Value => ref _value;
  public virtual int Next(ref readonly int value) => value + 1;
}

public interface IConstraints
{
  int Id { get; }
  void Copy<T>(T value) where T : unmanaged;
  void Compare<T>(T value) where T : struct, IComparable<T>;
  T Create<T>() where T : class, IDisposable, new();
}

public abstract class ConstrainedBase
{
  public abstract T Use<T>(T value) where T : IDisposable;
  public abstract T? Find<T>() where T : struct;
  public virtual int Id => 1;
}

public unsafe interface IPointers
{
  int Id { get; }
  void Fill(int* target);
  void Visit(delegate*<int, void> visitor);
}

public interface IKeywords
{
  int @event(int @in);
  string @class { get; set; }
  event Action @delegate;
  int this[int @this] { get; }
  T @new<T>(T @out);
}

public interface ICollector
{
  int List(params List<int> values);
  int Sequence(string key, params IEnumerable<int> values);
  int Array(params int[] values);
}

public interface IRepository
{
  int Count { get; }
  int Get(int id);
  T Convert<T>(int id);
  IReadOnlyList<IPet> All();
  List<int> Ids();
  int Feed(IPet pet);
  int Store(object value);
  void Save();
  int this[int index] { get; }
}

public static class RepositoryExtensions
{
  public static int GetSecond(this IRepository repository) => repository.Get(2);
  public static IPet? First(this IRepository repository) => repository.All().FirstOrDefault();
  public static void DoNothing(this IRepository repository) => _ = repository;

  extension(IRepository repository)
  {
    public bool IsEmpty => repository.Count == 0;
    public string Kind => "real";
  }
}

/// <summary>
/// Members and call sites from newer C# versions. That this file compiles is half of the test: most
/// of these types used to break the build of any project that mocked them.
/// </summary>
public partial class LanguageFeatureTests : MockingTestBase
{
  [Fact]
  public void Interface_with_span_members_can_be_mocked()
  {
    var mock = A<ISpans>();
    mock.Id.Returns(3);
    mock.Read(Any<byte[]>()).Returns(5);

    var id = mock.Id;
    var read = mock.Read(new byte[1]);

    Assert(() => id == 3);
    Assert(() => read == 5);
  }

  [Fact]
  public void Span_members_of_an_interface_throw_when_called()
  {
    var mock = A<ISpans>();

    var method = Xunit.Assert.Throws<NotSupportedException>(() => mock.Read(stackalloc byte[1]));
    var property = Xunit.Assert.Throws<NotSupportedException>(() => mock.Text.Length);

    Assert(() => method.Message == "Assertive.Mocking: ISpans.Read cannot be mocked: it has a ref struct (such as Span<T>) in its signature.");
    Assert(() => property.Message.Contains("ISpans.Text"));
  }

  [Fact]
  public void Span_member_with_a_default_body_runs_it()
  {
    var mock = A<ISpanWithDefault>();
    mock.Read(Any<byte[]>()).Returns(6);

    var read = mock.Read(stackalloc byte[3]);

    Assert(() => read == 6);
  }

  [Fact]
  public void Class_with_span_members_runs_the_ones_that_have_a_body()
  {
    var mock = A<SpanReader>();
    mock.Position.Returns(7);

    var skipped = mock.Skip([1, 2, 3]);

    Assert(() => skipped == 3);
    Assert(() => mock.Position == 7);
    Xunit.Assert.Throws<NotSupportedException>(() => mock.Read(stackalloc byte[1]));
  }

  [Fact]
  public void Framework_types_with_span_members_can_be_mocked()
  {
    var stream = A<Stream>();
    stream.CanRead.Returns(true);
    stream.Read(Any<byte[]>(), Any<int>(), Any<int>()).Returns(7);
    // Stream implements this one with the array overload.
    var read = stream.Read(stackalloc byte[9]);

    var writer = A<TextWriter>();
    writer.WriteLine("text");

    var buffer = A<IBufferWriter<byte>>();
    buffer.Advance(3);

    Assert(() => stream.CanRead);
    Assert(() => read == 7);
    Received(() => writer.WriteLine("text"));
    Received(() => buffer.Advance(3));
  }

  private class RealSpans : ISpans, ISpanWithDefault, IByRef
  {
    public int Value = 1;

    public int Id => 9;
    public int Read(byte[] buffer) => buffer.Length;
    public int Read(Span<byte> buffer) => buffer.Length * 10;
    public int Sum(params ReadOnlySpan<int> values) => values.Length;

    public bool TryRead(scoped ReadOnlySpan<char> text, out int value)
    {
      value = text.Length;
      return true;
    }

    public ReadOnlySpan<char> Text => "real";

    public Span<int> this[int index]
    {
      get => new int[index];
      set => Value = value.Length;
    }

    public int Length(ref readonly int value) => value;
    public ref int Find(int index) => ref Value;
    public ref readonly int First => ref Value;
    ref int IByRef.this[int index] => ref Value;
    public int this[in long index] => (int)index;
    public int Overloaded(int value) => 1;
    public int Overloaded(ref int value) => 2;
  }

  [Fact]
  public void Wrapper_passes_span_members_on()
  {
    var real = new RealSpans();
    var spy = Wrap<ISpans>(real);
    var withDefault = Wrap<ISpanWithDefault>(real);

    spy[0] = new int[8];
    var results = (spy.Read(stackalloc byte[2]), spy.Sum(1, 2, 3), spy.TryRead("four", out var length), length, spy.Text.ToString(), spy[5].Length);
    var notTheDefaultBody = withDefault.Read(stackalloc byte[2]);

    Assert(() => results == (20, 3, true, 4, "real", 5));
    Assert(() => real.Value == 8);
    Assert(() => notTheDefaultBody == 20);
  }

  [Fact]
  public void Wrapper_passes_by_ref_members_on()
  {
    var real = new RealSpans();
    var spy = Wrap<IByRef>(real);

    spy.Find(0) = 5;
    var first = spy.First;
    spy[0]++;
    var overload = spy.Overloaded(ref real.Value);

    Assert(() => first == 5);
    Assert(() => real.Value == 6);
    Assert(() => overload == 2);
  }

  [Fact]
  public void Tuples_can_be_returned()
  {
    var mock = A<ITuples>();
    mock.Named().Returns((1, "a"));
    mock.Optional().Returns((2, "b"));
    mock.WithOut(out _).ReturnsWithOuts((3, "c"), 30);
    mock.Property.Returns((4, "d"));
    mock[(1, 2)].Returns((5, 6));

    var withOut = mock.WithOut(out var count);

    Assert(() => mock.Named() == (1, "a"));
    Assert(() => mock.Optional() == (2, "b"));
    Assert(() => withOut == (3, "c"));
    Assert(() => count == 30);
    Assert(() => mock.Property.Name == "d");
    Assert(() => mock[(1, 2)] == (5, 6));
  }

  [Fact]
  public void Tuple_can_be_a_constructor_argument()
  {
    var mock = A<TupleHolder>((1, "a"));

    Assert(() => mock.Value == (1, "a"));
  }

  [Fact]
  public void Instance_operators_are_recorded()
  {
    var mock = A<ICounter>();

    mock += 5;
    mock++;

    Received(() => { mock += 5; });
    Received(() => { mock++; });
    DidNotReceive(() => { mock += 6; });
    DidNotReceive(() => { checked { mock += 5; } });

    ShouldFail(() => Received(() => { mock += 7; }));
  }

  [Fact]
  public void Instance_operators_can_be_arranged()
  {
    var mock = A<ICounter>(MockMode.Strict);
    When(() => { mock += 5; }).Throws(new InvalidOperationException("arranged"));

    var exception = Xunit.Assert.Throws<InvalidOperationException>(() => { mock += 5; });

    Assert(() => exception.Message == "arranged");
    Xunit.Assert.Throws<StrictMockException>(() => { mock += 6; });
  }

  [Fact]
  public void Abstract_instance_operator_is_recorded_and_a_virtual_one_runs()
  {
    var mock = A<CounterBase>();

    mock += 5;
    mock++;

    Received(() => { mock += 5; });
    Assert(() => mock.Increments == 1);
  }

  [Fact]
  public void Wrapper_passes_instance_operators_on()
  {
    var real = new RealCounter();
    var spy = Wrap<ICounter>(real);

    spy += 4;
    spy++;
    checked { spy += 3; }

    Assert(() => real.Total == 5);
    Assert(() => real.Checked == 3);
    Received(() => { spy += 4; });
  }

  [Fact]
  public void By_ref_members_do_not_prevent_mocking()
  {
    var mock = A<IByRef>();
    var value = 3;
    mock.Id.Returns(1);
    mock.Length(in value).Returns(2);
    mock.Overloaded(5).Returns(6);

    var length = mock.Length(in value);

    Assert(() => mock.Id == 1);
    Assert(() => length == 2);
    Assert(() => mock.Overloaded(5) == 6);
    Xunit.Assert.Throws<NotSupportedException>(() => { mock.Find(0) = 1; });
    Xunit.Assert.Throws<NotSupportedException>(() => mock.First);
  }

  [Fact]
  public void By_ref_members_of_a_class_run_the_real_code()
  {
    var mock = A<ByRefReader>();
    var value = 3;

    var next = mock.Next(in value);

    Assert(() => mock.Value == 4);
    Assert(() => next == 4);
  }

  [Fact]
  public void Generic_constraints_and_pointers_do_not_prevent_mocking()
  {
    var constraints = A<IConstraints>(m => m.Id.Returns(1));
    var constrainedBase = A<ConstrainedBase>(m => m.Id.Returns(2));
    var pointers = A<IPointers>(m => m.Id.Returns(3));

    Assert(() => constraints.Id == 1);
    Assert(() => constrainedBase.Id == 2);
    Assert(() => pointers.Id == 3);
  }

  [Fact]
  public void Members_and_parameters_can_be_named_after_keywords()
  {
    var mock = A<IKeywords>();
    var raised = 0;
    mock.@delegate += () => raised++;
    Any(mock.@event).Returns(1);
    mock.@event(Any<int>(x => x > 5)).Returns(2);
    mock.@class.Returns("name");

    Raise(mock, m => m.@delegate += null);

    Assert(() => mock.@event(3) == 1);
    Assert(() => mock.@event(6) == 2);
    Assert(() => mock.@class == "name");
    Assert(() => raised == 1);
  }

  [Fact]
  public void Params_collections_are_matched_by_element()
  {
    var mock = A<ICollector>();
    mock.List(1, 2).Returns(3);
    mock.List(Any<int>(x => x > 5), 9).Returns(4);
    mock.Sequence("key", 1, Any<int>()).Returns(5);
    mock.Sequence("all", Contains(7)).Returns(6);

    Assert(() => mock.List(1, 2) == 3);
    Assert(() => mock.List(2, 1) == 0);
    Assert(() => mock.List(6, 9) == 4);
    Assert(() => mock.List(6, 9, 1) == 0);
    Assert(() => mock.Sequence("key", 1, 50) == 5);
    Assert(() => mock.Sequence("key", new HashSet<int> { 1, 50 }) == 5);
    Assert(() => mock.Sequence("key", 1) == 0);
    Assert(() => mock.Sequence("all", 6, 7) == 6);
    Received(() => mock.Sequence("key", 1, Any<int>(x => x == 50)), 2.Times);
  }

  [Fact]
  public void Params_collection_can_be_an_endless_sequence()
  {
    var mock = A<ICollector>();
    mock.Sequence("key", 1, 1).Returns(5);

    var result = mock.Sequence("key", Endless());

    Assert(() => result == 0);

    static IEnumerable<int> Endless()
    {
      while (true) yield return 1;
    }
  }

  [Fact]
  public void Single_params_element_can_have_a_predicate()
  {
    var mock = A<ICollector>();
    mock.List(Any<int>(x => x > 3)).Returns(1);
    mock.Array(Any<int>(x => x > 3)).Returns(2);

    Assert(() => mock.List(4) == 1);
    Assert(() => mock.List(3) == 0);
    Assert(() => mock.Array(4) == 2);
    Assert(() => mock.Array(4, 4) == 0);
  }

  [Fact]
  public void Matchers_work_in_a_null_conditional_call()
  {
    IRepository? mock = A<IRepository>();
    mock?.Get(Any<int>(id => id > 3)).Returns(5);

    Assert(() => mock!.Get(4) == 5);
    Assert(() => mock!.Get(0) == 0);
    Received(() => mock?.Get(Any<int>(id => id == 4)));
    DidNotReceive(() => mock?.Get(Any<int>(id => id == 5)));
  }

  [Fact]
  public void Strict_mock_can_be_arranged_with_a_null_conditional_call()
  {
    IRepository? mock = A<IRepository>(MockMode.Strict);
    mock?.Get(3).Returns(5);

    Assert(() => mock!.Get(3) == 5);
  }

  [Fact]
  public void Arranging_an_extension_member_with_another_type_fails()
  {
    var mock = A<IRepository>();

    var exception = Xunit.Assert.Throws<InvalidOperationException>(() => mock.IsEmpty.Returns(false));

    Assert(() => exception.Message ==
      "Assertive.Mocking: a result of type Boolean was arranged for Count, which returns Int32. " +
      "To arrange an extension member, arrange the mock member that it calls instead.");
  }

  [Fact]
  public void Arranging_an_extension_member_that_only_its_result_shows_to_be_wrong_fails_when_called()
  {
    var mock = A<IRepository>();
    mock.First().Returns(new Cat("a"));

    var exception = Xunit.Assert.Throws<InvalidOperationException>(() => mock.All());

    Assert(() => exception.Message.Contains("a result of type Cat was arranged for All(), which returns IReadOnlyList<IPet>"));
  }

  [Fact]
  public void Arranging_an_extension_member_that_does_not_call_the_mock_fails()
  {
    Xunit.Assert.Throws<InvalidOperationException>(() => A<IRepository>(m => m.Kind.Returns("arranged")));
    // Neither may it end up on a call that has been arranged already.
    Xunit.Assert.Throws<InvalidOperationException>(() => A<IRepository>(m =>
    {
      m.Get(1).Returns(1);
      m.Kind.Returns("arranged");
    }));

    var mock = A<IRepository>();
    mock.Save();
    Xunit.Assert.Throws<InvalidOperationException>(() => When(() => mock.DoNothing()));
  }

  [Fact]
  public void Arranging_an_extension_member_that_returns_what_the_mock_returns_works()
  {
    var mock = A<IRepository>();
    mock.GetSecond().Returns(4);
    mock.IsEmpty.Throws(new InvalidOperationException("arranged"));

    var exception = Xunit.Assert.Throws<InvalidOperationException>(() => mock.IsEmpty);

    Assert(() => mock.GetSecond() == 4);
    Assert(() => mock.Get(2) == 4);
    Assert(() => exception.Message == "arranged");
  }

  [Fact]
  public void Result_that_the_member_cannot_return_is_reported()
  {
    var standalone = A<IRepository>();
    standalone.Ids().Returns(Enumerable.Range(0, 3));
    var inScope = A<IRepository>(m => m.Ids().Returns(Enumerable.Range(0, 3)));

    Xunit.Assert.Throws<InvalidOperationException>(() => standalone.Ids());
    Xunit.Assert.Throws<InvalidOperationException>(() => inScope.Ids());
  }

  private record Kitten() : Cat("kitten");

  [Fact]
  public void Predicate_for_a_derived_type_does_not_match_other_types()
  {
    var mock = A<IRepository>();
    var numbers = new Capture<int>();
    mock.Feed(Any<Cat>(cat => cat.Name == "kitten")).Returns(1);
    mock.Store(Any<int>(numbers)).Returns(2);

    Assert(() => mock.Feed(new Kitten()) == 1);
    Assert(() => mock.Feed(new Dog(1)) == 0);
    Assert(() => mock.Store(5) == 2);
    Assert(() => mock.Store("text") == 0);
    Assert(() => numbers.Values.Single() == 5);
  }
}
