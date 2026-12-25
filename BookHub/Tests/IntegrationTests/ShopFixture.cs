using BusinessLayer.Cache;
using BusinessLayer.Dto.Order;
using BusinessLayer.Facade;
using BusinessLayer.Service;
using DataAccessLayer;
using DataAccessLayer.Data;
using DataAccessLayer.Enums;
using DataAccessLayer.Models;
using DataAccessLayer.Repository.Author;
using DataAccessLayer.Repository.Book;
using DataAccessLayer.Repository.Cart;
using DataAccessLayer.Repository.CartItem;
using DataAccessLayer.Repository.Coupon;
using DataAccessLayer.Repository.Genre;
using DataAccessLayer.Repository.GiftCard;
using DataAccessLayer.Repository.Image;
using DataAccessLayer.Repository.Order;
using DataAccessLayer.Repository.OrderItem;
using DataAccessLayer.Repository.Publisher;
using DataAccessLayer.Repository.Review;
using DataAccessLayer.Repository.User;
using DataAccessLayer.Repository.WishList;
using DataAccessLayer.Repository.WishListItem;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;

namespace Tests.IntegrationTests;

/// <summary>The real services over a throwaway SQLite file, wired like in the applications (including the book cache).</summary>
public sealed class ShopFixture : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"bookhub-test-{Guid.NewGuid():N}.db");
    private readonly ServiceProvider _provider;

    public ShopFixture()
    {
        var services = new ServiceCollection();
        services.AddDbContext<BookHubDbContext>(o => o.UseSqlite($"Data Source={_dbPath}").UseLazyLoadingProxies());
        services.AddMemoryCache();
        services.AddSingleton(Options.Create(new CacheSettings
        {
            BookDetail = TimeSpan.FromMinutes(5),
            BookList = TimeSpan.FromMinutes(5)
        }));
        services.AddSingleton(Mock.Of<IImageRepository>());
        services.AddSingleton(Mock.Of<IImageService>());

        services.AddScoped<IReviewRepository, ReviewRepository>();
        services.AddScoped<ICartRepository, CartRepository>();
        services.AddScoped<ICartItemRepository, CartItemRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IOrderItemRepository, OrderItemRepository>();
        services.AddScoped<IBookRepository, BookRepository>();
        services.AddScoped<IWishListRepository, WishListRepository>();
        services.AddScoped<IWishListItemRepository, WishListItemRepository>();
        services.AddScoped<IAuthorRepository, AuthorRepository>();
        services.AddScoped<IGenreRepository, GenreRepository>();
        services.AddScoped<IPublisherRepository, PublisherRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IGiftCardRepository, GiftCardRepository>();
        services.AddScoped<ICouponRepository, CouponRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        services.AddScoped<BookService>();
        services.AddScoped<IBookService>(sp => new CachedBookService(
            sp.GetRequiredService<BookService>(),
            sp.GetRequiredService<IMemoryCache>(),
            sp.GetRequiredService<IOptions<CacheSettings>>()));
        services.AddScoped<ICartService, CartService>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<ICheckoutFacade, CheckoutFacade>();
        services.AddScoped<IWishListService, WishListService>();
        services.AddScoped<IReviewService, ReviewService>();
        _provider = services.BuildServiceProvider(validateScopes: true);

        Run<BookHubDbContext>(db => db.Database.EnsureCreated());
    }

    /// <summary>Each call gets its own scope, like a separate web request.</summary>
    public IServiceScope NewRequest() => _provider.CreateScope();

    public void Run<T>(Action<T> action) where T : notnull
    {
        using var scope = NewRequest();
        action(scope.ServiceProvider.GetRequiredService<T>());
    }

    public async Task<TResult> RunAsync<T, TResult>(Func<T, Task<TResult>> action) where T : notnull
    {
        using var scope = NewRequest();
        return await action(scope.ServiceProvider.GetRequiredService<T>());
    }

    public Task<int> AddUserAsync() => RunAsync<BookHubDbContext, int>(async db =>
    {
        var user = new User { Email = $"{Guid.NewGuid():N}@test.local", PasswordHash = "" };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    });

    public Task<int> AddBookAsync(int stock, float price = 100f) => RunAsync<BookHubDbContext, int>(async db =>
    {
        var book = new Book
        {
            Name = "Limited edition", Description = "Test", Price = price, StockQuantity = stock,
            PublisherId = db.Publishers.First().Id
        };
        db.Books.Add(book);
        await db.SaveChangesAsync();
        return book.Id;
    });

    public Task<int> AddCartAsync(int userId, int bookId, int quantity) => RunAsync<BookHubDbContext, int>(async db =>
    {
        var cart = new Cart { UserId = userId, CartItems = { new CartItem { BookId = bookId, Quantity = quantity } } };
        db.Carts.Add(cart);
        await db.SaveChangesAsync();
        return cart.Id;
    });

    public Task<string> AddCouponAsync(decimal reduction, int validForDays = 1) =>
        RunAsync<BookHubDbContext, string>(async db =>
        {
            var coupon = new Coupon
            {
                Code = Guid.NewGuid().ToString(),
                GiftCard = new GiftCard
                {
                    ReductionAmount = reduction,
                    ValidFrom = DateTime.UtcNow.AddDays(-2), ValidTo = DateTime.UtcNow.AddDays(validForDays)
                }
            };
            db.Coupons.Add(coupon);
            await db.SaveChangesAsync();
            return coupon.Code;
        });

    public Task<int> GetStockAsync(int bookId) =>
        RunAsync<BookHubDbContext, int>(db => db.Books.Where(b => b.Id == bookId).Select(b => b.StockQuantity).SingleAsync());

    public Task<List<Order>> GetOrdersAsync(int userId) =>
        RunAsync<BookHubDbContext, List<Order>>(db =>
            db.Orders.AsNoTracking().Include(o => o.OrderItems).Where(o => o.UserId == userId).ToListAsync());

    public Task<int> CountCartItemsAsync(int cartId) =>
        RunAsync<BookHubDbContext, int>(db => db.CartItems.CountAsync(i => i.CartId == cartId));

    public static CreateOrderDto OrderForm() => new()
    {
        PaymentMethod = PaymentMethodEnum.Cash,
        FirstName = "Test", LastName = "User", Email = "form@test.local", PhoneNumber = "1", Street = "S", City = "C",
        PostalCode = "1", Country = "CZ"
    };

    public void Dispose()
    {
        _provider.Dispose();
        SqliteConnection.ClearAllPools();
        File.Delete(_dbPath);
    }
}
