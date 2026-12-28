using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Rastro.Extractor;

// O que o código da solution diz sobre o lazy loading do EF Core: se os proxies estão ligados
// (UseLazyLoadingProxies), se alguém o desliga (LazyLoadingEnabled = false) e as navegações que o modelo sempre
// traz (AutoInclude). Só a sintaxe: a configuração costuma estar num projeto que o fluxo não percorre.
internal sealed record LazyLoadingSettings(bool ProxiesEnabled, bool Disabled, IReadOnlySet<string> AutoIncluded)
{
    private const string Proxies = "UseLazyLoadingProxies";
    private const string EnabledFlag = "LazyLoadingEnabled";
    private const string AutoInclude = "AutoInclude";

    public static async Task<LazyLoadingSettings> ReadAsync(Solution solution, CancellationToken ct)
    {
        var (proxies, disabled, autoIncluded) = (false, false, new HashSet<string>(StringComparer.Ordinal));
        foreach (var document in solution.Projects.SelectMany(p => p.Documents))
        {
            var text = (await document.GetTextAsync(ct)).ToString();
            if (!text.Contains(Proxies, StringComparison.Ordinal) && !text.Contains(EnabledFlag, StringComparison.Ordinal)
                && !text.Contains(AutoInclude, StringComparison.Ordinal)) continue;
            if (await document.GetSyntaxRootAsync(ct) is not { } root) continue;

            var calls = root.DescendantNodes().OfType<InvocationExpressionSyntax>().ToList();
            proxies |= calls.Any(c => NameOf(c) == Proxies && !c.ArgumentList.Arguments.Any(a => a.Expression.IsKind(SyntaxKind.FalseLiteralExpression)));
            disabled |= root.DescendantNodes().OfType<AssignmentExpressionSyntax>().Any(IsTurnedOff);
            autoIncluded.UnionWith(calls.Where(c => NameOf(c) == AutoInclude).SelectMany(ReadNavigation));
        }
        return new LazyLoadingSettings(proxies, disabled, autoIncluded);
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
