using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Rastro.Extractor;

// A sintaxe de consulta (from p in pedidos select ...): sobre uma lista em memória, cada cláusula roda uma vez por
// item, como a lambda do Select. Sobre um IQueryable, a consulta inteira vira SQL.
internal static class LinqQuery
{
    // O nó é a expressão de uma cláusula que roda por item? Nulo quando ele não é de uma consulta ou roda uma vez só
    // (a lista do primeiro from e a do join): aí quem decide é o que está em volta.
    public static bool? IsRepeated(SyntaxNode node, SemanticModel model, CancellationToken ct) => node.Parent switch
    {
        FromClauseSyntax { Parent: QueryExpressionSyntax } => null,
        JoinClauseSyntax join when join.InExpression == node => null,
        // Como na lambda: a que só devolve um IQueryable monta a consulta, sem ir ao banco.
        SelectClauseSyntax when node is ExpressionSyntax result && LinqLambda.IsQueryable(model.GetTypeInfo(result, ct).Type) => false,
        // from x in tarefa select ..., com um Select próprio de Task ou Result, não percorre lista nenhuma.
        QueryClauseSyntax or SelectOrGroupClauseSyntax or OrderingSyntax =>
            IsOverList(node.FirstAncestorOrSelf<QueryExpressionSyntax>(q => q != node), model, ct) ? !LinqLambda.IsTranslated(node, model, ct) : null,
        _ => null
    };

    // A lista percorrida pela cláusula que declara o item (pedidos, em from p in pedidos). Nulo quando vira SQL.
    public static ExpressionSyntax? FindSource(QueryClauseSyntax clause, SemanticModel model, CancellationToken ct)
    {
        var list = clause switch
        {
            FromClauseSyntax from => from.Expression,
            JoinClauseSyntax { Into: null } join => join.InExpression,
            _ => null
        };
        if (list is null || clause.FirstAncestorOrSelf<QueryExpressionSyntax>() is not { } query || !IsOverList(query, model, ct)) return null;
        return LinqLambda.IsQueryable(model.GetTypeInfo(query.FromClause.Expression, ct).Type) || LinqLambda.IsTranslated(query, model, ct) ? null : list;
    }

    private static bool IsOverList(QueryExpressionSyntax? query, SemanticModel model, CancellationToken ct) =>
        query is not null && LinqLambda.IsList(model.GetTypeInfo(query.FromClause.Expression, ct).Type);
}
