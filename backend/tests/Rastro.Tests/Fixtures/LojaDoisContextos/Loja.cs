using Microsoft.EntityFrameworkCore;

namespace LojaDoisContextos;

public class Cliente
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
}

public class Pedido
{
    public int Id { get; set; }
    public virtual Cliente Cliente { get; set; } = null!;
}

public abstract class LojaContext : DbContext
{
    public DbSet<Pedido> Pedidos { get; set; } = null!;
    public DbSet<Cliente> Clientes { get; set; } = null!;
}

public class VendasContext : LojaContext;

public class CobrancaContext : LojaContext
{
    protected override void OnConfiguring(DbContextOptionsBuilder options) => options.UseLazyLoadingProxies();
}

public class RelatorioContext : LojaContext;

public class EstoqueContext : LojaContext;

public class Servicos
{
    public Servicos AddDbContext<T>(Action<DbContextOptionsBuilder> configurar) where T : DbContext => this;
    public Servicos AddSqlServer<T>(string conexao, Action<DbContextOptionsBuilder> configurar) where T : DbContext => this;
}

public static class Inicio
{
    public static void Registrar(Servicos servicos) =>
        servicos.AddDbContext<VendasContext>(o => o.UseLazyLoadingProxies()).AddDbContext<RelatorioContext>(o => { })
            .AddSqlServer<EstoqueContext>("", o => o.UseLazyLoadingProxies());
}

public class PedidoService(VendasContext vendas, CobrancaContext cobranca, RelatorioContext relatorio, EstoqueContext estoque)
{
    public List<string> PeloRegistro() => vendas.Pedidos.ToList().Select(p => p.Cliente.Nome).ToList();
    public List<string> PeloOnConfiguring() => cobranca.Set<Pedido>().ToList().Select(p => p.Cliente.Nome).ToList();
    public List<string> PeloSqlServer() => estoque.Pedidos.ToList().Select(p => p.Cliente.Nome).ToList();
    public List<string> SemProxies() => relatorio.Pedidos.ToList().Select(p => p.Cliente.Nome).ToList();
}
