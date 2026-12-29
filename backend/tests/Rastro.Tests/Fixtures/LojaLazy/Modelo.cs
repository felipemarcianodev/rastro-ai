using Microsoft.EntityFrameworkCore;

namespace LojaLazy;

public class Cliente
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
}

public class Produto
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
}

public class Item
{
    public int Id { get; set; }
    public int PedidoId { get; set; }
    public int ProdutoId { get; set; }
    public decimal Valor { get; set; }
    public virtual Pedido Pedido { get; set; } = null!;
    public virtual Produto Produto { get; set; } = null!;
}

public class Pedido
{
    public int Id { get; set; }
    public int ClienteId { get; set; }
    public virtual string Observacao { get; set; } = "";
    public virtual Cliente Cliente { get; set; } = null!;
    public virtual ICollection<Item> Itens { get; set; } = [];
    public int EnderecoId { get; set; }
    public virtual Endereco Endereco { get; set; } = null!;
}

public class Endereco
{
    public int Id { get; set; }
    public string Rua { get; set; } = "";
}

public record PedidoDto(int Id, string Cliente);

public class LojaContext : DbContext
{
    public DbSet<Pedido> Pedidos { get; set; } = null!;
    public DbSet<Cliente> Clientes { get; set; } = null!;
    public DbSet<Item> Itens { get; set; } = null!;
    public DbSet<Produto> Produtos { get; set; } = null!;
    public DbSet<Endereco> Enderecos { get; set; } = null!;

    protected override void OnConfiguring(DbContextOptionsBuilder options) => options.UseLazyLoadingProxies();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<Pedido>().Navigation(p => p.Endereco).IsRequired().AutoInclude();
}
