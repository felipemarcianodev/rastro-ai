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

    // Quantas entregas seguidas acompanhar: Select(ParaDto), que chama new PedidoDto(p).
    private const int MaxPasses = 3;

    private sealed record Navigation(MemberAccessExpressionSyntax At, IPropertySymbol Property, ExpressionSyntax Root, bool ByProxy);

    // Navegação lida de um item da lista: List é a lista percorrida em Body. Quando quem lê é outro método, que
    // recebeu o item, Path vai do método que Body chama até o que lê.
    private sealed record NavigationRead(string NodeId, MethodBody Body, SyntaxNode At, Navigation Navigation, ExpressionSyntax List, IReadOnlyList<MethodBody> Path);

    public static async Task<FlowGraph> InspectAsync(FlowGraph graph, FlowWalker walker, Solution solution, string baseDirectory, DbSchema? repositorySchema, UiLanguage language, CancellationToken ct)
    {
        var bodies = await LoadBodiesAsync(walker, ct);
        var source = new EfQuerySource(walker, bodies, ct);
        var reads = await FindReadsAsync(bodies, source, new ItemPassFinder(walker), ct);
        if (reads.Count == 0) return graph;

        var settings = await LazyLoadingSettings.ReadAsync(solution, ct);
        if (settings.Disabled) return graph;
        var tables = DbAccessInspector.MapTables(repositorySchema ?? await DbAccessInspector.LoadSchemaAsync(solution, baseDirectory, ct));

        var findings = new List<Finding>();
        var reported = new HashSet<(string, string, string)>();
        foreach (var read in reads)
        {
            var property = read.Navigation.Property;
            if (!tables.TryGetValue(ReadEntity(property), out var table) || !IsLazy(read, source, settings, ct)) continue;
            if (!reported.Add((read.NodeId, property.ContainingType.Name, property.Name))) continue;
            findings.Add(new Finding(FindingKind.QueryInLoop, FindingSeverity.Warning, read.NodeId, Describe(read, table, language),
                walker.LocationOf(read.At.GetLocation()), table));
        }
        return findings.Count == 0 ? graph : DbAccessInspector.AddFindings(graph, findings);
    }

    // As provas: a lista sai do EF, o lazy loading vale para o contexto dela e nada trouxe a navegação antes.
    private static bool IsLazy(NavigationRead read, EfQuerySource source, LazyLoadingSettings settings, CancellationToken ct)
    {
        var (name, entity) = (read.Navigation.Property.Name, ReadEntity(read.Navigation.Property));
        if (settings.AutoIncluded.Contains(name) || read.Path.Prepend(read.Body).Any(b => LoadsEntity(b, entity, ct))) return false;
        // Entidade por onde a consulta já passou (i.Pedido, com i vindo de pedido.Itens): o EF liga as duas na memória.
        return source.Trace(read.List, read.Body) is { } trail && !trail.Includes.Contains(name) && !trail.Entities.Contains(entity)
            && (!read.Navigation.ByProxy || trail.Contexts.All(settings.IsProxied));
    }

    private static string Describe(NavigationRead read, string table, UiLanguage language)
    {
        var navigation = $"{read.Navigation.Property.ContainingType.Name}.{read.Navigation.Property.Name}";
        return read.Path is [var callee, ..]
            ? ExtractorText.Get("Db.LazyLoadInLoopCall", language, GetName(read.Body), GetName(callee), GetName(read.Path[^1]), navigation, table)
            : ExtractorText.Get("Db.LazyLoadInLoop", language, GetName(read.Body), navigation, table);
    }

    // O construtor aparece como new PedidoDto, e não como PedidoDto..ctor.
    private static string GetName(MethodBody body) => body.Method.MethodKind == MethodKind.Constructor
        ? $"new {body.Method.ContainingType.Name}"
        : $"{body.Method.ContainingType.Name}.{body.Method.Name}";

    private static async Task<Dictionary<string, MethodBody>> LoadBodiesAsync(FlowWalker walker, CancellationToken ct)
    {
        var bodies = new Dictionary<string, MethodBody>(StringComparer.Ordinal);
        foreach (var (nodeId, method) in walker.Methods)
            if (walker.BodyOf(method) is { } body && await body.Document.GetSemanticModelAsync(ct) is { } model)
                bodies[nodeId] = new MethodBody(method, body.Node, model);
        return bodies;
    }

    private static async Task<List<NavigationRead>> FindReadsAsync(Dictionary<string, MethodBody> bodies, EfQuerySource source, ItemPassFinder finder, CancellationToken ct)
    {
        var reads = new List<NavigationRead>();
        foreach (var (nodeId, body) in bodies)
        {
            foreach (var navigation in FindNavigations(body, ct))
                if (source.FindList(navigation.Root, body.Model) is { } list)
                    reads.Add(new NavigationRead(nodeId, body, navigation.At, navigation, list, []));

            foreach (var pass in await finder.FindAsync(body, ct))
            {
                var list = pass.Item is null ? LinqLambda.FindSource(pass.At, body.Model, ct) : source.FindList(pass.Item, body.Model);
                if (list is null) continue;
                foreach (var (path, navigation) in await FindParameterReadsAsync(pass, finder, ct))
                    reads.Add(new NavigationRead(nodeId, body, pass.At, navigation, list, path));
            }
        }
        return reads;
    }

    // As navegações que o método lê do parâmetro que recebeu, nele mesmo ou em outro a que ele entrega o parâmetro.
    private static async Task<List<(IReadOnlyList<MethodBody> Path, Navigation Navigation)>> FindParameterReadsAsync(ItemPass first, ItemPassFinder finder, CancellationToken ct)
    {
        var reads = new List<(IReadOnlyList<MethodBody>, Navigation)>();
        var visited = new HashSet<ParameterSyntax> { first.Parameter };
        var pending = new List<(ItemPass Pass, MethodBody[] Path)> { (first, [first.Reader]) };
        for (var hop = 0; hop < MaxPasses && pending.Count > 0; hop++)
        {
            var next = new List<(ItemPass, MethodBody[])>();
            foreach (var ((_, _, reader, parameter), path) in pending)
            {
                reads.AddRange(FindNavigations(reader, ct).Where(n => IsParameter(n.Root, parameter, reader, ct)).Select(n => ((IReadOnlyList<MethodBody>)path, n)));
                next.AddRange((await finder.FindAsync(reader, ct)).Where(p => p.Item is not null && IsParameter(p.Item, parameter, reader, ct) && visited.Add(p.Parameter))
                    .Select(p => (p, (MethodBody[])[.. path, p.Reader])));
            }
            pending = next;
        }
        return reads;
    }

    private static bool IsParameter(ExpressionSyntax expression, ParameterSyntax parameter, MethodBody body, CancellationToken ct) =>
        expression is IdentifierNameSyntax name && name.Identifier.ValueText == parameter.Identifier.ValueText
        && body.Model.GetSymbolInfo(name, ct).Symbol?.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(ct) == parameter;

    private static IEnumerable<Navigation> FindNavigations(MethodBody body, CancellationToken ct)
    {
        foreach (var access in body.Node.DescendantNodesAndSelf().OfType<MemberAccessExpressionSyntax>())
        {
            if (IsWrittenOrNamed(access) || body.Model.GetSymbolInfo(access, ct).Symbol is not IPropertySymbol { IsStatic: false } property) continue;
            var byProxy = property.IsVirtual || property.IsOverride;
            if (byProxy || UsesLoader(property, ct)) yield return new Navigation(access, property, FindRoot(access.Expression), byProxy);
        }
    }

    // O item na raiz do caminho: em p.Cliente.Endereco, o p.
    private static ExpressionSyntax FindRoot(ExpressionSyntax owner)
    {
        while (owner is MemberAccessExpressionSyntax or PostfixUnaryExpressionSyntax or ParenthesizedExpressionSyntax)
            owner = owner switch
            {
                MemberAccessExpressionSyntax access => access.Expression,
                PostfixUnaryExpressionSyntax notNull => notNull.Operand,
                _ => ((ParenthesizedExpressionSyntax)owner).Expression
            };
        return owner;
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
