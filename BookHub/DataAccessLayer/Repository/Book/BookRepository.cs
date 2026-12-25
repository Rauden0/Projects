using System.Linq.Expressions;
using DataAccessLayer.Data;
using Microsoft.EntityFrameworkCore;

namespace DataAccessLayer.Repository.Book;

public class BookRepository : Repository<Models.Book>, IBookRepository
{
    public BookRepository(BookHubDbContext context) : base(context)
    {
    }

    public Task<List<Models.Book>> GetBooksByFilter(Expression<Func<Models.Book, bool>> predicate) =>
        Context.Books.Where(predicate).Include(b => b.Reviews).Include(b => b.Authors).Include(b => b.Genres).ToListAsync();

    public Task<Models.Book?> GetBookByIdwithAuthorAndGenre(int id) =>
        Context.Books.Include(b => b.Authors).Include(b => b.Genres).FirstOrDefaultAsync(b => b.Id == id);

    public Task<List<Models.Author>> GetAuthorsByListIds(List<int> ids) =>
        Context.Authors.Where(a => ids.Contains(a.Id)).ToListAsync();

    public Task<List<Models.Genre>> GetGenresByListIds(List<int> ids) =>
        Context.Genres.Where(g => ids.Contains(g.Id)).ToListAsync();

    // The check and the write are one statement, so parallel orders cannot both take the last copy.
    public async Task<bool> TryDecrementStockAsync(int id, int quantity) =>
        await Context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE Books SET StockQuantity = StockQuantity - {quantity} WHERE Id = {id} AND IsRemoved = 0 AND StockQuantity >= {quantity}") == 1;

    public async Task IncrementStockAsync(int id, int quantity) =>
        await Context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE Books SET StockQuantity = StockQuantity + {quantity} WHERE Id = {id}");
}