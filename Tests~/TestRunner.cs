// A test is a public method without parameters in a class whose name ends in "Tests".
// Deliberately without a test framework: Unity's own compiler and runtime are all it needs.
using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace ShiroTools.Tests
{
    internal sealed class TestFailure : Exception { public TestFailure(string message) : base(message) { } }

    internal static class Expect
    {
        public static void True(bool value, string what) { if (!value) throw new TestFailure(what); }
        public static void Equal<T>(T expected, T actual, string what)
        {
            if (!Equals(expected, actual)) throw new TestFailure($"{what}: expected <{expected}>, got <{actual}>");
        }
        public static void Same(string[] expected, string[] actual, string what)
        {
            if (!expected.SequenceEqual(actual))
                throw new TestFailure($"{what}:\n    expected {string.Join(" | ", expected)}\n    got      {string.Join(" | ", actual)}");
        }
    }

    internal static class TestRunner
    {
        public static async Task<int> RunAll(string only)
        {
            int passed = 0, failed = 0;
            foreach (var type in Assembly.GetExecutingAssembly().GetTypes().Where(t => t.Name.EndsWith("Tests") && !t.IsAbstract).OrderBy(t => t.Name))
            {
                foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    string name = type.Name + "." + method.Name;
                    if (only != null && name.IndexOf(only, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    try
                    {
                        if (method.Invoke(Activator.CreateInstance(type), null) is Task task) await task;
                        passed++;
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        var cause = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                        Console.WriteLine($"FAILED {name}\n    {(cause is TestFailure ? cause.Message : cause.ToString())}");
                    }
                }
            }
            Console.WriteLine($"{passed} passed, {failed} failed");
            return failed == 0 && passed > 0 ? 0 : 1;
        }
    }
}
