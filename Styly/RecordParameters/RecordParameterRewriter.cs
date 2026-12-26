using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Core;

namespace Styly.RecordParameters;

internal sealed class RecordParameterRewriter(RecordParameterOptions options) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitRecordDeclaration(RecordDeclarationSyntax node)
    {
        RecordDeclarationSyntax visited = (RecordDeclarationSyntax)base.VisitRecordDeclaration(node)!;
        ParameterListSyntax? list = visited.ParameterList;
        if (list is null || !ParameterListLayout.CanReflow(list))
        {
            // Do not move comments, directives, or unusual trailing separators.
            return visited;
        }

        bool multiline = options.Style == RecordParameterStyle.MultiLine ||
            (options.Style == RecordParameterStyle.Preserve &&
             list.HasAnnotations(LayoutAnnotator.MultiLineRecordParametersAnnotationKind));
        if (!multiline)
        {
            // NormalizeWhitespace has already made uncomplicated lists single-line.
            return visited;
        }

        return visited.WithParameterList(ParameterListLayout.Reflow(list, node));
    }
}
