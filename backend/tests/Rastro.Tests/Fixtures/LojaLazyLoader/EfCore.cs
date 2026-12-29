// Um pedaço mínimo do EF Core com o ILazyLoader, para a fixture compilar sem o pacote.
using System.Collections;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;

namespace Microsoft.EntityFrameworkCore
{
    public abstract class DbContext { }

    public abstract class DbSet<T> : IQueryable<T> where T : class
    {
        public Type ElementType => typeof(T);
        public Expression Expression => null!;
        public IQueryProvider Provider => null!;
        public IEnumerator<T> GetEnumerator() => null!;
        IEnumerator IEnumerable.GetEnumerator() => null!;
    }
}

namespace Microsoft.EntityFrameworkCore.Infrastructure
{
    public interface ILazyLoader
    {
        void Load(object entity, [CallerMemberName] string navigationName = "");
    }

    public static class LazyLoaderExtensions
    {
        public static T? Load<T>(this ILazyLoader loader, object entity, ref T? field, [CallerMemberName] string navigationName = "") where T : class => field;
    }
}
