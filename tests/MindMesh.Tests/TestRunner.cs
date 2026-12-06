using System.Diagnostics;

namespace MindMesh.Tests;

internal sealed class AssertionException(string message) : Exception(message);

internal static class Assert
{
    public static void True(bool condition, string? message = null)
    {
        if (!condition)
        {
            throw new AssertionException(message ?? "Expected condition to be true, but it was false.");
        }
    }

    public static void False(bool condition, string? message = null)
    {
        if (condition)
        {
            throw new AssertionException(message ?? "Expected condition to be false, but it was true.");
        }
    }

    public static void Equal<T>(T expected, T actual, string? message = null)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new AssertionException(
                message ?? $"Expected '{expected}', but got '{actual}'.");
        }
    }

    public static void NotEqual<T>(T notExpected, T actual, string? message = null)
    {
        if (EqualityComparer<T>.Default.Equals(notExpected, actual))
        {
            throw new AssertionException(
                message ?? $"Did not expect '{actual}'.");
        }
    }

    public static void Null(object? value, string? message = null)
    {
        if (value is not null)
        {
            throw new AssertionException(message ?? $"Expected null, but got '{value}'.");
        }
    }

    public static T NotNull<T>(T? value, string? message = null) where T : class
    {
        if (value is null)
        {
            throw new AssertionException(message ?? "Expected non-null value, but got null.");
        }

        return value;
    }

    public static void Close(double expected, double actual, double tolerance = 1e-6, string? message = null)
    {
        if (!double.IsFinite(actual) || Math.Abs(expected - actual) > tolerance)
        {
            throw new AssertionException(
                message ?? $"Expected {actual} to be within {tolerance} of {expected}.");
        }
    }

    public static void InRange(double actual, double min, double max, string? message = null)
    {
        if (!double.IsFinite(actual) || actual < min || actual > max)
        {
            throw new AssertionException(
                message ?? $"Expected {actual} to be within [{min}, {max}].");
        }
    }

    public static void Contains(string expectedSubstring, string actual, string? message = null)
    {
        if (!actual.Contains(expectedSubstring, StringComparison.Ordinal))
        {
            throw new AssertionException(
                message ?? $"Expected string to contain '{expectedSubstring}'.");
        }
    }

    public static void DoesNotContain(string unexpectedSubstring, string actual, string? message = null)
    {
        if (actual.Contains(unexpectedSubstring, StringComparison.Ordinal))
        {
            throw new AssertionException(
                message ?? $"Did not expect string to contain '{unexpectedSubstring}'.");
        }
    }

    public static void Throws<TException>(Action action, string? message = null)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }
        catch (Exception ex)
        {
            throw new AssertionException(
                message ?? $"Expected {typeof(TException).Name}, but threw {ex.GetType().Name}: {ex.Message}");
        }

        throw new AssertionException(
            message ?? $"Expected {typeof(TException).Name}, but no exception was thrown.");
    }
}

internal sealed record TestCase(string Suite, string Name, Action Execute);

internal static class TestRunner
{
    public static int RunAll(IReadOnlyList<TestCase> tests)
    {
        var totalWatch = Stopwatch.StartNew();
        var passed = 0;
        var failed = new List<(TestCase Test, Exception Error)>();

        Console.WriteLine($"Running {tests.Count} MindMesh.Core tests...");
        Console.WriteLine(new string('-', 64));

        string? currentSuite = null;
        foreach (var test in tests)
        {
            if (!string.Equals(currentSuite, test.Suite, StringComparison.Ordinal))
            {
                currentSuite = test.Suite;
                Console.WriteLine($"[{currentSuite}]");
            }

            var sw = Stopwatch.StartNew();
            try
            {
                test.Execute();
                sw.Stop();
                passed++;
                Console.WriteLine($"  PASS  {test.Name} ({sw.ElapsedMilliseconds} ms)");
            }
            catch (Exception ex)
            {
                sw.Stop();
                failed.Add((test, ex));
                Console.WriteLine($"  FAIL  {test.Name} ({sw.ElapsedMilliseconds} ms)");
                Console.WriteLine($"        {ex.Message}");
            }
        }

        totalWatch.Stop();
        Console.WriteLine(new string('-', 64));
        Console.WriteLine(
            $"Summary: {passed}/{tests.Count} passed, {failed.Count} failed ({totalWatch.ElapsedMilliseconds} ms)");

        return failed.Count == 0 ? 0 : 1;
    }
}
