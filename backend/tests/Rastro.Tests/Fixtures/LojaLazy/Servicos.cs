using Microsoft.EntityFrameworkCore;

namespace LojaLazy;

public interface IRepository<T> where T : class
{
    Task<List<T>> GetAllAsync();
}

public class EfRepository<T>(LojaContext db) : IRepository<T> where T : class
{
    public async Task<List<T>> GetAllAsync() => await db.Set<T>().ToListAsync();
}

public class ClienteRepository(LojaContext db)
{
    public async Task<Cliente?> ObterAsync(int id) => await db.Clientes.FindAsync(id);
}

// O que precisa virar achado.
public class LazyService(LojaContext db, EfRepository<Pedido> repositorio)
{
    public async Task<List<PedidoDto>> MontarDto()
    {
        var pedidos = await db.Pedidos.AsNoTracking().Where(p => p.Id > 0).ToListAsync();
        return pedidos.Select(p => new PedidoDto(p.Id, p.Cliente.Nome)).ToList();
    }

    public async Task<List<string>> NoForeach()
    {
        var nomes = new List<string>();
        foreach (var pedido in await db.Pedidos.ToListAsync())
        {
            nomes.Add(pedido.Cliente.Nome);
            nomes.Add(pedido.Cliente.Id.ToString());
        }
        return nomes;
    }

    public async Task<List<string>> PeloRepositorio()
    {
        var pedidos = await repositorio.GetAllAsync();
        return pedidos.OrderBy(p => p.Id).Select(p => p.Cliente.Nome).ToList();
    }

    public async Task<List<string>> ItensDeUmPedido(int id)
    {
        var pedido = await db.Pedidos.Include(p => p.Itens).FirstAsync(p => p.Id == id);
        return pedido.Itens.Select(i => i.Produto.Nome).ToList();
    }

    // A primeira lista traz o cliente; a segunda, não.
    public async Task<int> DuasListas()
    {
        var completos = await db.Pedidos.Include(p => p.Cliente).ToListAsync();
        var crus = await db.Pedidos.ToListAsync();
        return completos.Select(p => p.Cliente.Nome).Count() + crus.Select(p => p.Cliente.Nome).Count();
    }

    public async Task<decimal> SomarItens()
    {
        var pedidos = await db.Pedidos.Include(p => p.Cliente).ToListAsync();
        return pedidos.Sum(p => p.Itens.Sum(i => i.Valor));
    }
}

// O que não pode virar achado.
public class SemProblemaService(LojaContext db, EfRepository<Cliente> clientes)
{
    public Task<List<List<string>>> ListaDentroDaProjecao() =>
        db.Produtos.Select(x => db.Pedidos.Where(p => p.Id == x.Id).ToList().Select(p => p.Cliente.Nome).ToList()).ToListAsync();

    public async Task<int> JuncaoComOutraLista()
    {
        var pedidos = await db.Pedidos.ToListAsync();
        var itens = await db.Itens.Include(i => i.Produto).ToListAsync();
        return pedidos.Join(itens, p => p.Id, i => i.Produto.Id, (p, i) => p.Id).Count();
    }

    public async Task<List<string>> ComAutoInclude()
    {
        var pedidos = await db.Pedidos.ToListAsync();
        return pedidos.Select(p => p.Endereco.Rua).ToList();
    }

    public async Task<List<string>> NavegacaoDeVolta(int id)
    {
        var pedido = await db.Pedidos.Include(p => p.Itens).FirstAsync(p => p.Id == id);
        return pedido.Itens.Select(i => i.Pedido.Observacao).ToList();
    }

    public async Task<List<string>> CarregadosPorOutroRepositorio()
    {
        await clientes.GetAllAsync();
        var pedidos = await db.Pedidos.ToListAsync();
        return pedidos.Select(p => p.Cliente.Nome).ToList();
    }

    public async Task<List<string>> CargaExplicita(int id)
    {
        var pedido = await db.Pedidos.Include(p => p.Itens).FirstAsync(p => p.Id == id);
        await db.Entry(pedido).Collection(p => p.Itens).Query().Include(i => i.Produto).LoadAsync();
        return pedido.Itens.Select(i => i.Produto.Nome).ToList();
    }

    public List<string> ConsultaAlteradaPorRef()
    {
        var consulta = db.Pedidos.AsQueryable();
        Completar(ref consulta);
        return consulta.ToList().Select(p => p.Cliente.Nome).ToList();
    }

    private static void Completar(ref IQueryable<Pedido> consulta) => consulta = consulta.Include(p => p.Cliente);

    public async Task<List<PedidoDto>> ComInclude()
    {
        var pedidos = await db.Pedidos.Include(p => p.Cliente).ToListAsync();
        return pedidos.Select(p => new PedidoDto(p.Id, p.Cliente.Nome)).ToList();
    }

    public async Task<List<string>> ComIncludePorTexto()
    {
        var pedidos = await db.Pedidos.Include("Itens.Produto").ToListAsync();
        return pedidos.SelectMany(p => p.Itens).Select(i => i.Produto.Nome).ToList();
    }

    public Task<List<PedidoDto>> ProjetadoNaConsulta() =>
        db.Pedidos.Select(p => new PedidoDto(p.Id, p.Cliente.Nome)).ToListAsync();

    public async Task<string> UmPedidoSo(int id)
    {
        var pedido = await db.Pedidos.FirstAsync(p => p.Id == id);
        return pedido.Cliente.Nome;
    }

    public async Task<List<string>> SoCampos()
    {
        var pedidos = await db.Pedidos.ToListAsync();
        return pedidos.Select(p => p.Observacao).ToList();
    }

    public async Task<List<string>> ClientesJaCarregados()
    {
        var clientes = await db.Clientes.ToListAsync();
        var pedidos = await db.Pedidos.ToListAsync();
        return pedidos.Select(p => p.Cliente.Nome + clientes.Count).ToList();
    }

    public async Task<List<string>> ConsultaReatribuida(bool completo)
    {
        IQueryable<Pedido> consulta = db.Pedidos;
        if (completo) consulta = consulta.Include(p => p.Cliente);
        var pedidos = await consulta.ToListAsync();
        return pedidos.Select(p => p.Cliente.Nome).ToList();
    }

    public List<string> ListaRecebida(List<Pedido> pedidos) => pedidos.Select(p => p.Cliente.Nome).ToList();

    public async Task TrocarCliente(Cliente novo)
    {
        foreach (var pedido in await db.Pedidos.ToListAsync()) pedido.Cliente = novo;
    }
}

// Consulta explícita dentro da lambda de um LINQ.
public class LambdaService(LojaContext db, ClienteRepository clientes)
{
    public async Task<Cliente?[]> PeloRepositorio(List<int> ids) =>
        await Task.WhenAll(ids.Select(id => clientes.ObterAsync(id)));

    public List<string> Direta(List<int> ids) =>
        ids.Select(id => db.Clientes.First(c => c.Id == id).Nome).ToList();

    public void NoForEachDaLista(List<int> ids) => ids.ForEach(id => db.Clientes.First(c => c.Id == id));

    // A lambda só monta a consulta: a ida ao banco é uma, no ToList.
    public List<Pedido> ConsultaMontada(List<int> ids) =>
        ids.Aggregate(db.Pedidos.Where(p => false), (consulta, id) => consulta.Union(db.Pedidos.Where(p => p.Id == id))).ToList();

    // Vira uma consulta só: o EF traduz a lambda, com a subconsulta dentro.
    public Task<List<Pedido>> SubconsultaTraduzida() =>
        db.Pedidos.Where(p => db.Clientes.Any(c => c.Id == p.ClienteId) && p.Itens.Any(i => db.Produtos.Any(x => x.Id == i.ProdutoId))).ToListAsync();

    public Cliente ForaDaLambda(List<int> ids)
    {
        var cliente = db.Clientes.First(c => c.Id == 1);
        return ids.Select(id => cliente).First();
    }
}
