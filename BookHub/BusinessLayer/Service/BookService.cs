using BusinessLayer.Dto.Book;
using BusinessLayer.Dto.GlobalSearch;
using BusinessLayer.Extension;
using BusinessLayer.Mapping;
using DataAccessLayer;
using DataAccessLayer.Models;
using LanguageExt.Common;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.EntityFrameworkCore;


namespace BusinessLayer.Service;

public class BookService : IBookService
{
    private readonly IUnitOfWork _uow;
    private readonly IImageService _imageService;
    private const int BookSearchResultLimit = 5;
    
    public BookService(IUnitOfWork uow, IImageService imageService)
    {
        _uow = uow;
        _imageService = imageService;
    }

    public async Task<Result<BookDto>> GetBook(int id)
    {
        var book = await _uow.Books.GetBookByIdwithAuthorAndGenre(id);
        if (book is null)
            return new Result<BookDto>(new Exception($"Book {id} not found"));
        var dto = BookMapper.ToDto(book);
        if (!string.IsNullOrEmpty(book.ImagePath))
        {
            dto.ImageBase64 = await _imageService.GetImageAsBase64Async(book.ImagePath);
        }
        return dto;
    }

    public async Task<Result<List<BookDto>>> GetBooks(ODataQueryOptions<BookDto>? options, bool includeImages = false)
    {
        var books = await BookMapper.ProjectToDto(_uow.Books.Query())
            .ApplyIfNotNull(options)
            .ToListAsync();

        if (includeImages)
        {
            await Task.WhenAll(books.Select(async dto => 
            {
                dto.ImageBase64 = await _imageService.GetImageAsBase64Async(dto.ImagePath);
            }));
        }

        return books;
    }

    public async Task<Result<BookDto>> AddBook(RequestBookDto requestBookDto)
    {
        if (requestBookDto.Image != null && !ImageService.IsAllowed(requestBookDto.Image))
            return new Result<BookDto>(new ArgumentException("Invalid file type"));

        var authors = await _uow.Books.GetAuthorsByListIds(requestBookDto.AuthorIds);
        var genres = await _uow.Books.GetGenresByListIds(requestBookDto.GenreIds);

        if (authors.Count == 0)
            return new Result<BookDto>(new Exception("Authors do not exist"));

        if (genres.Count == 0)
            return new Result<BookDto>(new Exception("Genres do not exist"));
        
        if (requestBookDto.PrimaryGenreId != null)
        {
            var primaryGenre = genres.FirstOrDefault(g => g.Id == requestBookDto.PrimaryGenreId);
            if (primaryGenre == null)
            {
                return new Result<BookDto>(new Exception("Primary genre must be one of the selected genres"));
            }
        }


        var book = new Book
        {
            Authors = authors,
            Genres = genres,
            PublisherId = requestBookDto.PublisherId,
            Name = requestBookDto.Name,
            Description = requestBookDto.Description,
            Price = requestBookDto.Price,
            StockQuantity = requestBookDto.StockQuantity,
            PrimaryGenreId = requestBookDto.PrimaryGenreId
        };

        string? uploadedPath = null;

        try
        {
            if (requestBookDto.Image != null)
            {
                using var stream = requestBookDto.Image.OpenReadStream();
                var extension = Path.GetExtension(requestBookDto.Image.FileName);
                var fileName = $"book_{Guid.NewGuid()}{extension}";
            
                uploadedPath = await _uow.Images.UploadAsync(stream, "images/books", fileName);
                book.ImagePath = uploadedPath;
            }

            _uow.Books.Add(book);
            await _uow.SaveChangesAsync();
            return BookMapper.ToDto(book);
        }
        catch (Exception ex)
        {
            if (uploadedPath != null)
            {
                _uow.Images.Delete(uploadedPath);
            }
            return new Result<BookDto>(ex);
        }
    }

    public async Task<Result<BookDto>> UpdateBook(int id, RequestBookDto requestBookDto)
    {
        var book = await _uow.Books.GetBookByIdwithAuthorAndGenre(id);
        if (book is null)
        {
            return new Result<BookDto>(new Exception($"Book {id} not found"));
        }

        var authors = await _uow.Books.GetAuthorsByListIds(requestBookDto.AuthorIds);
        var genres = await _uow.Books.GetGenresByListIds(requestBookDto.GenreIds);

        if (authors.Count == 0)
            return new Result<BookDto>(new Exception($"Authors not exist"));

        if (genres.Count == 0)
            return new Result<BookDto>(new Exception($"Genres not exist"));

        if (requestBookDto.PrimaryGenreId != null && genres.All(g => g.Id != requestBookDto.PrimaryGenreId))
            return new Result<BookDto>(new Exception("Primary genre must be one of the selected genres"));

        if (requestBookDto.Image != null && !ImageService.IsAllowed(requestBookDto.Image))
            return new Result<BookDto>(new ArgumentException("Invalid file type"));

        book.Authors.Clear();
        book.Genres.Clear();

        foreach (var author in authors)
            book.Authors.Add(author);

        foreach (var genre in genres)
            book.Genres.Add(genre);

        book.PublisherId = requestBookDto.PublisherId;
        book.Name = requestBookDto.Name;
        book.Description = requestBookDto.Description;
        book.Price = requestBookDto.Price;
        book.StockQuantity = requestBookDto.StockQuantity;
        // The edit form does not send the primary genre, so it stays unless the book lost that genre.
        book.PrimaryGenreId = requestBookDto.PrimaryGenreId
                              ?? genres.FirstOrDefault(g => g.Id == book.PrimaryGenreId)?.Id;

        _uow.Books.Update(book);

        var previousImage = book.ImagePath;
        if (requestBookDto.Image != null)
        {
            book.ImagePath = await _imageService.SaveBookImageAsync(requestBookDto.Image);
        }
        
        await _uow.SaveChangesAsync();

        if (requestBookDto.Image != null && !string.IsNullOrEmpty(previousImage))
        {
            _imageService.DeleteBookImageAsync(previousImage);
        }

        return BookMapper.ToDto(book);
    }

    public async Task<Result<BookDto>> TakeFromStockAsync(int id, int quantity)
    {
        if (quantity < 1)
            return new Result<BookDto>(new ArgumentException($"Quantity of book {id} must be at least 1"));

        var taken = await _uow.Books.TryDecrementStockAsync(id, quantity);

        var book = await _uow.Books.Query().AsNoTracking().FirstOrDefaultAsync(b => b.Id == id);
        if (book is null)
            return new Result<BookDto>(new Exception($"Book {id} not found"));

        return taken
            ? BookMapper.ToDto(book)
            : new Result<BookDto>(new InsufficientStockException(book.Name, quantity, book.StockQuantity));
    }

    public Task ReturnToStockAsync(int id, int quantity) => _uow.Books.IncrementStockAsync(id, quantity);

    public async Task DeleteBook(int id)
    {
        await _uow.ExecuteInTransactionAsync(async () =>
        {
            var book = await _uow.Books.GetByIdAsync(id);
            if (book != null)
            {
                // A book that is no longer sold would block the whole cart at checkout.
                await _uow.CartItems.RemoveByBookIdAsync(id);
                await _uow.WishlistItems.RemoveByBookIdAsync(id);
                _uow.Books.Remove(book);
            }
            await _uow.SaveChangesAsync();
        });
    }

    public async Task<Result<List<BookSearchItemDto>>> SearchBooks(string searchTerm, int? bookLimit = null)
    {
        return await _uow.Books.Query()
            .Where(b => b.Name.ToLower().Contains(searchTerm.ToLower()))
            .Select(b => new BookSearchItemDto(b.Id, b.Name, b.ImagePath))
            .Take(bookLimit ?? BookSearchResultLimit).ToListAsync();

    }

    public async Task<Result<List<BookDto>>> GetBooksByIdsAsync(IEnumerable<int> bookIds, bool includeImages = false)
    {
        var books = await BookMapper.ProjectToDto(
            _uow.Books
                .Query()
                .Where(b => bookIds.Contains(b.Id)))
                .ToListAsync();
        
        if (includeImages)
        {
            await Task.WhenAll(books.Select(async dto => 
            {
                dto.ImageBase64 = await _imageService.GetImageAsBase64Async(dto.ImagePath);
            }));
        }
        
        return books;
    }
}