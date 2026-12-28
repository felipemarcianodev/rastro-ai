using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Rastro.Extractor;

// A lambda que roda uma vez por item da lista: a de um método do LINQ em memória (Enumerable), do List.ForEach e
// do Parallel. A do LINQ que o EF traduz para SQL (Queryable) é uma árvore de expressão: não roda por item, vira
// parte da consulta, e o que está dentro dela também.
internal static class LinqLambda
{
    // Métodos em que o primeiro parâmetro da lambda pode não ser o item da lista que recebe a chamada: o
    // acumulador do Aggregate e o item da segunda lista do Join.
    private static readonly HashSet<string> OtherSource = new(StringComparer.Ordinal) { "Aggregate", "Join", "GroupJoin", "LeftJoin", "RightJoin", "Zip" };

    // A lambda roda por item e não vira SQL. A que só devolve um IQueryable monta a consulta, sem ir ao banco.
    public static bool IsRepeated(AnonymousFunctionExpressionSyntax lambda, SemanticModel model, CancellationToken ct) =>
        FindCall(lambda, model, ct) is not null && !IsTranslated(lambda, model, ct) && !ComposesQuery(lambda, model, ct);

    // A lista de onde sai o item que a lambda recebe no primeiro parâmetro (pedidos, em pedidos.Select(p => ...)).
    public static ExpressionSyntax? FindSource(AnonymousFunctionExpressionSyntax lambda, SemanticModel model, CancellationToken ct) =>
        FindCall(lambda, model, ct) is { Expression: MemberAccessExpressionSyntax access }
            && !OtherSource.Contains(access.Name.Identifier.ValueText) && !IsTranslated(lambda, model, ct)
            && model.GetTypeInfo(access.Expression, ct).Type is not null
            ? access.Expression
            : null;

    private static InvocationExpressionSyntax? FindCall(AnonymousFunctionExpressionSyntax lambda, SemanticModel model, CancellationToken ct) =>
        lambda.Parent is ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax call } }
        && model.GetSymbolInfo(call, ct).Symbol is IMethodSymbol method && IsRepeatingMethod(method)
            ? call
            : null;

    private static bool IsRepeatingMethod(IMethodSymbol method) => method.ContainingType.ToDisplayString() switch
    {
        "System.Linq.Enumerable" => true,
        "System.Threading.Tasks.Parallel" => method.Name is "For" or "ForAsync" or "ForEach" or "ForEachAsync",
        _ => method.Name == "ForEach" && method.ContainingType.OriginalDefinition.ToDisplayString() == "System.Collections.Generic.List<T>"
    };

    // Ela mesma ou uma lambda em volta é árvore de expressão: o EF traduz tudo o que está dentro.
    private static bool IsTranslated(AnonymousFunctionExpressionSyntax lambda, SemanticModel model, CancellationToken ct) =>
        lambda.AncestorsAndSelf().OfType<AnonymousFunctionExpressionSyntax>().Any(l => IsExpressionTree(l, model, ct));

    private static bool ComposesQuery(AnonymousFunctionExpressionSyntax lambda, SemanticModel model, CancellationToken ct) =>
        lambda.ExpressionBody is { } result && model.GetTypeInfo(result, ct).Type is { } type
        && type.AllInterfaces.Append(type).Any(t => t.Name == "IQueryable");

    private static bool IsExpressionTree(AnonymousFunctionExpressionSyntax lambda, SemanticModel model, CancellationToken ct) =>
        model.GetTypeInfo(lambda, ct).ConvertedType is INamedTypeSymbol { Name: "Expression" } type
        && type.ContainingNamespace.ToDisplayString() == "System.Linq.Expressions";
}
