using Styly.Core;
using Styly.Tests.Core;

namespace Styly.Tests.Optimization;

public class NullCheckPatternTests : FormatterTestBase
{
    [Fact]
    public static void NullCheck_EqualsNull_IsConvertedToIsNull()
    {
        string input = """
            void M(object x)
            {
                if (x == null) { }
            }
            """;

        string expected = """
            void M(object x)
            {
                if (x is null)
                {
                }
            }
            """;

        FormatOptions options = new();
        options.Optimization.PreferNullPatterns = true;

        AssertFormatting(input, expected, options);
    }

    [Fact]
    public static void NullCheck_NotEqualsNull_IsConvertedToIsNotNull()
    {
        string input = """
            void M(object x)
            {
                if (x != null) { }
            }
            """;

        string expected = """
            void M(object x)
            {
                if (x is not null)
                {
                }
            }
            """;

        FormatOptions options = new();
        options.Optimization.PreferNullPatterns = true;

        AssertFormatting(input, expected, options);
    }

    [Fact]
    public static void NullCheck_InsideExpressionTree_IsLeftAlone()
    {
        // `x is not null` is illegal in an expression tree (CS8122), so a
        // null check inside an Expression<T> lambda must not be rewritten,
        // while the ordinary null check in the method body still is.
        string input = """
            using System;
            using System.Linq.Expressions;

            class C
            {
                void M()
                {
                    Expression<Func<object, bool>> predicate = x => x != null;
                    if (predicate != null) { }
                }
            }
            """;

        string expected = """
            using System;
            using System.Linq.Expressions;

            class C
            {
                void M()
                {
                    Expression<Func<object, bool>> predicate = x => x != null;
                    if (predicate is not null)
                    {
                    }
                }
            }
            """;

        FormatOptions options = new();
        options.Optimization.PreferNullPatterns = true;

        AssertFormatting(input, expected, options);
    }

    [Fact]
    public static void NullCheck_ReverseOrder_IsConverted()
    {
        string input = """
            void M(object x)
            {
                if (null == x) { }
            }
            """;

        string expected = """
            void M(object x)
            {
                if (x is null)
                {
                }
            }
            """;

        FormatOptions options = new();
        options.Optimization.PreferNullPatterns = true;

        AssertFormatting(input, expected, options);
    }

    [Fact]
    public static void NullCheck_ComplexExpression_IsConverted()
    {
        string input = """
            void M(string s)
            {
                if (s.Length.ToString() == null) { }
            }
            """;

        string expected = """
            void M(string s)
            {
                if (s.Length.ToString() is null)
                {
                }
            }
            """;

        FormatOptions options = new();
        options.Optimization.PreferNullPatterns = true;

        AssertFormatting(input, expected, options);
    }
}