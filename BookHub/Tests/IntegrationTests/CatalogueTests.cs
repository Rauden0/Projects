using BusinessLayer.Dto.Order;
using BusinessLayer.Facade;
using BusinessLayer.Service;
using DataAccessLayer.Data;
using DataAccessLayer.Models;
using Microsoft.EntityFrameworkCore;

namespace Tests.IntegrationTests;

[TestFixture]
public class CatalogueTests
{
    private ShopFixture _shop = null!;

    [SetUp]
    public void SetUp() => _shop = new ShopFixture();

    [TearDown]
    public void TearDown() => _shop.Dispose();

    [Test]
    public async Task DeletedBook_LeavesTheCart_AndTheRestCanBeOrdered()
    {
        var user = await _shop.AddUserAsync();
        var kept = await _shop.AddBookAsync(stock: 5);
        var deleted = await _shop.AddBookAsync(stock: 5);
        var cart = await _shop.AddCartAsync(user, kept, 1);
        await _shop.RunAsync<BookHubDbContext, int>(db =>
        {
            db.CartItems.Add(new CartItem { CartId = cart, BookId = deleted, Quantity = 1 });
            return db.SaveChangesAsync();
        });

        await _shop.RunAsync<IBookService, bool>(async s => { await s.DeleteBook(deleted); return true; });

        Assert.That(await _shop.CountCartItemsAsync(cart), Is.EqualTo(1));
        var order = await _shop.RunAsync<ICheckoutFacade, bool>(async f =>
            (await f.GenerateOrderFromCartAsync(user, new CreateOrderDto())).IsSuccess);
        Assert.That(order, Is.True);
    }

    [Test]
    public async Task MissingBook_IsFound_AsSoonAsItIsCreated()
    {
        var nextId = await _shop.RunAsync<BookHubDbContext, int>(db => db.Books.MaxAsync(b => b.Id)) + 1;
        Assert.That(await FindBookAsync(nextId), Is.False);

        Assert.That(await _shop.AddBookAsync(stock: 1), Is.EqualTo(nextId));

        Assert.That(await FindBookAsync(nextId), Is.True);
    }

    [Test]
    public async Task OrderItem_KeepsThePriceFromTheTimeOfTheOrder()
    {
        var user = await _shop.AddUserAsync();
        var book = await _shop.AddBookAsync(stock: 5, price: 100f);
        await _shop.AddCartAsync(user, book, 1);
        await _shop.RunAsync<ICheckoutFacade, bool>(async f =>
            (await f.GenerateOrderFromCartAsync(user, new CreateOrderDto())).IsSuccess);
        await _shop.RunAsync<BookHubDbContext, int>(db =>
            db.Books.Where(b => b.Id == book).ExecuteUpdateAsync(b => b.SetProperty(x => x.Price, 999f)));

        var order = (await _shop.GetOrdersAsync(user)).Single();
        var items = await _shop.RunAsync<IOrderService, List<OrderItemDto>>(async s =>
            (await s.GetOrderItemsByOrderIdAsync(order.Id)).Match(i => i, ex => throw ex));

        Assert.That(items.Single().Price, Is.EqualTo(100f));
    }

    private Task<bool> FindBookAsync(int id) =>
        _shop.RunAsync<IBookService, bool>(async s => (await s.GetBook(id)).IsSuccess);
}
