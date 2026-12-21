using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.PredefinedTypes;

/// <summary>Uses built-in keywords only when the type resolves to the same framework type.</summary>
internal sealed class PredefinedTypeRewriter(SemanticModel model, PredefinedTypeOptions options) : CSharpSyntaxRewriter
{
    public override SyntaxNode? Visit(SyntaxNode? node)
    {
        if (options.PreferKeywordsInDeclarations && node is NameSyntax name && IsDeclarationType(name) && IsSafe(name) &&
            model.GetTypeInfo(name).Type is ITypeSymbol symbol && Keyword(symbol.SpecialType) is SyntaxKind keyword)
        {
            return SyntaxFactory.PredefinedType(SyntaxFactory.Token(keyword)).WithTriviaFrom(name);
        }

        return base.Visit(node);
    }

    public override SyntaxNode? VisitMemberAccessExpression(MemberAccessExpressionSyntax node)
    {
        MemberAccessExpressionSyntax visited = (MemberAccessExpressionSyntax)base.VisitMemberAccessExpression(node)!;
        if (!options.PreferKeywordsInMemberAccess || !IsSafe(node.Expression) || IsInsideNameof(node) ||
            model.GetSymbolInfo(node.Expression).Symbol is not ITypeSymbol symbol || Keyword(symbol.SpecialType) is not SyntaxKind keyword)
        {
            return visited;
        }

        return visited.WithExpression(SyntaxFactory.PredefinedType(SyntaxFactory.Token(keyword)).WithTriviaFrom(visited.Expression));
    }

    private static bool IsDeclarationType(NameSyntax name)
    {
        return name.Parent switch
        {
            VariableDeclarationSyntax n => n.Type == name,
            ParameterSyntax n => n.Type == name,
            MethodDeclarationSyntax n => n.ReturnType == name,
            LocalFunctionStatementSyntax n => n.ReturnType == name,
            PropertyDeclarationSyntax n => n.Type == name,
            EventDeclarationSyntax n => n.Type == name,
            IndexerDeclarationSyntax n => n.Type == name,
            DelegateDeclarationSyntax n => n.ReturnType == name,
            ForEachStatementSyntax n => n.Type == name,
            _ => false
        };
    }

    private static bool IsSafe(SyntaxNode node)
    {
        return !node.ContainsDirectives &&
        !node.DescendantTrivia().Any(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia));
    }

    private static bool IsInsideNameof(SyntaxNode node)
    {
        return node.Ancestors().OfType<InvocationExpressionSyntax>()
        .Any(invocation => invocation.Expression is IdentifierNameSyntax name && name.Identifier.ValueText == "nameof");
    }

    private static SyntaxKind? Keyword(SpecialType type)
    {
        return type switch
        {
            SpecialType.System_Boolean => SyntaxKind.BoolKeyword,
            SpecialType.System_Byte => SyntaxKind.ByteKeyword,
            SpecialType.System_SByte => SyntaxKind.SByteKeyword,
            SpecialType.System_Int16 => SyntaxKind.ShortKeyword,
            SpecialType.System_UInt16 => SyntaxKind.UShortKeyword,
            SpecialType.System_Int32 => SyntaxKind.IntKeyword,
            SpecialType.System_UInt32 => SyntaxKind.UIntKeyword,
            SpecialType.System_Int64 => SyntaxKind.LongKeyword,
            SpecialType.System_UInt64 => SyntaxKind.ULongKeyword,
            SpecialType.System_Char => SyntaxKind.CharKeyword,
            SpecialType.System_Single => SyntaxKind.FloatKeyword,
            SpecialType.System_Double => SyntaxKind.DoubleKeyword,
            SpecialType.System_Decimal => SyntaxKind.DecimalKeyword,
            SpecialType.System_String => SyntaxKind.StringKeyword,
            SpecialType.System_Object => SyntaxKind.ObjectKeyword,
            SpecialType.System_Void => SyntaxKind.VoidKeyword,
            SpecialType.None => throw new NotImplementedException(),
            SpecialType.System_Enum => throw new NotImplementedException(),
            SpecialType.System_MulticastDelegate => throw new NotImplementedException(),
            SpecialType.System_Delegate => throw new NotImplementedException(),
            SpecialType.System_ValueType => throw new NotImplementedException(),
            SpecialType.System_IntPtr => throw new NotImplementedException(),
            SpecialType.System_UIntPtr => throw new NotImplementedException(),
            SpecialType.System_Array => throw new NotImplementedException(),
            SpecialType.System_Collections_IEnumerable => throw new NotImplementedException(),
            SpecialType.System_Collections_Generic_IEnumerable_T => throw new NotImplementedException(),
            SpecialType.System_Collections_Generic_IList_T => throw new NotImplementedException(),
            SpecialType.System_Collections_Generic_ICollection_T => throw new NotImplementedException(),
            SpecialType.System_Collections_IEnumerator => throw new NotImplementedException(),
            SpecialType.System_Collections_Generic_IEnumerator_T => throw new NotImplementedException(),
            SpecialType.System_Collections_Generic_IReadOnlyList_T => throw new NotImplementedException(),
            SpecialType.System_Collections_Generic_IReadOnlyCollection_T => throw new NotImplementedException(),
            SpecialType.System_Nullable_T => throw new NotImplementedException(),
            SpecialType.System_DateTime => throw new NotImplementedException(),
            SpecialType.System_Runtime_CompilerServices_IsVolatile => throw new NotImplementedException(),
            SpecialType.System_IDisposable => throw new NotImplementedException(),
            SpecialType.System_TypedReference => throw new NotImplementedException(),
            SpecialType.System_ArgIterator => throw new NotImplementedException(),
            SpecialType.System_RuntimeArgumentHandle => throw new NotImplementedException(),
            SpecialType.System_RuntimeFieldHandle => throw new NotImplementedException(),
            SpecialType.System_RuntimeMethodHandle => throw new NotImplementedException(),
            SpecialType.System_RuntimeTypeHandle => throw new NotImplementedException(),
            SpecialType.System_IAsyncResult => throw new NotImplementedException(),
            SpecialType.System_AsyncCallback => throw new NotImplementedException(),
            SpecialType.System_Runtime_CompilerServices_RuntimeFeature => throw new NotImplementedException(),
            SpecialType.System_Runtime_CompilerServices_PreserveBaseOverridesAttribute => throw new NotImplementedException(),
            SpecialType.System_Runtime_CompilerServices_InlineArrayAttribute => throw new NotImplementedException(),
            _ => null
        };
    }
}
