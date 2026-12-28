using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Rastro.Extractor;

// Um valor entregue a outro método do código: Item é a expressão entregue (nula no grupo de métodos, que recebe o
// item direto do LINQ), Reader é o método que a recebe e Parameter, o parâmetro dele.
internal sealed record ItemPass(ExpressionSyntax At, ExpressionSyntax? Item, MethodBody Reader, ParameterSyntax Parameter);

// Acha as entregas de um método: ParaDto(p), p.ParaDto(), new PedidoDto(p) e pedidos.Select(ParaDto).
internal sealed class ItemPassFinder(FlowWalker walker)
{
    private readonly Dictionary<SyntaxNode, MethodBody> _readers = [];

    public async Task<List<ItemPass>> FindAsync(MethodBody body, CancellationToken ct)
    {
        var passes = new List<ItemPass>();
        foreach (var expression in body.Node.DescendantNodesAndSelf().OfType<ExpressionSyntax>())
        {
            if (LinqLambda.FindMethodGroup(expression, body.Model, ct) is { } group)
                await AddAsync(expression, null, group, group.ReducedFrom is null ? 0 : 1);
            else if (expression is InvocationExpressionSyntax or BaseObjectCreationExpressionSyntax)
                foreach (var (method, argument) in ReadArguments(body.Model.GetOperation(expression, ct)))
                    if (argument is { Value.Syntax: IdentifierNameSyntax item, Parameter: { } parameter })
                        await AddAsync(expression, item, method, parameter.Ordinal);
        }
        return passes;

        async Task AddAsync(ExpressionSyntax at, ExpressionSyntax? item, IMethodSymbol method, int position)
        {
            // Pela interface, vale a implementação que o percurso do fluxo resolveu.
            var target = walker.TargetOf(at) is { } id && walker.Methods.TryGetValue(id, out var resolved) ? resolved : method.ReducedFrom ?? method;
            // Método virtual: a sobrescrita que roda pode não ler nada. Parâmetro reatribuído: já não é o item da lista.
            if (target.IsVirtual || position >= target.Parameters.Length) return;
            if (await LoadAsync(target, ct) is { } reader
                && target.Parameters[position].DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(ct) is ParameterSyntax parameter
                && !EfQuerySource.IsWritten(parameter.Identifier.ValueText, reader.Node))
                passes.Add(new ItemPass(at, item, reader, parameter));
        }
    }

    // Os argumentos com o parâmetro de cada um; na extensão (p.ParaDto()), o p é o primeiro.
    private static IEnumerable<(IMethodSymbol Method, IArgumentOperation Argument)> ReadArguments(IOperation? call) => call switch
    {
        IInvocationOperation invocation => invocation.Arguments.Select(a => (invocation.TargetMethod, a)),
        IObjectCreationOperation { Constructor: { } constructor } creation => creation.Arguments.Select(a => (constructor, a)),
        _ => []
    };

    private async Task<MethodBody?> LoadAsync(IMethodSymbol method, CancellationToken ct)
    {
        if (walker.BodyOf(method) is not { } body) return null;
        if (_readers.TryGetValue(body.Node, out var known)) return known;
        return await body.Document.GetSemanticModelAsync(ct) is { } model ? _readers[body.Node] = new MethodBody(method, body.Node, model) : null;
    }
}
