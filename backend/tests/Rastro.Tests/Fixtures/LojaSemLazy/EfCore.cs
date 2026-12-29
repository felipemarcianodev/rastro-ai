// Um pedaço mínimo do EF Core, com os mesmos nomes e namespaces, para a fixture compilar sem o pacote. O DbSet é
// IQueryable, como o de verdade: a lambda da consulta vira árvore de expressão, e a da lista em memória não.
using System.Collections;
using System.Linq.Expressions;

namespace Microsoft.EntityFrameworkCore
{
    public class DbContextOptionsBuilder { }

    public class ModelBuilder
    {
        public EntityTypeBuilder<T> Entity<T>() where T : class => new();
    }

    public class EntityTypeBuilder<T> where T : class
    {
        public NavigationBuilder Navigation<TProperty>(Expression<Func<T, TProperty>> navigation) => new();
    }

    public class NavigationBuilder
    {
        public NavigationBuilder IsRequired(bool required = true) => this;
        public NavigationBuilder AutoInclude(bool autoInclude = true) => this;
    }

    public class EntityEntry<T> where T : class
    {
        public CollectionEntry<TItem> Collection<TItem>(Expression<Func<T, IEnumerable<TItem>>> navigation) where TItem : class => new();
    }

    public class CollectionEntry<T> where T : class
    {
        public IQueryable<T> Query() => null!;
    }

    public abstract class DbContext
    {
        public DbSet<T> Set<T>() where T : class => null!;
        public EntityEntry<T> Entry<T>(T entity) where T : class => new();
        protected virtual void OnConfiguring(DbContextOptionsBuilder options) { }
        protected virtual void OnModelCreating(ModelBuilder modelBuilder) { }
    }

    public abstract class DbSet<T> : IQueryable<T> where T : class
    {
        public Type ElementType => typeof(T);
        public Expression Expression => null!;
        public IQueryProvider Provider => null!;
        public IEnumerator<T> GetEnumerator() => null!;
        IEnumerator IEnumerable.GetEnumerator() => null!;
        public Task<T?> FindAsync(params object[] keys) => Task.FromResult<T?>(null);
    }

    public static class ProxiesExtensions
    {
        public static DbContextOptionsBuilder UseLazyLoadingProxies(this DbContextOptionsBuilder options, bool useLazyLoadingProxies = true) => options;
    }

    public static class EntityFrameworkQueryableExtensions
    {
        public static IQueryable<T> AsNoTracking<T>(this IQueryable<T> source) => source;
        public static IQueryable<T> Include<T, TProperty>(this IQueryable<T> source, Expression<Func<T, TProperty>> path) => source;
        public static IQueryable<T> Include<T>(this IQueryable<T> source, string path) => source;
        public static Task<List<T>> ToListAsync<T>(this IQueryable<T> source) => Task.FromResult(source.ToList());
        public static Task LoadAsync<T>(this IQueryable<T> source) => Task.CompletedTask;
        public static Task<T> FirstAsync<T>(this IQueryable<T> source, Expression<Func<T, bool>> predicate) => Task.FromResult(source.First(predicate));
    }
}
