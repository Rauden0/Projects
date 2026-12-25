using BusinessLayer.Dto.Author;
using BusinessLayer.Service;
using LanguageExt;
using LanguageExt.Common;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace BusinessLayer.Cache;

public class CachedAuthorService : IAuthorService
{
    private readonly IAuthorService _inner;
    private readonly IMemoryCache _cache;
    private readonly CacheSettings _settings;
    private const string CachePrefix = "AUTHOR_";
    private const string AllAuthorsKey = "AUTHOR_LIST_ALL";

    public CachedAuthorService(IAuthorService inner, IMemoryCache cache,  IOptions<CacheSettings>  settings)
    {
        _inner = inner;
        _cache = cache;
        _settings = settings.Value;
    }

    public async Task<Result<AuthorDto>> GetAuthorByIdAsync(int id)
    {
        return await _cache.GetOrCreateResultAsync($"{CachePrefix}{id}", _settings.AuthorDetail,
                () => _inner.GetAuthorByIdAsync(id));
    }

    public async Task<Result<List<AuthorDto>>> GetAuthorsAsync(ODataQueryOptions<AuthorDto>? options)
    {
        // Cache the full list (navbar/dropdowns) only if no filters are applied
        if (options == null)
        {
            return await _cache.GetOrCreateResultAsync(AllAuthorsKey, _settings.AuthorList,
                () => _inner.GetAuthorsAsync(options));
        }
        return await _inner.GetAuthorsAsync(options);
    }

    public async Task<Result<AuthorDto>> AddAuthor(AddAuthorDto dto)
    {
        var result = await _inner.AddAuthor(dto);
        _cache.Remove(AllAuthorsKey);
        return result;
    }

    public async Task<Result<AuthorDto>> UpdateAuthor(int id, UpdateAuthorDto dto)
    {
        var result = await _inner.UpdateAuthor(id, dto);
        if (result.IsSuccess)
        {
            _cache.Remove($"{CachePrefix}{id}");
            _cache.Remove(AllAuthorsKey);
        }
        return result;
    }

    public Task<Result<bool>> CanDeleteAuthorAsync(int id)
    {
        return _inner.CanDeleteAuthorAsync(id);
    }

    public async Task<Result<Unit>> DeleteAuthorAsync(int id)
    {
        var result = await _inner.DeleteAuthorAsync(id);
        // After the change, otherwise a parallel request could cache the old state again.
        _cache.Remove($"{CachePrefix}{id}");
        _cache.Remove(AllAuthorsKey);
        return result;
    }

    public Task<Result<List<AuthorDto>>> GetAuthorsByIdsAsync(IEnumerable<int> authorIds)
    {
        // Not cached: a renamed author would keep the old name here.
        return _inner.GetAuthorsByIdsAsync(authorIds);
    }
}