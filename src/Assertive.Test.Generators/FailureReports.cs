using System;
using System.Text.RegularExpressions;
using Xunit;

namespace Assertive.Test.Generators
{
  /// <summary>Checks on the report of a failing assertion.</summary>
  internal static class FailureReports
  {
    public static string StripAnsi(string input) => Regex.Replace(input, @"\x1B\[[0-9;]*[A-Za-z]", "");

    public static void AssertFails(Action assertion, string expected, string actual)
    {
      var exception = Xunit.Assert.ThrowsAny<Exception>(assertion);

      Xunit.Assert.Equal(expected, StripAnsi(string.Join("\n", (string[])exception.Data["Assertive.Expected"]!)));
      Xunit.Assert.Equal(actual, StripAnsi(string.Join("\n", (string[])exception.Data["Assertive.Actual"]!)));
    }

    /// <summary>Intercepted (the source text is known), but without decomposed operands.</summary>
    public static void AssertFailsDegraded(Action assertion, string source)
    {
      var exception = Xunit.Assert.ThrowsAny<Exception>(assertion);
      var message = StripAnsi(exception.Message);

      Xunit.Assert.Contains(source, message);
      Xunit.Assert.DoesNotContain("not intercepted", message);
      Xunit.Assert.DoesNotContain("Assertion threw", message);
    }
  }
}
