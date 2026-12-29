using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Rastro.Extractor;

// A função que roda uma vez por item da lista: a lambda ou o grupo de métodos (ids.Select(repo.ObterAsync)) de um
// método do LINQ em memória (Enumerable), do List.ForEach e do Parallel. A do LINQ que o EF traduz para SQL
// (Queryable) é uma árvore de expressão: não roda por item, vira parte da consulta, e o que está dentro dela também.
internal static class LinqLambda
{
    // Métodos em que o primeiro parâmetro da lambda pode não ser o item da lista que recebe a chamada: o
    // acumulador do Aggregate e o item da segunda lista do Join.
    private static readonly HashSet<string> OtherSource = new(StringComparer.Ordinal) { "Aggregate", "Join", "GroupJoin", "LeftJoin", "RightJoin", "Zip" };

    // A lambda roda por item e não vira SQL. A que só devolve um IQueryable monta a consulta, sem ir ao banco.
    public static bool IsRepeated(AnonymousFunctionExpressionSyntax lambda, SemanticModel model, CancellationToken ct) =>
        FindCall(lambda, model, ct) is not null && !IsTranslated(lambda, model, ct)
        && !(lambda.ExpressionBody is { } result && IsQueryable(model.GetTypeInfo(result, ct).Type));

    // O método passado pelo nome a um LINQ em memória, no lugar da lambda. Nulo em qualquer outra expressão.
    public static IMethodSymbol? FindMethodGroup(ExpressionSyntax expression, SemanticModel model, CancellationToken ct) =>
        expression is SimpleNameSyntax or MemberAccessExpressionSyntax
        && FindCall(expression, model, ct) is not null && !IsTranslated(expression, model, ct)
            ? model.GetSymbolInfo(expression, ct).Symbol as IMethodSymbol
            : null;

    // A lista de onde sai o item que a função recebe no primeiro parâmetro (pedidos, em pedidos.Select(p => ...)).
    public static ExpressionSyntax? FindSource(ExpressionSyntax function, SemanticModel model, CancellationToken ct) =>
        FindCall(function, model, ct) is { Expression: MemberAccessExpressionSyntax access }
            && !OtherSource.Contains(access.Name.Identifier.ValueText) && !IsTranslated(function, model, ct)
            && model.GetTypeInfo(access.Expression, ct).Type is not null
            ? access.Expression
            : null;

    // O próprio nó ou uma lambda em volta é árvore de expressão, ou ele está numa consulta (from ... select) sobre
    // um IQueryable: o EF traduz tudo o que está dentro.
    public static bool IsTranslated(SyntaxNode node, SemanticModel model, CancellationToken ct) =>
        node.AncestorsAndSelf().Any(n => n switch
        {
            AnonymousFunctionExpressionSyntax lambda => IsExpressionTree(lambda, model, ct),
            QueryExpressionSyntax query when query != node => !query.FromClause.Expression.Span.Contains(node.Span)
                && IsQueryable(model.GetTypeInfo(query.FromClause.Expression, ct).Type),
            _ => false
        });

    public static bool IsQueryable(ITypeSymbol? type) => Implements(type, "IQueryable");

    public static bool IsList(ITypeSymbol? type) => Implements(type, "IEnumerable");

    private static bool Implements(ITypeSymbol? type, string name) =>
        type is not null && type.AllInterfaces.Append(type).Any(t => t.Name == name);

    private static InvocationExpressionSyntax? FindCall(ExpressionSyntax function, SemanticModel model, CancellationToken ct) =>
        function.Parent is ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax call } }
        && model.GetSymbolInfo(call, ct).Symbol is IMethodSymbol method && IsRepeatingMethod(method)
            ? call
            : null;

    private static bool IsRepeatingMethod(IMethodSymbol method) => method.ContainingType.ToDisplayString() switch
    {
        "System.Linq.Enumerable" => true,
        "System.Threading.Tasks.Parallel" => method.Name is "For" or "ForAsync" or "ForEach" or "ForEachAsync",
        _ => method.Name == "ForEach" && method.ContainingType.OriginalDefinition.ToDisplayString() == "System.Collections.Generic.List<T>"
    };

    private static bool IsExpressionTree(AnonymousFunctionExpressionSyntax lambda, SemanticModel model, CancellationToken ct) =>
        model.GetTypeInfo(lambda, ct).ConvertedType is INamedTypeSymbol { Name: "Expression" } type
        && type.ContainingNamespace.ToDisplayString() == "System.Linq.Expressions";
}
