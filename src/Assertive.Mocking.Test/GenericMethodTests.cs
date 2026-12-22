using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Assertive.Mocking;
using Xunit;
using static Assertive.DSL;
using static Assertive.Mocking.Mock;

public interface IStored
{
  int Id { get; }
}

public class StoredOrder : IStored
{
  public int Id { get; init; }
}

public class StoredInvoice : IStored
{
  public int Id { get; init; }
}

public enum StoreMode
{
  None,
  Eager,
}

public interface IStoreSession
{
  string Name { get; }
}

public interface IBox<T>
{
  T Value { get; }
}

public interface IGenericStore
{
  void Save<T>(T item) where T : class, IStored;
  void Track<T>(T item, StoreMode mode = StoreMode.None) where T : IStored;
  T Get<T>(int id);
  T? Find<T>(int id) where T : struct;
  Task<T> GetAsync<T>(int id);
  ValueTask<T> GetValueAsync<T>(int id);
  Task FlushAsync<T>();
  List<T> List<T>();
  T[] Array<T>();
  IEnumerable<T> Where<T>(Func<T, bool> filter);
  bool TryGet<T>(string key, out T value);
  bool Has<T>(T item, params string[] names);
  int Count<T>(params T[] items);
  TResult Map<TSource, TResult>(TSource source, int depth);
  IStoreSession Session<T>();
  IBox<T[]> Box<T>();
  string Get(int id);
}

public class GenericMethodTests : MockingTestBase
{
  private class PrivateEntity : IStored
  {
    public int Id { get; init; }
  }

  // ── Not arranged ──────────────────────────────────────────────────────────

  [Fact]
  public async Task Unarranged_calls_return_the_usual_defaults()
  {
    var store = A<IGenericStore>();

    store.Save(new StoredOrder());

    Assert(() => store.Get<StoredOrder>(1) == null);
    Assert(() => store.Get<int>(1) == 0);
    Assert(() => store.Find<int>(1) == null);
    Assert(() => store.List<int>().Count == 0);
    Assert(() => store.Array<int>().Length == 0);
    Assert(() => !store.Where<int>(x => x > 1).Any());
    Assert(() => store.Session<int>() != null);
    // The mock class can only be generated for a type that is known up front.
    Assert(() => store.Box<int>() == null);

    await store.FlushAsync<int>();
    var fromTask = await store.GetAsync<int>(1);
    var fromValueTask = await store.GetValueAsync<string>(1);

    Assert(() => fromTask == 0 && fromValueTask == null);
  }

  [Fact]
  public void Unarranged_child_mocks_are_kept_per_type_argument()
  {
    var store = A<IGenericStore>();

    Assert(() => ReferenceEquals(store.Session<int>(), store.Session<int>()));
    Assert(() => !ReferenceEquals(store.Session<int>(), store.Session<string>()));
  }

  // ── Arranging ─────────────────────────────────────────────────────────────

  [Fact]
  public void Type_arguments_are_arranged_separately()
  {
    var order = new StoredOrder();
    var invoice = new StoredInvoice();

    var store = A<IGenericStore>(s =>
    {
      s.Get<StoredOrder>(1).Returns(order);
      s.Get<StoredInvoice>(1).Returns(invoice);
      s.Get(1).Returns("not generic");
    });

    Assert(() => store.Get<StoredOrder>(1) == order);
    Assert(() => store.Get<StoredInvoice>(1) == invoice);
    Assert(() => store.Get(1) == "not generic");
    Assert(() => store.Get<StoredOrder>(2) == null);
    Assert(() => store.Get<IStored>(1) == null);
  }

  [Fact]
  public async Task Arrangement_after_creation_supports_every_return_shape()
  {
    var store = A<IGenericStore>();

    store.Find<int>(1).Returns(5);
    store.GetAsync<int>(1).Returns(6);
    store.GetValueAsync<int>(Any<int>()).Returns(7);
    store.List<int>().Returns(new List<int> { 8 });
    store.Get<int>(1).ReturnsSequentially(1, 2);
    store.Get<string>(Any<int>()).Returns((int id) => $"#{id}");
    store.Map<int, string>(3, 1).Returns("three");

    var fromTask = await store.GetAsync<int>(1);
    var fromValueTask = await store.GetValueAsync<int>(9);
    var sequence = new[] { store.Get<int>(1), store.Get<int>(1), store.Get<int>(1) };

    Assert(() => store.Find<int>(1) == 5);
    Assert(() => fromTask == 6 && fromValueTask == 7);
    Assert(() => store.List<int>().Single() == 8);
    Assert(() => sequence.SequenceEqual(new[] { 1, 2, 2 }));
    Assert(() => store.Get<string>(4) == "#4");
    Assert(() => store.Map<int, string>(3, 1) == "three");
    Assert(() => store.Map<int, object>(3, 1) == null);
  }

  [Fact]
  public async Task Throws_surfaces_like_it_does_for_other_methods()
  {
    var store = A<IGenericStore>();

    store.Get<int>(1).Throws(new InvalidOperationException("sync"));
    store.GetAsync<int>(1).Throws(new InvalidOperationException("async"));
    When(() => store.Save(Any<StoredOrder>())).Throws(new InvalidOperationException("void"));

    var task = store.GetAsync<int>(1);

    await Throws<InvalidOperationException>(() => task);
    Throws<InvalidOperationException>(() => store.Get<int>(1));
    Throws<InvalidOperationException>(() => store.Save(new StoredOrder()));

    store.Save(new StoredInvoice());
  }

  [Fact]
  public void Out_parameters_can_be_arranged()
  {
    var store = A<IGenericStore>(s => s.TryGet<int>("a", out _).ReturnsWithOuts(true, 5));

    var found = store.TryGet<int>("a", out var number);
    var foundText = store.TryGet<string>("a", out var text);

    Assert(() => found && number == 5);
    Assert(() => !foundText && text == null);
  }

  [Fact]
  public void Entire_method_can_be_arranged_with_explicit_type_arguments()
  {
    var store = A<IGenericStore>();
    var saved = new List<StoredOrder>();

    Any<StoredOrder>(store.Save<StoredOrder>).Does(saved.Add);
    Any<int, int>(store.Get<int>).Returns(5);

    store.Save(new StoredOrder { Id = 3 });
    store.Save(new StoredInvoice { Id = 4 });

    Assert(() => saved.Single().Id == 3);
    Assert(() => store.Get<int>(8) == 5);
    Assert(() => store.Get<long>(8) == 0);
  }

  [Fact]
  public void Return_type_with_the_type_parameter_can_be_arranged_with_a_mock()
  {
    var box = A<IBox<int[]>>(b => b.Value.Returns(new[] { 1 }));
    var store = A<IGenericStore>(s => s.Box<int>().Returns(box));

    Assert(() => store.Box<int>().Value.Single() == 1);
    Assert(() => store.Box<long>() == null);
  }

  [Fact]
  public void Types_with_the_same_name_are_told_apart()
  {
    var store = A<IGenericStore>();

    store.Get<StoredOrder>(1).Returns(new StoredOrder());

    Assert(() => store.Get<OtherNamespace.StoredOrder>(1) == null);
    DidNotReceive(() => store.Get<List<StoredOrder>>(1));
    Received(() => store.Get<OtherNamespace.StoredOrder>(1), Times.Once);
    DidNotReceive(() => store.Get<StoredOrder>(1));
  }

  [Fact]
  public void Null_conditional_call_can_be_arranged_with_a_matcher()
  {
    IGenericStore? store = A<IGenericStore>();

    store?.Get<string>(Any<int>(id => id > 1)).Returns("text");

    Assert(() => store!.Get<string>(2) == "text" && store.Get<string>(1) == null);
  }

  // ── Matchers ──────────────────────────────────────────────────────────────

  [Fact]
  public void Matchers_are_supported()
  {
    var store = A<IGenericStore>();
    var captured = new Capture<StoredOrder>();

    store.Has(Any<StoredOrder>(o => o.Id > 3)).Returns(true);
    store.Has(Any<StoredInvoice>(), "a", Any<string>()).Returns(true);
    store.Count(1, Any<int>()).Returns(2);
    store.Has<IStored>(Any<PrivateEntity>(p => p.Id == 1)).Returns(true);
    When(() => store.Save(Any(captured))).Does(_ => { });

    store.Save(new StoredOrder { Id = 7 });

    Assert(() => store.Has(new StoredOrder { Id = 4 }) && !store.Has(new StoredOrder { Id = 3 }));
    Assert(() => store.Has(new StoredInvoice(), "a", "b") && !store.Has(new StoredInvoice(), "b", "b"));
    Assert(() => store.Count(1, 5) == 2 && store.Count(2, 5) == 0 && store.Count(1L, 5L) == 0);
    Assert(() => store.Has<IStored>(new PrivateEntity { Id = 1 }) && !store.Has<IStored>(new StoredOrder { Id = 1 }));
    Assert(() => captured.Latest.Id == 7);
  }

  [Fact]
  public void Type_arguments_may_be_inaccessible_to_generated_code()
  {
    var store = A<IGenericStore>();
    var anonymous = new { Id = 5 };

    store.Get<PrivateEntity>(Any<int>()).Returns(new PrivateEntity { Id = 2 });
    ArrangeLike(store, anonymous);

    store.Save(new PrivateEntity { Id = 3 });

    Received(() => store.Save(Any<PrivateEntity>(p => p.Id == 3)));
    Assert(() => store.Get<PrivateEntity>(9).Id == 2);
    Assert(() => GetLike(store, anonymous).Id == 5);
  }

  private static void ArrangeLike<T>(IGenericStore store, T value) => store.Get<T>(Any<int>()).Returns(value);

  private static T GetLike<T>(IGenericStore store, T _) => store.Get<T>(1);

  [Fact]
  public void Call_on_a_real_object_in_an_arrangement_still_runs()
  {
    IGenericEchoer real = new GenericEchoer();
    var store = A<IGenericStore>();

    Setup(store, s =>
    {
      real.Echo(Any<string>(x => x == "never"));
      s.Get<string>(Any<int>(x => x == real.Echo(1))).Returns("one");
    });

    Assert(() => store.Get<string>(1) == "one" && store.Get<string>(2) == null);
    Assert(() => ((GenericEchoer)real).Types.SequenceEqual(new[] { typeof(string), typeof(int), typeof(int) }));
  }

  // ── Verifying ─────────────────────────────────────────────────────────────

  [Fact]
  public void Type_arguments_are_verified_separately()
  {
    var store = A<IGenericStore>();
    var order = new StoredOrder { Id = 1 };

    store.Save(order);
    store.Track(order);
    store.Track<IStored>(order);

    Received(() => store.Save(order), Times.Once);
    Received(() => store.Save(Any<StoredOrder>()), Times.Once);
    DidNotReceive(() => store.Save(Any<StoredInvoice>()));
    Received(() => store.Track(order), Times.Once);
    Received(() => store.Track(Any<IStored>()), Times.Once);
    DidNotReceive(() => store.Track(order, StoreMode.Eager));

    InOrder(store, s =>
    {
      s.Save(order);
      s.Track<IStored>(order);
    });
    Throws<Exception>(() => InOrder(store, s =>
    {
      s.Track<IStored>(order);
      s.Track(order);
    }));
  }

  [Fact]
  public void Failure_shows_the_type_arguments()
  {
    var store = A<IGenericStore>();

    store.Get<List<StoredInvoice>>(1);

    ShouldFail(() => Received(() => store.Get<StoredOrder>(1)));
    ShouldFail(() => VerifyNoOtherCalls(store));
  }

  [Fact]
  public void VerifyNoOtherCalls_tells_type_arguments_apart()
  {
    var store = A<IGenericStore>(s => s.Get<int>(1).Returns(1));

    store.Get<int>(1);
    VerifyNoOtherCalls(store);

    store.Get<long>(1);
    Throws<Exception>(() => VerifyNoOtherCalls(store));
  }

  // ── Strict mocks ──────────────────────────────────────────────────────────

  [Fact]
  public void Strict_mock_only_accepts_the_arranged_type_arguments()
  {
    var store = A<IGenericStore>(MockMode.Strict);

    store.Get<int>(1).Returns(5);
    When(() => store.Save(Any<StoredOrder>())).Does(_ => { });

    store.Save(new StoredOrder());

    Assert(() => store.Get<int>(1) == 5);

    var exception = Throws<StrictMockException>(() => store.Save(new StoredInvoice()));

    Assert(() => exception.Message.Contains("Save<StoredInvoice>("));
    Assert(() => exception.Message.Contains("Arranged: Get<Int32>, Save<StoredOrder>"));
  }

  // ── Where the method is declared ──────────────────────────────────────────

  [Fact]
  public void Virtual_method_of_a_class_runs_the_base_implementation_unless_arranged()
  {
    var service = A<GenericService>();

    service.Name<int>().Returns("arranged");
    service.Create<StoredOrder>(Any<int>(id => id > 5)).Returns(new StoredOrder { Id = 100 });

    Assert(() => service.Name<int>() == "arranged");
    Assert(() => service.Name<string>() == "real String");
    Assert(() => service.Create<StoredOrder>(6).Id == 100);
    Assert(() => service.Create<StoredOrder>(5).Id == 0);
    Assert(() => service.Abstract(5) == 0);

    Received(() => service.Name<string>(), Times.Once);
  }

  [Fact]
  public void Override_may_rename_the_type_parameters()
  {
    var service = A<RenamingService>();

    service.Echo(1).Returns(2);

    Assert(() => service.Echo(1) == 2);
    Assert(() => service.Echo("a") == "a!");
  }

  [Fact]
  public void Spy_calls_the_real_method_unless_arranged()
  {
    var real = new GenericEchoer();
    var spy = Wrap<IGenericEchoer>(real);

    spy.Echo(Any<int>()).Returns(9);

    Assert(() => spy.Echo("a") == "a");
    Assert(() => spy.Echo(1) == 9);
    Assert(() => spy.Length<int>(new[] { 1, 2 }) == 2);
    Assert(() => real.Types.SequenceEqual(new[] { typeof(string) }));

    Received(() => spy.Echo("a"));
  }

  [Fact]
  public void Generic_method_of_a_generic_interface_can_be_matched()
  {
    var converter = A<GenericOwner<int>.IConverter<StoredOrder>>();

    converter.Convert<string>(Any<StoredOrder>(o => o.Id == 1), Any<int>(), "a").Returns("yes");

    Assert(() => converter.Convert(new StoredOrder { Id = 1 }, 3, "a") == "yes");
    Assert(() => converter.Convert(new StoredOrder { Id = 2 }, 3, "a") == null);
  }

  [Fact]
  public void Interfaces_may_declare_the_same_generic_method()
  {
    var both = A<IBothEchoers>();

    ((IGenericEchoer)both).Echo(1).Returns(5);

    Assert(() => ((IGenericEchoer)both).Echo(1) == 5);
    Assert(() => ((IOtherEchoer)both).Echo(1) == 0);
  }

  [Fact]
  public void Default_implementation_is_treated_like_that_of_other_methods()
  {
    var mock = A<IWithDefaults>();

    Assert(() => mock.Generic(5) == mock.Plain(5));

    mock.Generic(5).Returns(8);
    mock.Plain(5).Returns(8);

    Assert(() => mock.Generic(5) == 8 && mock.Plain(5) == 8);
  }

  [Fact]
  public void Static_and_private_interface_members_are_left_alone()
  {
    var helper = A<IWithHelpers>();

    helper.Run(1).Returns(3);

    Assert(() => helper.Run(1) == 3);
    Assert(() => IWithHelpers.Shared<int>() == "Int32");
  }
}

public interface IGenericEchoer
{
  T Echo<T>(T value);
  int Length<T>(ReadOnlySpan<T> values);
}

public interface IOtherEchoer
{
  TOther Echo<TOther>(TOther value);
}

public interface IBothEchoers : IGenericEchoer, IOtherEchoer;

public class GenericEchoer : IGenericEchoer
{
  public List<Type> Types { get; } = new();

  public T Echo<T>(T value)
  {
    Types.Add(typeof(T));
    return value;
  }

  public int Length<T>(ReadOnlySpan<T> values) => values.Length;
}

public abstract class GenericService
{
  public virtual string Name<T>() => $"real {typeof(T).Name}";
  public virtual T Create<T>(int id) where T : class, IStored, new() => new T();
  public abstract T Abstract<T>(T value) where T : struct;
}

public class NamingService
{
  public virtual T Echo<T>(T value) => value;
}

public class RenamingService : NamingService
{
  public override TValue Echo<TValue>(TValue value) => value is string text ? (TValue)(object)(text + "!") : value;
}

public static class GenericOwner<T>
{
  public interface IConverter<TItem> where TItem : class, IStored
  {
    // Hides the type parameter of the outer class.
#pragma warning disable CS0693
    T Convert<T>(TItem item, int depth, T fallback);
#pragma warning restore CS0693
  }
}

public interface IWithDefaults
{
  T Generic<T>(T value) => value;
  int Plain(int value) => value;
}

public interface IWithHelpers
{
  int Run<T>(T value);

  static string Shared<T>() => typeof(T).Name;

  private Hidden Helper<T>() => new Hidden();

  private class Hidden;
}

namespace OtherNamespace
{
  public class StoredOrder;
}
