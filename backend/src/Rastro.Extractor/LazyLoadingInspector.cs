using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Rastro.Core.Database;
using Rastro.Core.Graph;
using Rastro.Core.Localization;
using Rastro.Extractor.Resources;

namespace Rastro.Extractor;

// N+1 que nasce do lazy loading (Fase 69): p.Cliente parece leitura de propriedade, mas vai ao banco a cada item
// da lista. Sem IA e só com prova: o lazy loading está ligado no código, a lista sai de uma consulta do EF Core e
// nenhum Include trouxe a navegação. Na dúvida, não há achado.
internal static class LazyLoadingInspector
{
    private const string LoaderType = "ILazyLoader";

    // Navegação lida de um item da lista: List é a lista percorrida, e ByProxy diz se ela depende do proxy.
    private sealed record NavigationRead(string NodeId, MethodBody Body, MemberAccessExpressionSyntax At, IPropertySymbol Property, ExpressionSyntax List, bool ByProxy);

    public static async Task<FlowGraph> InspectAsync(FlowGraph graph, FlowWalker walker, Solution solution, string baseDirectory, DbSchema? repositorySchema, UiLanguage language, CancellationToken ct)
    {
        var bodies = await LoadBodiesAsync(walker, ct);
        var source = new EfQuerySource(walker, bodies, ct);
        var reads = bodies.SelectMany(b => FindReads(b.Key, b.Value, source, ct)).ToList();
        if (reads.Count == 0) return graph;

        var settings = await LazyLoadingSettings.ReadAsync(solution, ct);
        if (settings.Disabled) return graph;
        var schema = repositorySchema ?? await DbAccessInspector.LoadSchemaAsync(solution, baseDirectory, ct);
        var tables = DbAccessInspector.MapTables(schema);

        var findings = new List<Finding>();
        var reported = new HashSet<(string, string, string)>();
        foreach (var read in reads.Where(r => !r.ByProxy || settings.ProxiesEnabled))
        {
            var entity = ReadEntity(read.Property);
            if (!tables.TryGetValue(entity, out var table) || settings.AutoIncluded.Contains(read.Property.Name) || LoadsEntity(read.Body, entity, ct)) continue;
            // Entidade por onde a consulta já passou (i.Pedido, com i vindo de pedido.Itens): o EF liga as duas na memória.
            if (source.Trace(read.List, read.Body) is not { } trail || trail.Includes.Contains(read.Property.Name) || trail.Entities.Contains(entity)) continue;
            if (!reported.Add((read.NodeId, read.Property.ContainingType.Name, read.Property.Name))) continue;
            findings.Add(new Finding(FindingKind.QueryInLoop, FindingSeverity.Warning, read.NodeId,
                ExtractorText.Get("Db.LazyLoadInLoop", language, $"{read.Body.Method.ContainingType.Name}.{read.Body.Method.Name}",
                    $"{read.Property.ContainingType.Name}.{read.Property.Name}", table),
                walker.LocationOf(read.At.GetLocation()), table));
        }
        return findings.Count == 0 ? graph : DbAccessInspector.AddFindings(graph, findings);
    }

    private static async Task<Dictionary<string, MethodBody>> LoadBodiesAsync(FlowWalker walker, CancellationToken ct)
    {
        var bodies = new Dictionary<string, MethodBody>(StringComparer.Ordinal);
        foreach (var (nodeId, method) in walker.Methods)
            if (walker.BodyOf(method) is { } body && await body.Document.GetSemanticModelAsync(ct) is { } model)
                bodies[nodeId] = new MethodBody(method, body.Node, model);
        return bodies;
    }

    private static IEnumerable<NavigationRead> FindReads(string nodeId, MethodBody body, EfQuerySource source, CancellationToken ct)
    {
        foreach (var access in body.Node.DescendantNodesAndSelf().OfType<MemberAccessExpressionSyntax>())
        {
            if (IsWrittenOrNamed(access) || body.Model.GetSymbolInfo(access, ct).Symbol is not IPropertySymbol { IsStatic: false } property) continue;
            var byProxy = property.IsVirtual || property.IsOverride;
            if (!byProxy && !UsesLoader(property, ct)) continue;
            if (FindOwnerList(access.Expression, body, source) is { } list)
                yield return new NavigationRead(nodeId, body, access, property, list, byProxy);
        }
    }

    // A lista do item na raiz do caminho: em p.Cliente.Endereco, a de p.
    private static ExpressionSyntax? FindOwnerList(ExpressionSyntax owner, MethodBody body, EfQuerySource source)
    {
        while (owner is MemberAccessExpressionSyntax or PostfixUnaryExpressionSyntax or ParenthesizedExpressionSyntax)
            owner = owner switch
            {
                MemberAccessExpressionSyntax access => access.Expression,
                PostfixUnaryExpressionSyntax notNull => notNull.Operand,
                _ => ((ParenthesizedExpressionSyntax)owner).Expression
            };
        return source.FindList(owner, body.Model);
    }

    // p.Cliente = x só grava, e nameof(p.Cliente) nem roda.
    private static bool IsWrittenOrNamed(MemberAccessExpressionSyntax access) =>
        access.Parent is AssignmentExpressionSyntax assignment && assignment.Left == access
        || access.Parent is ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" } } };

    // Lazy loading sem proxy: a entidade recebe o ILazyLoader, e o get da navegação chama o Load dele.
    private static bool UsesLoader(IPropertySymbol property, CancellationToken ct) =>
        property.ContainingType.GetMembers().Any(m => m switch
        {
            IFieldSymbol field => field.Type.Name == LoaderType,
            IPropertySymbol other => other.Type.Name == LoaderType,
            _ => false
        })
        && property.DeclaringSyntaxReferences.Any(r => r.GetSyntax(ct).DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Any(c => c.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Load" } or MemberBindingExpressionSyntax { Name.Identifier.ValueText: "Load" }));

    // Cliente, ou o Item de ICollection<Item>.
    private static string ReadEntity(IPropertySymbol property) => EfQuerySource.ReadItemType(property.Type);

    // O método também carrega a entidade da navegação, pelo DbSet, por outro método ou por Entry(...).Collection e
    // Reference: o EF pode já ter ligado as duas na memória.
    private static bool LoadsEntity(MethodBody body, string entity, CancellationToken ct) =>
        body.Node.DescendantNodesAndSelf().OfType<ExpressionSyntax>().Any(e =>
            DbAccessInspector.DbSetEntity(body.Model.GetTypeInfo(e, ct).Type)?.Name == entity
            || e is InvocationExpressionSyntax && body.Model.GetSymbolInfo(e, ct).Symbol is IMethodSymbol method && Loads(method, entity));

    private static bool Loads(IMethodSymbol method, string entity)
    {
        var ns = method.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        if (ns.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)) return method.Name is "Collection" or "Reference";
        return ns != "System.Linq" && EfQuerySource.ReadItemType(method.ReturnType) == entity;
    }
}
