using Microsoft.EntityFrameworkCore;

namespace LojaSemLazy;

public class Cliente
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
}

public class Pedido
{
    public int Id { get; set; }
    public int ClienteId { get; set; }
    public virtual Cliente Cliente { get; set; } = null!;
}

// A navegação é virtual, mas ninguém liga o lazy loading (UseLazyLoadingProxies só aparece neste comentário).
public class LojaContext : DbContext
{
    public DbSet<Pedido> Pedidos { get; set; } = null!;
    public DbSet<Cliente> Clientes { get; set; } = null!;
}

public class PedidoService(LojaContext db)
{
    public async Task<List<string>> Listar()
    {
        var pedidos = await db.Pedidos.ToListAsync();
        return pedidos.Select(p => p.Cliente.Nome).ToList();
    }
}
