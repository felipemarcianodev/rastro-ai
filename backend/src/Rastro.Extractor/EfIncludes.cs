using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Rastro.Extractor;

// As navegações citadas num Include, ThenInclude ou Navigation: por lambda (p => p.Itens), por texto
// ("Itens.Produto") ou por nameof. Nulo quando o argumento só se conhece em execução.
internal static class EfIncludes
{
    public static IReadOnlyList<string>? ReadNames(InvocationExpressionSyntax call) =>
        call.ArgumentList.Arguments.FirstOrDefault()?.Expression switch
        {
            LambdaExpressionSyntax lambda => lambda.Body.DescendantNodesAndSelf().OfType<MemberAccessExpressionSyntax>()
                .Select(m => m.Name.Identifier.ValueText).ToList(),
            LiteralExpressionSyntax { Token.Value: string path } => path.Split('.'),
            InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" } } name =>
                [name.ArgumentList.Arguments.ToString().Split('.')[^1]],
            _ => null
        };
}
