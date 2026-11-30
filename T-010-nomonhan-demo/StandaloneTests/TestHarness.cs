using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;

namespace Nomonhan.Tests.Standalone
{
    [AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
    public sealed class NomonhanTestAttribute : Attribute
    {
        public string Description { get; }

        public NomonhanTestAttribute(string description = null)
        {
            Description = description;
        }
    }

    public class AssertionException : Exception
    {
        public AssertionException(string message) : base(message) { }
    }

    public static class Assert
    {
        public static void AreEqual<T>(T expected, T actual, string message = null)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                string msg = string.Format("Assert.AreEqual failed. Expected: <{0}>, Actual: <{1}>. {2}",
                    expected, actual, message ?? string.Empty);
                throw new AssertionException(msg.Trim());
            }
        }

        public static void AreEqual(float expected, float actual, float delta, string message = null)
        {
            if (Math.Abs(expected - actual) > delta)
            {
                string msg = string.Format("Assert.AreEqual (float) failed. Expected: <{0}> +/- {1}, Actual: <{2}>. {3}",
                    expected, delta, actual, message ?? string.Empty);
                throw new AssertionException(msg.Trim());
            }
        }

        public static void AreEqual(double expected, double actual, double delta, string message = null)
        {
            if (Math.Abs(expected - actual) > delta)
            {
                string msg = string.Format("Assert.AreEqual (double) failed. Expected: <{0}> +/- {1}, Actual: <{2}>. {3}",
                    expected, delta, actual, message ?? string.Empty);
                throw new AssertionException(msg.Trim());
            }
        }

        public static void AreNotEqual<T>(T expected, T actual, string message = null)
        {
            if (EqualityComparer<T>.Default.Equals(expected, actual))
            {
                string msg = string.Format("Assert.AreNotEqual failed. Both were: <{0}>. {1}",
                    actual, message ?? string.Empty);
                throw new AssertionException(msg.Trim());
            }
        }

        public static void IsTrue(bool condition, string message = null)
        {
            if (!condition)
            {
                string msg = string.Format("Assert.IsTrue failed. {0}", message ?? string.Empty);
                throw new AssertionException(msg.Trim());
            }
        }

        public static void IsFalse(bool condition, string message = null)
        {
            if (condition)
            {
                string msg = string.Format("Assert.IsFalse failed. {0}", message ?? string.Empty);
                throw new AssertionException(msg.Trim());
            }
        }

        public static void Greater(float actual, float threshold, string message = null)
        {
            if (!(actual > threshold))
            {
                string msg = string.Format("Assert.Greater failed. Actual: <{0}> not > <{1}>. {2}",
                    actual, threshold, message ?? string.Empty);
                throw new AssertionException(msg.Trim());
            }
        }

        public static void Greater(double actual, double threshold, string message = null)
        {
            if (!(actual > threshold))
            {
                string msg = string.Format("Assert.Greater failed. Actual: <{0}> not > <{1}>. {2}",
                    actual, threshold, message ?? string.Empty);
                throw new AssertionException(msg.Trim());
            }
        }

        public static void Greater(int actual, int threshold, string message = null)
        {
            if (!(actual > threshold))
            {
                string msg = string.Format("Assert.Greater failed. Actual: <{0}> not > <{1}>. {2}",
                    actual, threshold, message ?? string.Empty);
                throw new AssertionException(msg.Trim());
            }
        }

        public static void GreaterOrEqual(float actual, float threshold, string message = null)
        {
            if (!(actual >= threshold))
            {
                string msg = string.Format("Assert.GreaterOrEqual failed. Actual: <{0}> not >= <{1}>. {2}",
                    actual, threshold, message ?? string.Empty);
                throw new AssertionException(msg.Trim());
            }
        }

        public static void GreaterOrEqual(int actual, int threshold, string message = null)
        {
            if (!(actual >= threshold))
            {
                string msg = string.Format("Assert.GreaterOrEqual failed. Actual: <{0}> not >= <{1}>. {2}",
                    actual, threshold, message ?? string.Empty);
                throw new AssertionException(msg.Trim());
            }
        }

        public static void Less(float actual, float threshold, string message = null)
        {
            if (!(actual < threshold))
            {
                string msg = string.Format("Assert.Less failed. Actual: <{0}> not < <{1}>. {2}",
                    actual, threshold, message ?? string.Empty);
                throw new AssertionException(msg.Trim());
            }
        }

        public static void Less(double actual, double threshold, string message = null)
        {
            if (!(actual < threshold))
            {
                string msg = string.Format("Assert.Less failed. Actual: <{0}> not < <{1}>. {2}",
                    actual, threshold, message ?? string.Empty);
                throw new AssertionException(msg.Trim());
            }
        }

        public static void Less(int actual, int threshold, string message = null)
        {
            if (!(actual < threshold))
            {
                string msg = string.Format("Assert.Less failed. Actual: <{0}> not < <{1}>. {2}",
                    actual, threshold, message ?? string.Empty);
                throw new AssertionException(msg.Trim());
            }
        }

        public static void LessOrEqual(float actual, float threshold, string message = null)
        {
            if (!(actual <= threshold))
            {
                string msg = string.Format("Assert.LessOrEqual failed. Actual: <{0}> not <= <{1}>. {2}",
                    actual, threshold, message ?? string.Empty);
                throw new AssertionException(msg.Trim());
            }
        }

        public static void LessOrEqual(int actual, int threshold, string message = null)
        {
            if (!(actual <= threshold))
            {
                string msg = string.Format("Assert.LessOrEqual failed. Actual: <{0}> not <= <{1}>. {2}",
                    actual, threshold, message ?? string.Empty);
                throw new AssertionException(msg.Trim());
            }
        }

        public static void IsNotNull(object obj, string message = null)
        {
            if (obj == null)
            {
                string msg = string.Format("Assert.IsNotNull failed. Object is null. {0}", message ?? string.Empty);
                throw new AssertionException(msg.Trim());
            }
        }

        public static void IsNull(object obj, string message = null)
        {
            if (obj != null)
            {
                string msg = string.Format("Assert.IsNull failed. Object is not null. {0}", message ?? string.Empty);
                throw new AssertionException(msg.Trim());
            }
        }

        public static void Fail(string message)
        {
            throw new AssertionException(string.Format("Assert.Fail: {0}", message ?? "Explicit failure"));
        }

        public static void Throws<TException>(Action action, string message = null) where TException : Exception
        {
            if (action == null)
                throw new ArgumentNullException(nameof(action));

            try
            {
                action();
            }
            catch (TException)
            {
                return; // Expected
            }
            catch (Exception ex)
            {
                string msg = string.Format("Assert.Throws expected {0} but caught {1}: {2}. {3}",
                    typeof(TException).Name, ex.GetType().Name, ex.Message, message ?? string.Empty);
                throw new AssertionException(msg.Trim());
            }

            throw new AssertionException(string.Format("Assert.Throws expected {0} but no exception was thrown. {1}",
                typeof(TException).Name, message ?? string.Empty).Trim());
        }
    }

    public static class TestEnvironment
    {
        public static string ExplicitDataDirectory { get; set; }

        public static string ResolveDataDirectory(string overrideDir = null)
        {
            if (!string.IsNullOrEmpty(overrideDir) && Directory.Exists(overrideDir))
                return Path.GetFullPath(overrideDir);

            if (!string.IsNullOrEmpty(ExplicitDataDirectory) && Directory.Exists(ExplicitDataDirectory))
                return Path.GetFullPath(ExplicitDataDirectory);

            string[] candidates = new string[]
            {
                "Nomonhan1939/Assets/StreamingAssets/NomonhanData",
                "experiments/T-010-nomonhan-demo/Nomonhan1939/Assets/StreamingAssets/NomonhanData",
                "Assets/StreamingAssets/NomonhanData",
                "../Nomonhan1939/Assets/StreamingAssets/NomonhanData",
                "../../Nomonhan1939/Assets/StreamingAssets/NomonhanData",
                "../../../Nomonhan1939/Assets/StreamingAssets/NomonhanData",
                "../../../../Nomonhan1939/Assets/StreamingAssets/NomonhanData",
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Nomonhan1939/Assets/StreamingAssets/NomonhanData"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "../Nomonhan1939/Assets/StreamingAssets/NomonhanData"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "../../Nomonhan1939/Assets/StreamingAssets/NomonhanData"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "../../../Nomonhan1939/Assets/StreamingAssets/NomonhanData"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "../../../../Nomonhan1939/Assets/StreamingAssets/NomonhanData"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "../../../../../Nomonhan1939/Assets/StreamingAssets/NomonhanData")
            };

            foreach (string candidate in candidates)
            {
                try
                {
                    if (Directory.Exists(candidate))
                    {
                        return Path.GetFullPath(candidate);
                    }
                }
                catch
                {
                    // Ignore path resolution errors
                }
            }

            // Fallback to local default relative path
            return Path.GetFullPath("Nomonhan1939/Assets/StreamingAssets/NomonhanData");
        }
    }

    public static class TestRunner
    {
        public static int Main(string[] args)
        {
            Console.WriteLine("================================================================================");
            Console.WriteLine(" 1939 BATTLE OF KHALKHIN GOL / NOMONHAN — STANDALONE TEST RUNNER (C# 7.3)");
            Console.WriteLine("================================================================================");

            if (args != null && args.Length > 0 && !string.IsNullOrEmpty(args[0]))
            {
                TestEnvironment.ExplicitDataDirectory = args[0];
                Console.WriteLine("Data Directory Argument: " + args[0]);
            }

            string resolvedDataDir = TestEnvironment.ResolveDataDirectory();
            Console.WriteLine("Resolved Data Directory: " + resolvedDataDir + " (Exists: " + Directory.Exists(resolvedDataDir) + ")");
            Console.WriteLine();

            Assembly assembly = Assembly.GetExecutingAssembly();
            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types;
            }

            int totalTests = 0;
            int passedTests = 0;
            int failedTests = 0;

            Stopwatch totalSw = Stopwatch.StartNew();

            foreach (Type type in types)
            {
                if (type == null || !type.IsClass) continue;

                MethodInfo[] methods = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
                List<MethodInfo> testMethods = new List<MethodInfo>();

                foreach (MethodInfo method in methods)
                {
                    if (Attribute.IsDefined(method, typeof(NomonhanTestAttribute)))
                    {
                        testMethods.Add(method);
                    }
                }

                if (testMethods.Count == 0) continue;

                Console.WriteLine("--- Running Suite: {0} ({1} tests) ---", type.Name, testMethods.Count);

                object instance = null;
                try
                {
                    if (!type.IsAbstract)
                    {
                        instance = Activator.CreateInstance(type);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[FAIL] Failed to instantiate {0}: {1}", type.Name, ex.Message);
                    failedTests += testMethods.Count;
                    totalTests += testMethods.Count;
                    continue;
                }

                foreach (MethodInfo method in testMethods)
                {
                    totalTests++;
                    string testName = type.Name + "." + method.Name;
                    var attr = (NomonhanTestAttribute)Attribute.GetCustomAttribute(method, typeof(NomonhanTestAttribute));
                    string desc = !string.IsNullOrEmpty(attr?.Description) ? (" - " + attr.Description) : string.Empty;

                    Stopwatch sw = Stopwatch.StartNew();
                    try
                    {
                        object target = method.IsStatic ? null : instance;
                        method.Invoke(target, null);
                        sw.Stop();
                        passedTests++;
                        Console.WriteLine("  [PASS] {0}{1} ({2} ms)", testName, desc, sw.ElapsedMilliseconds);
                    }
                    catch (TargetInvocationException tie)
                    {
                        sw.Stop();
                        failedTests++;
                        Exception inner = tie.InnerException ?? tie;
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine("  [FAIL] {0}{1} ({2} ms)", testName, desc, sw.ElapsedMilliseconds);
                        Console.WriteLine("         Error: {0}", inner.Message);
                        if (!(inner is AssertionException))
                        {
                            Console.WriteLine("         Stack: {0}", inner.StackTrace);
                        }
                        Console.ResetColor();
                    }
                    catch (Exception ex)
                    {
                        sw.Stop();
                        failedTests++;
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine("  [FAIL] {0}{1} ({2} ms): {3}", testName, desc, sw.ElapsedMilliseconds, ex.Message);
                        Console.ResetColor();
                    }
                }

                Console.WriteLine();
            }

            totalSw.Stop();

            Console.WriteLine("================================================================================");
            Console.WriteLine(" TEST RESULTS SUMMARY");
            Console.WriteLine("================================================================================");
            Console.WriteLine(" Total Tests Run : {0}", totalTests);
            Console.WriteLine(" Passed          : {0}", passedTests);
            Console.WriteLine(" Failed          : {0}", failedTests);
            Console.WriteLine(" Duration        : {0} ms", totalSw.ElapsedMilliseconds);
            Console.WriteLine(" Exit Code       : {0}", failedTests == 0 ? 0 : 1);
            Console.WriteLine("================================================================================");

            if (failedTests > 0)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine(">>> RESULT: SUITE FAILED ({0} failures)", failedTests);
                Console.ResetColor();
                return 1;
            }
            else if (totalTests == 0)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine(">>> RESULT: NO TESTS WERE RUN!");
                Console.ResetColor();
                return 1;
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine(">>> RESULT: ALL {0} TESTS PASSED CLEANLY (100% PASS)!", passedTests);
                Console.ResetColor();
                return 0;
            }
        }
    }
}
