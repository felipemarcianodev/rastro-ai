using Microsoft.EntityFrameworkCore;

namespace LojaLazy;

public class PedidoResumo
{
    public PedidoResumo(Pedido pedido)
    {
        Id = pedido.Id;
        Cliente = pedido.Cliente.Nome;
    }

    public int Id { get; }
    public string Cliente { get; }
}

public interface IPedidoMapper
{
    PedidoDto Mapear(Pedido pedido);
}

public class PedidoMapper : IPedidoMapper
{
    public PedidoDto Mapear(Pedido pedido) => new(pedido.Id, pedido.Cliente.Nome);
}

public static class Conversoes
{
    public static PedidoDto ParaDto(this Pedido pedido) => new(pedido.Id, pedido.Cliente.Nome);
    public static PedidoResumo ParaResumo(Pedido pedido) => new PedidoResumo(pedido);
    public static int LerId(Pedido pedido) => pedido.Id;
    public static string LerSegundo(Pedido primeiro, Pedido segundo) => primeiro.Id + segundo.Cliente.Nome;
}

// A navegação é lida em outro método, que recebe o item: precisa virar achado no método que percorre a lista.
public class OutroMetodoService(LojaContext db, IPedidoMapper mapper)
{
    public async Task<List<PedidoDto>> PeloGrupo()
    {
        var pedidos = await db.Pedidos.ToListAsync();
        return pedidos.Select(Conversoes.ParaDto).ToList();
    }

    public async Task<List<PedidoDto>> PelaExtensao()
    {
        var pedidos = await db.Pedidos.ToListAsync();
        return pedidos.Select(p => p.ParaDto()).ToList();
    }

    public async Task<List<PedidoResumo>> PeloConstrutor()
    {
        var pedidos = await db.Pedidos.ToListAsync();
        return pedidos.Select(p => new PedidoResumo(p)).ToList();
    }

    public async Task<List<PedidoDto>> PelaInterface()
    {
        var saida = new List<PedidoDto>();
        foreach (var pedido in await db.Pedidos.ToListAsync()) saida.Add(mapper.Mapear(pedido));
        return saida;
    }

    public async Task<List<PedidoResumo>> EmDoisSaltos()
    {
        var pedidos = await db.Pedidos.ToListAsync();
        return pedidos.Select(Conversoes.ParaResumo).ToList();
    }
}

public class OutroMetodoSemProblemaService(LojaContext db)
{
    public async Task<List<PedidoDto>> ComInclude()
    {
        var pedidos = await db.Pedidos.Include(p => p.Cliente).ToListAsync();
        return pedidos.Select(Conversoes.ParaDto).ToList();
    }

    public async Task<List<int>> SoCampos()
    {
        var pedidos = await db.Pedidos.ToListAsync();
        return pedidos.Select(Conversoes.LerId).ToList();
    }

    public async Task<PedidoDto> UmPedidoSo(int id)
    {
        var pedido = await db.Pedidos.FirstAsync(p => p.Id == id);
        return pedido.ParaDto();
    }

    // O item vai no primeiro parâmetro, e a navegação lida é a do segundo, que é um pedido só.
    public async Task<List<string>> OutroParametro(int id)
    {
        var completo = await db.Pedidos.Include(p => p.Cliente).FirstAsync(p => p.Id == id);
        var pedidos = await db.Pedidos.ToListAsync();
        return pedidos.Select(p => Conversoes.LerSegundo(p, completo)).ToList();
    }
}

public class Leitor
{
    public virtual string Ler(Pedido pedido) => pedido.Cliente.Nome;
}

public class LeitorDeId : Leitor
{
    public override string Ler(Pedido pedido) => pedido.Id.ToString();
}

public class OutroMetodoSemProvaService(LojaContext db, Leitor leitor)
{
    // O método do meio carrega os clientes: o EF já liga as entidades na memória.
    public List<PedidoResumo> CarregadoNoMeio() => db.Pedidos.ToList().Select(Converter).ToList();

    private PedidoResumo Converter(Pedido pedido)
    {
        db.Clientes.ToList();
        return new PedidoResumo(pedido);
    }

    public List<string> ParametroReatribuido() => db.Pedidos.ToList().Select(p => LerDeNovo(p)).ToList();

    private string LerDeNovo(Pedido pedido)
    {
        pedido = db.Pedidos.Include(p => p.Cliente).First(p => p.Id == pedido.Id);
        return pedido.Cliente.Nome;
    }

    public List<string> MetodoVirtual() => db.Pedidos.ToList().Select(p => leitor.Ler(p)).ToList();
}

public static class ConsultaDeTarefa
{
    public static async Task<R> SelectMany<T, C, R>(this Task<T> origem, Func<T, Task<C>> proxima, Func<T, C, R> juntar)
    {
        var valor = await origem;
        return juntar(valor, await proxima(valor));
    }
}

// A sintaxe de consulta e o grupo de métodos.
public class ConsultaService(LojaContext db, ClienteRepository clientes)
{
    public async Task<List<string>> NavegacaoNoSelect()
    {
        var pedidos = await db.Pedidos.ToListAsync();
        return (from p in pedidos where p.Id > 0 select p.Cliente.Nome).ToList();
    }

    public async Task<List<string>> NavegacaoNoSegundoFrom()
    {
        var pedidos = await db.Pedidos.Include(p => p.Itens).ToListAsync();
        return (from p in pedidos from i in p.Itens select i.Produto.Nome).ToList();
    }

    public List<string> ConsultaNoSelect(List<int> ids) =>
        (from id in ids select db.Clientes.First(c => c.Id == id).Nome).ToList();

    public async Task<Cliente?[]> PeloGrupo(List<int> ids) => await Task.WhenAll(ids.Select(clientes.ObterAsync));

    // Vira uma consulta só.
    public Task<List<string>> TudoTraduzido() => (from p in db.Pedidos where p.Id > 0 select p.Cliente.Nome).ToListAsync();

    public Task<List<Pedido>> SubconsultaTraduzida() =>
        (from p in db.Pedidos where db.Clientes.Any(c => c.Id == p.ClienteId) select p).ToListAsync();

    // O from sobre uma Task encadeia duas chamadas: não percorre lista.
    public Task<int> SobreUmaTask(int id) =>
        from a in clientes.ObterAsync(id) from b in clientes.ObterAsync(a!.Id) select b!.Id;

    // A lista do primeiro from roda uma vez.
    public List<int> ListaDoFrom() => (from p in db.Pedidos.ToList() select p.Id).ToList();

    // A do join também.
    public List<int> ListaDoJoin(List<int> ids) =>
        (from id in ids join c in db.Clientes.ToList() on id equals c.Id select c.Id).ToList();
}
