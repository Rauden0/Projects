using BusinessLayer.Dto.Book;
using BusinessLayer.Dto.GlobalSearch;
using BusinessLayer.Service;
using LanguageExt.Common;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using SQLitePCL;

namespace BusinessLayer.Cache;

public class CachedBookService : IBookService
{
    private readonly IBookService _inner;
    private readonly IMemoryCache _cache;
    private const string CachePrefix = "BOOK_";
    private const string VersionKey = "BOOK_VERSION";
    private readonly CacheSettings _settings;

    public CachedBookService(IBookService inner, IMemoryCache cache, IOptions<CacheSettings> settings)
    {
        _inner = inner;
        _cache = cache;
        _settings = settings.Value;
    }

    // Lists are cached under a version, so that one change makes all of them out of date.
    private Guid ListVersion => _cache.GetOrCreate(VersionKey, _ => Guid.NewGuid());

    private void Invalidate(int? id = null)
    {
        if (id != null)
            _cache.Remove($"{CachePrefix}{id}");
        _cache.Remove(VersionKey);
    }

    public async Task<Result<BookDto>> GetBook(int id)
    {
        return await _cache.GetOrCreateAsync($"{CachePrefix}{id}", entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _settings.BookDetail;
            return _inner.GetBook(id);
        });
    }

    public async Task<Result<List<BookDto>>> GetBooks(ODataQueryOptions<BookDto>? options, bool includeImages)
    {
        // Paging, ordering and selection change the result as well as a filter does.
        if (options == null)
        {
            return await _cache.GetOrCreateAsync($"{CachePrefix}LIST_{ListVersion}_{includeImages}", entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = _settings.BookList;
                return _inner.GetBooks(null, includeImages);
            });
        }
        return await _inner.GetBooks(options, includeImages);
    }

    public async Task<Result<BookDto>> AddBook(RequestBookDto requestBookDto)
    {
        var result = await _inner.AddBook(requestBookDto);
        Invalidate();
        return result;
    }

    public async Task<Result<BookDto>> UpdateBook(int id, RequestBookDto requestBookDto)
    {
        var result = await _inner.UpdateBook(id, requestBookDto);
        if (result.IsSuccess)
        {
            Invalidate(id);
        }
        return result;
    }

    public async Task<Result<BookDto>> TakeFromStockAsync(int id, int quantity)
    {
        var result = await _inner.TakeFromStockAsync(id, quantity);
        // Also after a failure: it means the cached stock was out of date.
        Invalidate(id);
        return result;
    }

    public async Task ReturnToStockAsync(int id, int quantity)
    {
        await _inner.ReturnToStockAsync(id, quantity);
        Invalidate(id);
    }

    public async Task DeleteBook(int id)
    {
        await _inner.DeleteBook(id);
        Invalidate(id);
    }

    public Task<Result<List<BookSearchItemDto>>> SearchBooks(string searchTerm, int? bookLimit = null)
    {
        return _inner.SearchBooks(searchTerm, bookLimit);
    }

    public Task<Result<List<BookDto>>> GetBooksByIdsAsync(IEnumerable<int> bookIds, bool includeImages)
    {
        var enumerable = bookIds.ToList();
        return _cache.GetOrCreateAsync($"{CachePrefix}BY_IDS_{ListVersion}_{includeImages}_{string.Join("_", enumerable)}", entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _settings.BookList;
            return _inner.GetBooksByIdsAsync(enumerable, includeImages);
        });
    }
}