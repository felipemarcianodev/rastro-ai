using Rastro.Core.Graph;
using Rastro.Core.Localization;
using Rastro.Extractor;

namespace Rastro.Tests.Extractor;

// Cenários EXT-DBF-040 em diante: o N+1 na lambda de um LINQ em memória e o que nasce do lazy loading (Fase 69),
// sobre as fixtures fictícias LojaLazy (proxies), LojaLazyLoader (ILazyLoader) e LojaSemLazy (desligado).
public class LazyLoadingInspectorTests
{
    private const string LazyText = "com o lazy loading ligado e sem Include";

    private static async Task<List<Finding>> LoopsAsync(string entry, string fixture = "LojaLazy", UiLanguage language = UiLanguage.Portuguese)
    {
        var graph = await FlowExtractor.ExtractAsync(FixtureWorkspace.Load(fixture), entry,
            new ExtractionOptions { Language = language, BaseDirectory = FixtureWorkspace.FixturesRoot });
        return graph.Findings!.Where(f => f.Kind == FindingKind.QueryInLoop).ToList();
    }

    [Theory] // EXT-DBF-040
    [InlineData("LojaLazy")]
    [InlineData("LojaLazyLoader")]
    [InlineData("LojaSemLazy")]
    [InlineData("LojaDoisContextos")]
    public async Task Fixture_Compila(string fixture) => await FixtureWorkspace.AssertCompilesAsync(FixtureWorkspace.Load(fixture));

    [Theory] // EXT-DBF-041
    [InlineData("LambdaService.PeloRepositorio", "chama ClienteRepository.ObterAsync dentro de um laço")]
    [InlineData("LambdaService.Direta", "consulta Clientes dentro de um laço")]
    [InlineData("LambdaService.NoForEachDaLista", "consulta Clientes dentro de um laço")]
    public async Task ConsultaNaLambdaDeUmLinqEmMemoria_ViraNMaisUm(string entry, string expected)
    {
        var finding = Assert.Single(await LoopsAsync(entry));
        Assert.Equal("Clientes", finding.Target);
        Assert.Contains(expected, finding.Message);
    }

    [Theory] // EXT-DBF-042
    [InlineData("LambdaService.SubconsultaTraduzida")]
    [InlineData("LambdaService.ForaDaLambda")]
    [InlineData("LambdaService.ConsultaMontada")]
    public async Task ConsultaTraduzidaParaSqlOuForaDaLambda_NaoViraNMaisUm(string entry) => Assert.Empty(await LoopsAsync(entry));

    [Theory] // EXT-DBF-043
    [InlineData("LazyService.MontarDto", "Pedido.Cliente", "Clientes")]
    [InlineData("LazyService.NoForeach", "Pedido.Cliente", "Clientes")]
    [InlineData("LazyService.PeloRepositorio", "Pedido.Cliente", "Clientes")]
    [InlineData("LazyService.ItensDeUmPedido", "Item.Produto", "Produtos")]
    [InlineData("LazyService.DuasListas", "Pedido.Cliente", "Clientes")]
    [InlineData("LazyService.SomarItens", "Pedido.Itens", "Itens")]
    public async Task NavegacaoLidaPorItemSemInclude_ViraNMaisUmUmaVez(string entry, string navigation, string table)
    {
        var finding = Assert.Single(await LoopsAsync(entry));
        Assert.Equal(table, finding.Target);
        Assert.Contains($"{entry} lê {navigation} de cada item", finding.Message);
        Assert.Contains(LazyText, finding.Message);
        Assert.NotNull(finding.Location);
    }

    [Theory] // EXT-DBF-044
    [InlineData("SemProblemaService.ComInclude")]
    [InlineData("SemProblemaService.ComIncludePorTexto")]
    [InlineData("SemProblemaService.ProjetadoNaConsulta")]
    [InlineData("SemProblemaService.UmPedidoSo")]
    [InlineData("SemProblemaService.SoCampos")]
    [InlineData("SemProblemaService.ClientesJaCarregados")]
    [InlineData("SemProblemaService.ConsultaReatribuida")]
    [InlineData("SemProblemaService.ListaRecebida")]
    [InlineData("SemProblemaService.TrocarCliente")]
    [InlineData("SemProblemaService.ListaDentroDaProjecao")]
    [InlineData("SemProblemaService.JuncaoComOutraLista")]
    [InlineData("SemProblemaService.ComAutoInclude")]
    [InlineData("SemProblemaService.NavegacaoDeVolta")]
    [InlineData("SemProblemaService.CarregadosPorOutroRepositorio")]
    [InlineData("SemProblemaService.CargaExplicita")]
    [InlineData("SemProblemaService.ConsultaAlteradaPorRef")]
    public async Task NavegacaoTrazidaOuSemProva_NaoEAchado(string entry) => Assert.Empty(await LoopsAsync(entry));

    [Fact] // EXT-DBF-045
    public async Task LazyLoadingDesligado_NaoEAchado() => Assert.Empty(await LoopsAsync("PedidoService.Listar", "LojaSemLazy"));

    [Fact] // EXT-DBF-046
    public async Task LazyLoaderNaEntidade_ViraNMaisUmSemProxy()
    {
        var finding = Assert.Single(await LoopsAsync("PedidoService.Listar", "LojaLazyLoader"));
        Assert.Contains("lê Pedido.Cliente de cada item", finding.Message);
    }

    [Fact] // EXT-DBF-048
    public async Task VariavelQueSeRefereASiMesma_NaoGiraSemFim()
    {
        // Código que não compila também chega ao extrator: a análise precisa terminar.
        const string code = """
            namespace LojaLazy;
            public class CicloService
            {
                public object Ciclo()
                {
                    System.Linq.IQueryable<Pedido> q = q.Where(p => p.Id > 0);
                    var lista = q.ToList();
                    return lista.Select(p => p.Cliente.Nome).ToList();
                }
            }
            """;
        var project = FixtureWorkspace.Load("LojaLazy").Projects.Single();
        var solution = project.AddDocument("Ciclo.cs", code, filePath: Path.Combine(FixtureWorkspace.FixturesRoot, "LojaLazy", "Ciclo.cs")).Project.Solution;

        var graph = await FlowExtractor.ExtractAsync(solution, "CicloService.Ciclo", new ExtractionOptions { BaseDirectory = FixtureWorkspace.FixturesRoot });

        Assert.DoesNotContain(graph.Findings!, f => f.Kind == FindingKind.QueryInLoop);
    }

    [Theory] // EXT-DBF-047
    [InlineData(UiLanguage.English, "reads Pedido.Cliente for each item inside a loop, with lazy loading on")]
    [InlineData(UiLanguage.Spanish, "lee Pedido.Cliente de cada elemento dentro de un bucle, con lazy loading activado")]
    public async Task Mensagem_SaiNoIdiomaPedido(UiLanguage language, string expected) =>
        Assert.Contains(expected, Assert.Single(await LoopsAsync("LazyService.MontarDto", language: language)).Message);

    [Theory] // EXT-DBF-049
    [InlineData("OutroMetodoService.PeloGrupo", "chama Conversoes.ParaDto dentro de um laço, e Conversoes.ParaDto lê Pedido.Cliente")]
    [InlineData("OutroMetodoService.PelaExtensao", "chama Conversoes.ParaDto dentro de um laço, e Conversoes.ParaDto lê Pedido.Cliente")]
    [InlineData("OutroMetodoService.PeloConstrutor", "chama new PedidoResumo dentro de um laço, e new PedidoResumo lê Pedido.Cliente")]
    [InlineData("OutroMetodoService.PelaInterface", "chama PedidoMapper.Mapear dentro de um laço, e PedidoMapper.Mapear lê Pedido.Cliente")]
    [InlineData("OutroMetodoService.EmDoisSaltos", "chama Conversoes.ParaResumo dentro de um laço, e new PedidoResumo lê Pedido.Cliente")]
    public async Task NavegacaoLidaNoMetodoQueRecebeOItem_ViraNMaisUmEmQuemPercorre(string entry, string expected)
    {
        var finding = Assert.Single(await LoopsAsync(entry));
        Assert.Equal("Clientes", finding.Target);
        Assert.Contains($"{entry} {expected}", finding.Message);
        Assert.Contains(entry.Split('.')[1], finding.NodeId);
    }

    [Theory] // EXT-DBF-050
    [InlineData("OutroMetodoSemProblemaService.ComInclude")]
    [InlineData("OutroMetodoSemProblemaService.SoCampos")]
    [InlineData("OutroMetodoSemProblemaService.UmPedidoSo")]
    [InlineData("OutroMetodoSemProblemaService.OutroParametro")]
    [InlineData("OutroMetodoSemProvaService.MetodoVirtual")]
    public async Task ItemEntregueSemLeituraPreguicosa_NaoEAchado(string entry) => Assert.Empty(await LoopsAsync(entry));

    [Theory] // EXT-DBF-050
    [InlineData("OutroMetodoSemProvaService.CarregadoNoMeio")]
    [InlineData("OutroMetodoSemProvaService.ParametroReatribuido")]
    public async Task ItemRecarregadoNoCaminho_SoApontaAConsultaExplicita(string entry) =>
        Assert.DoesNotContain(await LoopsAsync(entry), f => f.Message.Contains(LazyText));

    [Theory] // EXT-DBF-051
    [InlineData("ConsultaService.NavegacaoNoSelect", "lê Pedido.Cliente de cada item", "Clientes")]
    [InlineData("ConsultaService.NavegacaoNoSegundoFrom", "lê Item.Produto de cada item", "Produtos")]
    [InlineData("ConsultaService.ConsultaNoSelect", "consulta Clientes dentro de um laço", "Clientes")]
    [InlineData("ConsultaService.PeloGrupo", "chama ClienteRepository.ObterAsync dentro de um laço", "Clientes")]
    public async Task SintaxeDeConsultaEGrupoDeMetodos_ContamComoLaco(string entry, string expected, string table)
    {
        var finding = Assert.Single(await LoopsAsync(entry));
        Assert.Equal(table, finding.Target);
        Assert.Contains(expected, finding.Message);
    }

    [Theory] // EXT-DBF-052
    [InlineData("ConsultaService.TudoTraduzido")]
    [InlineData("ConsultaService.SubconsultaTraduzida")]
    [InlineData("ConsultaService.SobreUmaTask")]
    [InlineData("ConsultaService.ListaDoFrom")]
    [InlineData("ConsultaService.ListaDoJoin")]
    public async Task ConsultaTraduzidaOuListaLidaUmaVez_NaoContaComoLaco(string entry) => Assert.Empty(await LoopsAsync(entry));

    [Theory] // EXT-DBF-053
    [InlineData("PedidoService.PeloRegistro", 1)]
    [InlineData("PedidoService.PeloOnConfiguring", 1)]
    [InlineData("PedidoService.PeloSqlServer", 1)]
    [InlineData("PedidoService.SemProxies", 0)]
    public async Task ProxiesDeUmContexto_NaoValemParaOutro(string entry, int expected) =>
        Assert.Equal(expected, (await LoopsAsync(entry, "LojaDoisContextos")).Count);

    [Fact] // EXT-DBF-054
    public async Task GrupoDeMetodos_ViraPassoDoFluxo()
    {
        var graph = await FlowExtractor.ExtractAsync(FixtureWorkspace.Load("LojaLazy"), "ConsultaService.PeloGrupo",
            new ExtractionOptions { BaseDirectory = FixtureWorkspace.FixturesRoot });

        Assert.Contains(graph.Nodes, n => n.Label == "ClienteRepository.ObterAsync");
    }
}
