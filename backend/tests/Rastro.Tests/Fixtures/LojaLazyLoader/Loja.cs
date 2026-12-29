using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace LojaLazyLoader;

public class Cliente
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
}

// Lazy loading sem proxy: a navegação não é virtual, e o get chama o loader.
public class Pedido
{
    private readonly ILazyLoader? _loader;
    private Cliente? _cliente;

    public Pedido() { }
    private Pedido(ILazyLoader loader) => _loader = loader;

    public int Id { get; set; }
    public int ClienteId { get; set; }
    public Cliente? Cliente { get => _loader?.Load(this, ref _cliente); set => _cliente = value; }
}

public class LojaContext : DbContext
{
    public DbSet<Pedido> Pedidos { get; set; } = null!;
    public DbSet<Cliente> Clientes { get; set; } = null!;
}

public class PedidoService(LojaContext db)
{
    public List<string?> Listar() => db.Pedidos.ToList().Select(p => p.Cliente?.Nome).ToList();
}
