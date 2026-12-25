using BusinessLayer;
using BusinessLayer.Dto.Order;
using BusinessLayer.Facade;
using BusinessLayer.Service;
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
