using System;
using Assertive.Mocking;
using Xunit;
using static Assertive.DSL;
using static Assertive.Mocking.Mock;

namespace LanguageFeatures;

public union Pet(Cat, Dog, int);

public union Payment(IPet, Cat);

public interface IVet
{
  int Treat(Pet pet);
  int TreatOptional(Pet? pet);
  int TreatAll(params Pet[] pets);
  Pet Find(int id);
}

public class PetHolder(Pet pet, IVet vet)
{
  public Pet Pet => pet;
  public IVet Vet => vet;
}

public class PetAndCat(Pet pet, Cat cat)
{
  public Pet Pet => pet;
  public Cat Cat => cat;
}

public class PetClass(Pet pet)
{
  public Pet Pet => pet;
  public virtual int Count => 1;
}

public class OptionalPetClass(Pet? pet)
{
  public Pet? Pet => pet;
  public virtual int Count => 1;
}

public class PaymentClass(Payment payment)
{
  public Payment Payment => payment;
  public virtual int Count => 1;
}

public closed class Shape
{
  public virtual int Area => 1;
}

public class Square : Shape;

public interface IRefStructs<T> where T : allows ref struct
{
  int Id { get; }
  void Use(T value);
  void UseAny<TOther>(TOther value) where TOther : allows ref struct;
}

public partial class LanguageFeatureTests
{
  [Fact]
  public void Predicate_for_a_union_case_looks_at_the_case_value()
  {
    var mock = A<IVet>();
    mock.Treat(Any<Cat>(cat => cat.Name == "a")).Returns(1);
    mock.Treat(Any<int>(number => number > 3)).Returns(2);
    mock.TreatOptional(Any<Cat>(cat => cat.Name == "a")).Returns(3);
    mock.TreatAll(Any<Cat>(cat => true), Any<Dog>(dog => true)).Returns(4);
    mock.TreatAll(Any<Pet>(pet => pet is Dog)).Returns(5);

    Assert(() => mock.Treat(new Cat("a")) == 1);
    Assert(() => mock.Treat(new Cat("b")) == 0);
    Assert(() => mock.Treat(new Dog(1)) == 0);
    Assert(() => mock.Treat(4) == 2);
    Assert(() => mock.Treat(default) == 0);
    Assert(() => mock.TreatOptional(new Cat("a")) == 3);
    Assert(() => mock.TreatOptional(null) == 0);
    Assert(() => mock.TreatAll(new Cat("a"), new Dog(1)) == 4);
    Assert(() => mock.TreatAll(new Dog(1), new Cat("a")) == 0);
    Assert(() => mock.TreatAll(new Dog(1)) == 5);
    Received(() => mock.Treat(Any<Dog>(dog => dog.Age == 1)), 1.Times);
  }

  [Fact]
  public void Union_can_be_returned_and_captured()
  {
    var mock = A<IVet>();
    var pets = new Capture<Pet>();
    mock.Find(1).Returns(new Cat("a"));
    mock.Treat(Any<Pet>(pets)).Returns(1);

    mock.Treat(new Dog(3));

    Assert(() => mock.Find(1) is Cat);
    Assert(() => pets.Latest is Dog);
  }

  [Fact]
  public void Build_passes_a_case_value_for_a_union()
  {
    var cat = new Cat("a");

    var fromCase = Build<PetHolder>(cat);
    var fromDerived = Build<PetHolder>(new Kitten());
    var fromUnion = Build<PetHolder>((Pet)cat);
    var both = Build<PetAndCat>(cat, new Dog(1));
    var onlyCat = Build<PetAndCat>(cat);

    Assert(() => fromCase.Pet is Cat);
    Assert(() => fromCase.Vet != null);
    Assert(() => fromDerived.Pet is Kitten);
    Assert(() => fromUnion.Pet is Cat);
    // The parameter of the argument's own type goes first.
    Assert(() => both.Cat == cat && both.Pet is Dog);
    Assert(() => onlyCat.Cat == cat && onlyCat.Pet is null);
  }

  [Fact]
  public void Class_mock_accepts_a_case_value_for_a_union()
  {
    var fromCase = A<PetClass>(new Cat("a"));
    var fromNumber = A<PetClass>(5);
    var fromUnion = A<PetClass>((Pet)new Dog(1));
    var optional = A<OptionalPetClass>(new Dog(1));
    var overlapping = A<PaymentClass>(new Cat("a"));

    Assert(() => fromCase.Pet is Cat);
    Assert(() => fromNumber.Pet is int);
    Assert(() => fromUnion.Pet is Dog);
    Assert(() => optional.Pet is Dog);
    Assert(() => overlapping.Payment is Cat);
  }

  [Fact]
  public void Closed_class_of_the_same_assembly_can_be_mocked()
  {
    var mock = A<Shape>(m => m.Area.Returns(4));

    Assert(() => mock.Area == 4);
  }

  [Fact]
  public void Type_that_allows_ref_structs_can_be_mocked()
  {
    var mock = A<IRefStructs<ReadOnlySpan<char>>>(m => m.Id.Returns(1));

    Assert(() => mock.Id == 1);
  }
}
