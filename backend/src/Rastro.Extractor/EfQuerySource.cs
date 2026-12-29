using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Rastro.Extractor;

internal sealed record MethodBody(IMethodSymbol Method, SyntaxNode Node, SemanticModel Model);

// O que o caminho até o DbSet mostrou: as navegações dos Include e as entidades por onde a consulta passou. Open
// são as expressões em análise, para um código que se refere a si mesmo não girar sem fim.
internal sealed class QueryTrail
{
    public HashSet<string> Includes { get; } = new(StringComparer.Ordinal);
    public HashSet<string> Entities { get; } = new(StringComparer.Ordinal);
    public HashSet<SyntaxNode> Open { get; } = [];
    // De cada DbSet alcançado, o nome do DbContext e o das bases dele. Vazio quando o código só mostra uma interface.
    public List<IReadOnlyList<string>> Contexts { get; } = [];
}

// De onde vêm as entidades de uma expressão: anda para trás, da lista até o DbSet, pela variável, pelo LINQ que
// não troca o tipo do item e pelos métodos do fluxo que devolvem a consulta (serviço fino e repositório). Nulo quando não dá
// para provar: projeção, variável reatribuída, parâmetro ou Include montado em execução.
internal sealed class EfQuerySource(FlowWalker walker, IReadOnlyDictionary<string, MethodBody> bodies, CancellationToken ct)
{
    private const int MaxHops = 5;

    // Métodos que devolvem as mesmas entidades que receberam, no LINQ e no EF Core (com ou sem Async no fim).
    private static readonly HashSet<string> KeepsEntities = new(StringComparer.Ordinal)
    {
        "Where", "OrderBy", "OrderByDescending", "ThenBy", "ThenByDescending", "Order", "OrderDescending", "Reverse", "Take", "TakeLast",
        "TakeWhile", "Skip", "SkipLast", "SkipWhile", "Distinct", "DistinctBy", "ToList", "ToArray", "ToHashSet", "AsEnumerable", "AsQueryable",
        "AsAsyncEnumerable", "First", "FirstOrDefault", "Single", "SingleOrDefault", "Last", "LastOrDefault", "Find", "AsNoTracking",
        "AsNoTrackingWithIdentityResolution", "AsTracking", "AsSplitQuery", "AsSingleQuery", "IgnoreQueryFilters", "TagWith", "TagWithCallSite",
        "FromSql", "FromSqlRaw", "FromSqlInterpolated"
    };

    public QueryTrail? Trace(ExpressionSyntax expression, MethodBody body)
    {
        var trail = new QueryTrail();
        return Follow(expression, body, trail, 0) ? trail : null;
    }

    // O tipo do item: Pedido em Pedido, List<Pedido> e Task<List<Pedido>>.
    public static string ReadItemType(ITypeSymbol type)
    {
        while (type is INamedTypeSymbol { TypeArguments: [var item] }) type = item;
        return type.Name;
    }

    // A lista percorrida pelo laço ou pela lambda que declara este item (p, em foreach (var p in pedidos)).
    public ExpressionSyntax? FindList(ExpressionSyntax item, SemanticModel model)
    {
        if (item is not IdentifierNameSyntax) return null;
        return model.GetSymbolInfo(item, ct).Symbol?.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(ct) switch
        {
            ForEachStatementSyntax loop => loop.Expression,
            QueryClauseSyntax clause => LinqQuery.FindSource(clause, model, ct),
            ParameterSyntax { Parent: SimpleLambdaExpressionSyntax lambda } => LinqLambda.FindSource(lambda, model, ct),
            ParameterSyntax { Parent: ParameterListSyntax { Parent: ParenthesizedLambdaExpressionSyntax lambda } list } parameter
                when list.Parameters[0] == parameter => LinqLambda.FindSource(lambda, model, ct),
            _ => null
        };
    }

    private bool Follow(ExpressionSyntax expression, MethodBody body, QueryTrail trail, int hops)
    {
        if (!trail.Open.Add(expression)) return false;
        var type = body.Model.GetTypeInfo(expression, ct).Type;
        if (type is not null) trail.Entities.Add(ReadItemType(type));
        var isSet = DbAccessInspector.DbSetEntity(type) is not null;
        if (isSet) trail.Contexts.Add(ReadContext(expression, body));
        var found = isSet || FollowSource(expression, body, trail, hops);
        trail.Open.Remove(expression);
        return found;
    }

    // O DbContext de db.Pedidos ou db.Set<Pedido>(); dentro do próprio contexto, a classe do método.
    private IReadOnlyList<string> ReadContext(ExpressionSyntax set, MethodBody body)
    {
        var called = set is InvocationExpressionSyntax call ? call.Expression : set;
        var type = called is MemberAccessExpressionSyntax access ? body.Model.GetTypeInfo(access.Expression, ct).Type : body.Method.ContainingType;
        var names = new List<string>();
        for (; type is not null; type = type.BaseType)
        {
            if (type.Name == "DbContext") return names;
            names.Add(type.Name);
        }
        return [];
    }

    private bool FollowSource(ExpressionSyntax expression, MethodBody body, QueryTrail trail, int hops)
    {
        return expression switch
        {
            AwaitExpressionSyntax wait => Follow(wait.Expression, body, trail, hops),
            ParenthesizedExpressionSyntax parenthesized => Follow(parenthesized.Expression, body, trail, hops),
            PostfixUnaryExpressionSyntax notNull => Follow(notNull.Operand, body, trail, hops),
            InvocationExpressionSyntax call => FollowCall(call, body, trail, hops),
            // pedido.Itens: os itens vêm da mesma consulta que trouxe o pedido.
            MemberAccessExpressionSyntax navigation when body.Model.GetSymbolInfo(navigation, ct).Symbol is IPropertySymbol =>
                Follow(navigation.Expression, body, trail, hops),
            IdentifierNameSyntax name when (FindList(name, body.Model) ?? FindInitializer(name, body)) is { } source =>
                Follow(source, body, trail, hops),
            _ => false
        };
    }

    private bool FollowCall(InvocationExpressionSyntax call, MethodBody body, QueryTrail trail, int hops)
    {
        if (body.Model.GetSymbolInfo(call, ct).Symbol is not IMethodSymbol method) return false;
        var receiver = (call.Expression as MemberAccessExpressionSyntax)?.Expression;
        if (method.Name == "ConfigureAwait") return receiver is not null && Follow(receiver, body, trail, hops);
        if (!IsQueryMethod(method)) return FollowMethod(call, trail, hops);
        if (receiver is null) return false;
        if (method.Name is "Include" or "ThenInclude")
        {
            if (EfIncludes.ReadNames(call) is not { } names) return false;
            trail.Includes.UnionWith(names);
            return Follow(receiver, body, trail, hops);
        }
        return KeepsEntities.Contains(RemoveSuffix(method.Name)) && Follow(receiver, body, trail, hops);
    }

    // O método do fluxo que a chamada alcança: vale o que ele devolve, e todo retorno precisa levar a uma consulta.
    private bool FollowMethod(InvocationExpressionSyntax call, QueryTrail trail, int hops)
    {
        if (hops >= MaxHops || walker.TargetOf(call) is not { } target || !bodies.TryGetValue(target, out var callee)) return false;
        var returned = callee.Node is ExpressionSyntax expression
            ? [expression]
            : callee.Node.DescendantNodes(n => n is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax))
                .OfType<ReturnStatementSyntax>().Select(r => r.Expression).OfType<ExpressionSyntax>().ToList();
        return returned.Count > 0 && returned.All(r => Follow(r, callee, trail, hops + 1));
    }

    // O valor de uma variável que só recebe valor na declaração.
    private ExpressionSyntax? FindInitializer(IdentifierNameSyntax name, MethodBody body)
    {
        if (body.Model.GetSymbolInfo(name, ct).Symbol is not ILocalSymbol local
            || local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(ct) is not VariableDeclaratorSyntax { Initializer.Value: { } value }) return null;
        return IsWritten(local.Name, value.FirstAncestorOrSelf<MemberDeclarationSyntax>() ?? body.Node) ? null : value;
    }

    // A variável ou o parâmetro recebe outro valor em algum ponto do trecho.
    public static bool IsWritten(string name, SyntaxNode scope) =>
        scope.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>().Any(id => id.Identifier.ValueText == name && IsWritten(id));

    // x = ..., (x, y) = ..., ref x e out x.
    private static bool IsWritten(IdentifierNameSyntax name)
    {
        ExpressionSyntax target = name;
        while (target.Parent is ArgumentSyntax { Parent: TupleExpressionSyntax tuple }) target = tuple;
        return target.Parent is AssignmentExpressionSyntax assignment && assignment.Left == target
            || target.Parent is ArgumentSyntax { RefKindKeyword.RawKind: not 0 };
    }

    private static bool IsQueryMethod(IMethodSymbol method) =>
        method.ContainingNamespace?.ToDisplayString() is { } ns
        && (ns == "System.Linq" || ns.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));

    private static string RemoveSuffix(string name) =>
        name.EndsWith("Async", StringComparison.Ordinal) ? name[..^"Async".Length] : name;
}
