using Styly.Core;
using Styly.JsInterop;
using Styly.Tests.Core;

namespace Styly.Tests.JsInterop;

public class JsInteropGuardTests : FormatterTestBase
{
    private static FormatOptions EnabledOptions()
    {
        return new()
        {
            JsInterop = new JsInteropOptions { GuardUnguardedCalls = true }
        };
    }

    [Fact]
    public static void InvokeVoidAsync_Unguarded_IsWrappedInTryCatch()
    {
        string input = """
            using Microsoft.JSInterop;
            using System.Threading.Tasks;

            class C
            {
                public async Task M()
                {
                    await JS.InvokeVoidAsync("x");
                }
            }
            """;

        string expected = """
            using Microsoft.JSInterop;
            using System.Threading.Tasks;

            class C
            {
                public async Task M()
                {
                    try
                    {
                        await JS.InvokeVoidAsync("x");
                    }
                    catch (JSDisconnectedException)
                    {
                    }
                }
            }
            """;

        AssertFormatting(input, expected, EnabledOptions());
    }

    [Fact]
    public static void InvokeVoidAsync_WithoutJsInteropUsing_UsesFullyQualifiedCatchType()
    {
        string input = """
            using System.Threading.Tasks;

            class C
            {
                public async Task M()
                {
                    await JS.InvokeVoidAsync("x");
                }
            }
            """;

        string expected = """
            using System.Threading.Tasks;

            class C
            {
                public async Task M()
                {
                    try
                    {
                        await JS.InvokeVoidAsync("x");
                    }
                    catch (Microsoft.JSInterop.JSDisconnectedException)
                    {
                    }
                }
            }
            """;

        AssertFormatting(input, expected, EnabledOptions());
    }

    [Fact]
    public static void InvokeAsync_DiscardAssignment_IsWrappedInTryCatch()
    {
        string input = """
            using Microsoft.JSInterop;
            using System.Threading.Tasks;

            class C
            {
                public async Task M()
                {
                    _ = await JS.InvokeAsync<string>("x");
                }
            }
            """;

        string expected = """
            using Microsoft.JSInterop;
            using System.Threading.Tasks;

            class C
            {
                public async Task M()
                {
                    try
                    {
                        _ = await JS.InvokeAsync<string>("x");
                    }
                    catch (JSDisconnectedException)
                    {
                    }
                }
            }
            """;

        AssertFormatting(input, expected, EnabledOptions());
    }

    [Fact]
    public static void InvokeVoidAsync_InsideLambda_IsWrappedInTryCatch()
    {
        string input = """
            using Microsoft.JSInterop;
            using System;
            using System.Threading.Tasks;

            class C
            {
                public void M()
                {
                    Func<Task> f = async () =>
                    {
                        await JS.InvokeVoidAsync("x");
                    };
                }
            }
            """;

        string expected = """
            using Microsoft.JSInterop;
            using System;
            using System.Threading.Tasks;

            class C
            {
                public void M()
                {
                    Func<Task> f = async () =>
                    {
                        try
                        {
                            await JS.InvokeVoidAsync("x");
                        }
                        catch (JSDisconnectedException)
                        {
                        }
                    };
                }
            }
            """;

        AssertFormatting(input, expected, EnabledOptions());
    }

    [Fact]
    public static void InvokeVoidAsync_InTryFinallyWithoutCatch_IsWrappedInTryCatch()
    {
        string input = """
            using Microsoft.JSInterop;
            using System.Threading.Tasks;

            class C
            {
                public async Task M()
                {
                    try
                    {
                        await JS.InvokeVoidAsync("x");
                    }
                    finally
                    {
                        Cleanup();
                    }
                }
            }
            """;

        string expected = """
            using Microsoft.JSInterop;
            using System.Threading.Tasks;

            class C
            {
                public async Task M()
                {
                    try
                    {
                        try
                        {
                            await JS.InvokeVoidAsync("x");
                        }
                        catch (JSDisconnectedException)
                        {
                        }
                    }
                    finally
                    {
                        Cleanup();
                    }
                }
            }
            """;

        AssertFormatting(input, expected, EnabledOptions());
    }

    [Fact]
    public static void Semantic_IJSRuntimeInvokeVoidAsync_IsWrappedInTryCatch()
    {
        string input = """
            using Microsoft.JSInterop;
            using System;
            using System.Threading.Tasks;

            namespace Microsoft.JSInterop;

            public interface IJSRuntime
            {
                ValueTask InvokeVoidAsync(string identifier, params object[] args);
                ValueTask<TValue> InvokeAsync<TValue>(string identifier, params object[] args);
            }

            public class JSDisconnectedException : Exception
            {
            }

            public class C
            {
                public IJSRuntime JS { get; set; } = null!;

                public async Task M()
                {
                    await JS.InvokeVoidAsync("x");
                }
            }
            """;

        string expected = """
            using Microsoft.JSInterop;
            using System;
            using System.Threading.Tasks;

            namespace Microsoft.JSInterop;

            public interface IJSRuntime
            {
                ValueTask InvokeVoidAsync(string identifier, params object[] args);
                ValueTask<TValue> InvokeAsync<TValue>(string identifier, params object[] args);
            }

            public class JSDisconnectedException : Exception
            {
            }

            public class C
            {
                public IJSRuntime JS { get; set; } = null!;

                public async Task M()
                {
                    try
                    {
                        await JS.InvokeVoidAsync("x");
                    }
                    catch (JSDisconnectedException)
                    {
                    }
                }
            }
            """;

        AssertFormatting(input, expected, EnabledOptions());
    }

    [Fact]
    public static void Semantic_JSRuntimeExtensionsInvokeVoidAsync_IsWrappedInTryCatch()
    {
        string input = """
            using Microsoft.JSInterop;
            using System;
            using System.Threading.Tasks;

            namespace Microsoft.JSInterop;

            public interface IJSRuntime
            {
                ValueTask<TValue> InvokeAsync<TValue>(string identifier, params object[] args);
            }

            public static class JSRuntimeExtensions
            {
                public static ValueTask InvokeVoidAsync(this IJSRuntime runtime, string identifier, params object[] args)
                {
                    return default;
                }
            }

            public class JSDisconnectedException : Exception
            {
            }

            public class C
            {
                public IJSRuntime JS { get; set; } = null!;

                public async Task M()
                {
                    await JS.InvokeVoidAsync("x");
                }
            }
            """;

        string expected = """
            using Microsoft.JSInterop;
            using System;
            using System.Threading.Tasks;

            namespace Microsoft.JSInterop;

            public interface IJSRuntime
            {
                ValueTask<TValue> InvokeAsync<TValue>(string identifier, params object[] args);
            }

            public static class JSRuntimeExtensions
            {
                public static ValueTask InvokeVoidAsync(this IJSRuntime runtime, string identifier, params object[] args)
                {
                    return default;
                }
            }

            public class JSDisconnectedException : Exception
            {
            }

            public class C
            {
                public IJSRuntime JS { get; set; } = null!;

                public async Task M()
                {
                    try
                    {
                        await JS.InvokeVoidAsync("x");
                    }
                    catch (JSDisconnectedException)
                    {
                    }
                }
            }
            """;

        AssertFormatting(input, expected, EnabledOptions());
    }

    [Fact]
    public static void AlreadyGuardedWithCatch_IsUnchanged()
    {
        string input = """
            using System;
            using System.Threading.Tasks;

            class C
            {
                public async Task M()
                {
                    try
                    {
                        await JS.InvokeVoidAsync("x");
                    }
                    catch (Exception)
                    {
                    }
                }
            }
            """;

        AssertFormatting(input, input, EnabledOptions());
    }

    [Fact]
    public static void AlreadyGuardedWithJsDisconnectedCatch_IsUnchanged()
    {
        string input = """
            using Microsoft.JSInterop;
            using System.Threading.Tasks;

            class C
            {
                public async Task M()
                {
                    try
                    {
                        await JS.InvokeVoidAsync("x");
                    }
                    catch (JSDisconnectedException)
                    {
                    }
                }
            }
            """;

        AssertFormatting(input, input, EnabledOptions());
    }

    [Fact]
    public static void DisabledByDefault_IsUnchanged()
    {
        string input = """
            using Microsoft.JSInterop;
            using System.Threading.Tasks;

            class C
            {
                public async Task M()
                {
                    await JS.InvokeVoidAsync("x");
                }
            }
            """;

        AssertFormatting(input, input, new FormatOptions());
    }

    [Fact]
    public static void AssignedResult_IsUnchanged()
    {
        string input = """
            using System;
            using System.Threading.Tasks;

            class C
            {
                public async Task M()
                {
                    var result = await JS.InvokeAsync<string>("x");
                    Console.WriteLine(result);
                }
            }
            """;

        AssertFormatting(input, input, EnabledOptions());
    }

    [Fact]
    public static void ReturnedResult_IsUnchanged()
    {
        string input = """
            using System.Threading.Tasks;

            class C
            {
                public Task<string> M()
                {
                    return JS.InvokeAsync<string>("x");
                }
            }
            """;

        AssertFormatting(input, input, EnabledOptions());
    }

    [Fact]
    public static void ArgumentResult_IsUnchanged()
    {
        string input = """
            using System;
            using System.Threading.Tasks;

            class C
            {
                public async Task M()
                {
                    Console.WriteLine(await JS.InvokeAsync<string>("x"));
                }
            }
            """;

        AssertFormatting(input, input, EnabledOptions());
    }

    [Fact]
    public static void ConditionResult_IsUnchanged()
    {
        string input = """
            using System.Threading.Tasks;

            class C
            {
                public async Task M()
                {
                    if (await JS.InvokeAsync<bool>("x"))
                    {
                    }
                }
            }
            """;

        AssertFormatting(input, input, EnabledOptions());
    }

    [Fact]
    public static void NonJsInvokeAsync_IsUnchanged()
    {
        string input = """
            using System.Threading.Tasks;

            class C
            {
                public async Task M()
                {
                    await Dispatcher.InvokeAsync("x");
                }
            }
            """;

        AssertFormatting(input, input, EnabledOptions());
    }
}
