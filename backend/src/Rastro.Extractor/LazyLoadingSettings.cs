using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Rastro.Extractor;

// O que o código da solution diz sobre o lazy loading do EF Core: se os proxies estão ligados
// (UseLazyLoadingProxies) e em que DbContext, se alguém o desliga (LazyLoadingEnabled = false) e as navegações que o modelo sempre
// traz (AutoInclude). Só a sintaxe: a configuração costuma estar num projeto que o fluxo não percorre.
// ProxiesEverywhere é a ligação que não diz de que contexto é: vale para todos.
internal sealed record LazyLoadingSettings(bool ProxiesEverywhere, IReadOnlySet<string> ProxyContexts, bool Disabled, IReadOnlySet<string> AutoIncluded)
{
    private const string Proxies = "UseLazyLoadingProxies";
    private const string EnabledFlag = "LazyLoadingEnabled";
    private const string AutoInclude = "AutoInclude";

    public static async Task<LazyLoadingSettings> ReadAsync(Solution solution, CancellationToken ct)
    {
        var (everywhere, disabled) = (false, false);
        var (contexts, autoIncluded) = (new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal));
        foreach (var document in solution.Projects.SelectMany(p => p.Documents))
        {
            var text = (await document.GetTextAsync(ct)).ToString();
            if (!text.Contains(Proxies, StringComparison.Ordinal) && !text.Contains(EnabledFlag, StringComparison.Ordinal)
                && !text.Contains(AutoInclude, StringComparison.Ordinal)) continue;
            if (await document.GetSyntaxRootAsync(ct) is not { } root) continue;

            var calls = root.DescendantNodes().OfType<InvocationExpressionSyntax>().ToList();
            foreach (var call in calls.Where(c => NameOf(c) == Proxies && !c.ArgumentList.Arguments.Any(a => a.Expression.IsKind(SyntaxKind.FalseLiteralExpression))))
            {
                var named = ReadContexts(call);
                everywhere |= named.Count == 0;
                contexts.UnionWith(named);
            }
            disabled |= root.DescendantNodes().OfType<AssignmentExpressionSyntax>().Any(IsTurnedOff);
            autoIncluded.UnionWith(calls.Where(c => NameOf(c) == AutoInclude).SelectMany(ReadNavigation));
        }
        return new LazyLoadingSettings(everywhere, contexts, disabled, autoIncluded);
    }

    // context é o nome do DbContext e o das bases dele; vazio quando não se sabe qual é, e basta um contexto ligado.
    public bool IsProxied(IReadOnlyList<string> context) =>
        ProxiesEverywhere || (context.Count == 0 ? ProxyContexts.Count > 0 : context.Any(ProxyContexts.Contains));

    // O contexto da ligação: a classe do OnConfiguring, o tipo do registro em volta (AddDbContext<LojaContext>,
    // AddSqlServer<LojaContext>) ou o do new DbContextOptionsBuilder<LojaContext>(). Vazio quando não dá para saber
    // (método auxiliar, ou o T de um método genérico).
    private static IReadOnlyList<string> ReadContexts(InvocationExpressionSyntax proxies)
    {
        var method = proxies.FirstAncestorOrSelf<MethodDeclarationSyntax>();
        if (method is { Identifier.ValueText: "OnConfiguring", Parent: TypeDeclarationSyntax owner }) return [owner.Identifier.ValueText];
        var generics = method?.TypeParameterList?.Parameters.Select(p => p.Identifier.ValueText).ToHashSet(StringComparer.Ordinal) ?? [];
        var registered = proxies.Ancestors().OfType<InvocationExpressionSyntax>()
            .Select(c => c.Expression is MemberAccessExpressionSyntax access ? access.Name : c.Expression)
            .OfType<GenericNameSyntax>().FirstOrDefault(n => n.Identifier.ValueText.StartsWith("Add", StringComparison.Ordinal));
        var built = proxies.Expression.DescendantNodes().OfType<ObjectCreationExpressionSyntax>().Select(c => c.Type).OfType<GenericNameSyntax>()
            .FirstOrDefault(n => n.Identifier.ValueText == "DbContextOptionsBuilder");
        var names = (registered ?? built)?.TypeArgumentList.Arguments.Select(a => a.ToString().Split('.')[^1]).ToList() ?? [];
        return names.Any(generics.Contains) ? [] : names;
    }

    private static bool IsTurnedOff(AssignmentExpressionSyntax assignment) =>
        assignment.Left is MemberAccessExpressionSyntax { Name.Identifier.ValueText: EnabledFlag }
        && assignment.Right.IsKind(SyntaxKind.FalseLiteralExpression);

    // Navigation(p => p.Cliente).IsRequired().AutoInclude(): o nome está na chamada Navigation, mais atrás na cadeia.
    private static IEnumerable<string> ReadNavigation(InvocationExpressionSyntax autoInclude)
    {
        var call = autoInclude;
        while (call.Expression is MemberAccessExpressionSyntax { Expression: InvocationExpressionSyntax previous })
        {
            call = previous;
            if (NameOf(call) == "Navigation") return EfIncludes.ReadNames(call) ?? [];
        }
        return [];
    }

    private static string? NameOf(InvocationExpressionSyntax call) =>
        (call.Expression as MemberAccessExpressionSyntax)?.Name.Identifier.ValueText;
}
