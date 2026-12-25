using BusinessLayer;
using BusinessLayer.Dto.Order;
using BusinessLayer.Facade;
using BusinessLayer.Service;
using DataAccessLayer.Data;
using LanguageExt.Common;

namespace Tests.IntegrationTests;

[TestFixture]
public class CheckoutTests
{
    private ShopFixture _shop = null!;

    [SetUp]
    public void SetUp() => _shop = new ShopFixture();

    [TearDown]
    public void TearDown() => _shop.Dispose();

    private Task<Result<OrderDto>> CheckoutAsync(int userId) =>
        _shop.RunAsync<ICheckoutFacade, Result<OrderDto>>(f =>
            f.GenerateOrderFromCartAsync(userId, ShopFixture.OrderForm()));

    private static Exception? ErrorOf(Result<OrderDto> result) => result.Match<Exception?>(_ => null, ex => ex);

    [Test]
    public async Task Checkout_CreatesOrder_TakesStock_AndEmptiesCart()
    {
        var user = await _shop.AddUserAsync();
        var book = await _shop.AddBookAsync(stock: 5, price: 100f);
        var cart = await _shop.AddCartAsync(user, book, quantity: 2);

        var result = await CheckoutAsync(user);

        Assert.That(result.IsSuccess, Is.True, ErrorOf(result)?.ToString());
        var order = (await _shop.GetOrdersAsync(user)).Single();
        Assert.Multiple(() =>
        {
            Assert.That(order.TotalPrice, Is.EqualTo(200f));
            Assert.That(order.OrderItems.Single().Quantity, Is.EqualTo(2));
        });
        Assert.That(await _shop.GetStockAsync(book), Is.EqualTo(3));
        Assert.That(await _shop.CountCartItemsAsync(cart), Is.Zero);
    }

    [Test]
    public async Task ThreeOrdersOfTwo_WithTwoInStock_SellOnlyTwo()
    {
        var book = await _shop.AddBookAsync(stock: 2);
        // Opening the book page caches its stock, which is what the oversold orders relied on.
        await _shop.RunAsync<IBookService, object>(async s => await s.GetBook(book));

        var results = new List<Result<OrderDto>>();
        for (var i = 0; i < 3; i++)
        {
            var user = await _shop.AddUserAsync();
            await _shop.AddCartAsync(user, book, quantity: 2);
            results.Add(await CheckoutAsync(user));
        }

        Assert.That(results.Select(r => r.IsSuccess), Is.EqualTo(new[] { true, false, false }));
        Assert.That(ErrorOf(results[1]), Is.TypeOf<InsufficientStockException>());
        Assert.That(ErrorOf(results[1])!.Message, Does.Contain("Limited edition"));
        Assert.That(await _shop.GetStockAsync(book), Is.Zero);
    }

    [Test]
    public async Task ParallelOrders_NeverSellMoreThanTheStock()
    {
        const int stock = 3, customers = 10;
        var book = await _shop.AddBookAsync(stock);
        var users = new List<int>();
        for (var i = 0; i < customers; i++)
        {
            users.Add(await _shop.AddUserAsync());
            await _shop.AddCartAsync(users[i], book, quantity: 1);
        }

        var results = await Task.WhenAll(users.Select(u => Task.Run(() => CheckoutAsync(u))));

        Assert.That(results.Count(r => r.IsSuccess), Is.EqualTo(stock));
        Assert.That(results.Where(r => r.IsFaulted).Select(ErrorOf), Is.All.TypeOf<InsufficientStockException>());
        Assert.That(await _shop.GetStockAsync(book), Is.Zero);
    }

    [Test]
    public async Task FailedCheckout_RollsBackEverything()
    {
        var user = await _shop.AddUserAsync();
        var available = await _shop.AddBookAsync(stock: 5);
        var soldOut = await _shop.AddBookAsync(stock: 0);
        var cart = await _shop.AddCartAsync(user, available, quantity: 1);
        await _shop.RunAsync<ICartService, object>(async s =>
            await s.AddCartItemToCart(new() { CartId = cart, BookId = soldOut, Quantity = 1 }));

        var result = await CheckoutAsync(user);

        Assert.That(ErrorOf(result), Is.TypeOf<InsufficientStockException>());
        Assert.That(await _shop.GetStockAsync(available), Is.EqualTo(5));
        Assert.That(await _shop.GetOrdersAsync(user), Is.Empty);
        Assert.That(await _shop.CountCartItemsAsync(cart), Is.EqualTo(2));
    }

    [Test]
    public async Task Checkout_UsesTheCallersCart_AndIgnoresTheUserInTheForm()
    {
        var victim = await _shop.AddUserAsync();
        var attacker = await _shop.AddUserAsync();
        var book = await _shop.AddBookAsync(stock: 5);
        var victimCart = await _shop.AddCartAsync(victim, book, quantity: 1);
        var form = ShopFixture.OrderForm();
        form.UserId = victim;

        var result = await _shop.RunAsync<ICheckoutFacade, Result<OrderDto>>(f =>
            f.GenerateOrderFromCartAsync(attacker, form));

        Assert.That(result.IsFaulted, Is.True);
        Assert.That(await _shop.CountCartItemsAsync(victimCart), Is.EqualTo(1));
        Assert.That(await _shop.GetOrdersAsync(victim), Is.Empty);
        Assert.That(await _shop.GetStockAsync(book), Is.EqualTo(5));
    }

    [Test]
    public async Task Coupon_AppliedToTwoCarts_DiscountsOnlyTheFirstOrder()
    {
        var code = await _shop.AddCouponAsync(reduction: 30);
        var book = await _shop.AddBookAsync(stock: 5, price: 100f);
        var users = new[] { await _shop.AddUserAsync(), await _shop.AddUserAsync() };
        foreach (var user in users)
        {
            var cart = await _shop.AddCartAsync(user, book, quantity: 1);
            var applied = await _shop.RunAsync<ICartService, bool>(async s => (await s.ApplyCoupon(cart, code)).IsSuccess);
            Assert.That(applied, Is.True);
        }

        Assert.That((await CheckoutAsync(users[0])).Match(o => o.TotalPrice, ex => throw ex), Is.EqualTo(70f));
        Assert.That(ErrorOf(await CheckoutAsync(users[1])), Is.TypeOf<CouponNotUsableException>());
        Assert.That(await _shop.GetOrdersAsync(users[1]), Is.Empty);
        Assert.That(await _shop.GetStockAsync(book), Is.EqualTo(4));

        // The coupon was taken off the cart, so the customer can order for the full price.
        Assert.That((await CheckoutAsync(users[1])).Match(o => o.TotalPrice, ex => throw ex), Is.EqualTo(100f));
    }

    [Test]
    public async Task Coupon_ThatExpiredInTheCart_IsRejected()
    {
        var code = await _shop.AddCouponAsync(reduction: 30, validForDays: 1);
        var user = await _shop.AddUserAsync();
        var cart = await _shop.AddCartAsync(user, await _shop.AddBookAsync(stock: 1), quantity: 1);
        await _shop.RunAsync<ICartService, bool>(async s => (await s.ApplyCoupon(cart, code)).IsSuccess);
        _shop.Run<BookHubDbContext>(db =>
        {
            db.GiftCards.Single(g => g.Coupons.Any(c => c.Code == code)).ValidTo = DateTime.UtcNow.AddDays(-1);
            db.SaveChanges();
        });

        Assert.That(ErrorOf(await CheckoutAsync(user)), Is.TypeOf<CouponNotUsableException>());
    }

    [TestCase(0)]
    [TestCase(-3)]
    public async Task Checkout_RejectsNonPositiveQuantity(int quantity)
    {
        var user = await _shop.AddUserAsync();
        var book = await _shop.AddBookAsync(stock: 5);
        await _shop.AddCartAsync(user, book, quantity);

        Assert.That((await CheckoutAsync(user)).IsFaulted, Is.True);
        Assert.That(await _shop.GetStockAsync(book), Is.EqualTo(5));
    }
}
