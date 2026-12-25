using BusinessLayer.Dto.Order;
using BusinessLayer.Facade;
using BusinessLayer.Service;
using DataAccessLayer.Enums;
using LanguageExt.Common;

namespace Tests.IntegrationTests;

[TestFixture]
public class OrderItemTests
{
    private ShopFixture _shop = null!;
    private int _user;
    private int _book;
    private int _order;

    /// <summary>An order of 3 books for 100 each with a discount of 50, so 2 books are left in stock.</summary>
    [SetUp]
    public async Task SetUp()
    {
        _shop = new ShopFixture();
        _user = await _shop.AddUserAsync();
        _book = await _shop.AddBookAsync(stock: 5, price: 100f);
        var cart = await _shop.AddCartAsync(_user, _book, quantity: 3);
        var code = await _shop.AddCouponAsync(reduction: 50);
        await _shop.RunAsync<ICartService, bool>(async s => (await s.ApplyCoupon(cart, code)).IsSuccess);
        _order = (await _shop.RunAsync<ICheckoutFacade, Result<OrderDto>>(f =>
            f.GenerateOrderFromCartAsync(_user, ShopFixture.OrderForm()))).Match(o => o.Id, ex => throw ex);
    }

    [TearDown]
    public void TearDown() => _shop.Dispose();

    private Task<Result<OrderDto>> AddAsync(int book, int quantity) =>
        _shop.RunAsync<IOrderService, Result<OrderDto>>(s =>
            s.AddOrderItemToOrder(new OrderItemDto { OrderId = _order, BookId = book, Quantity = quantity }));

    private Task<Result<OrderDto>> RemoveAsync(int quantity) =>
        _shop.RunAsync<IOrderService, Result<OrderDto>>(s =>
            s.RemoveOrderItemFromOrder(new OrderItemDto { OrderId = _order, BookId = _book, Quantity = quantity }));

    private static float PriceOf(Result<OrderDto> result) => result.Match(o => o.TotalPrice, ex => throw ex);

    [Test]
    public async Task AddingABook_ChangesPriceAndStock()
    {
        var other = await _shop.AddBookAsync(stock: 4, price: 10f);

        Assert.That(PriceOf(await AddAsync(other, 2)), Is.EqualTo(270f));
        Assert.That(PriceOf(await AddAsync(_book, 1)), Is.EqualTo(370f));

        Assert.That(await _shop.GetStockAsync(other), Is.EqualTo(2));
        Assert.That(await _shop.GetStockAsync(_book), Is.EqualTo(1));
        var items = (await _shop.GetOrdersAsync(_user)).Single().OrderItems;
        Assert.That(items.Select(i => i.Quantity), Is.EquivalentTo(new[] { 4, 2 }));
    }

    [Test]
    public async Task AddingMoreThanTheStock_ChangesNothing()
    {
        Assert.That((await AddAsync(_book, 3)).IsFaulted, Is.True);

        Assert.That((await _shop.GetOrdersAsync(_user)).Single().TotalPrice, Is.EqualTo(250f));
        Assert.That(await _shop.GetStockAsync(_book), Is.EqualTo(2));
    }

    [Test]
    public async Task RemovingSomeCopies_KeepsTheRest()
    {
        Assert.That(PriceOf(await RemoveAsync(1)), Is.EqualTo(150f));

        Assert.That((await _shop.GetOrdersAsync(_user)).Single().OrderItems.Single().Quantity, Is.EqualTo(2));
        Assert.That(await _shop.GetStockAsync(_book), Is.EqualTo(3));
    }

    [Test]
    public async Task RemovingMoreCopiesThanOrdered_RemovesTheItemOnly()
    {
        Assert.That(PriceOf(await RemoveAsync(10)), Is.Zero);
        Assert.That(await _shop.GetStockAsync(_book), Is.EqualTo(5));
    }

    [TestCase(0)]
    [TestCase(-2)]
    public async Task NonPositiveQuantity_IsRejected(int quantity)
    {
        Assert.That((await AddAsync(_book, quantity)).IsFaulted, Is.True);
        Assert.That((await RemoveAsync(quantity)).IsFaulted, Is.True);
    }

    [TestCase(OrderStateEnum.Sending, false)]
    [TestCase(OrderStateEnum.Completed, false)]
    [TestCase(OrderStateEnum.Preparing, true)]
    public async Task PaidOrSentOrder_CannotBeChanged(OrderStateEnum state, bool paid)
    {
        await _shop.RunAsync<IOrderService, Result<OrderDto>>(s =>
            s.UpdateOrder(_order, new UpdateOrderDto { OrderState = state, Paid = paid, PaymentMethod = PaymentMethodEnum.Cash }));

        Assert.That((await AddAsync(_book, 1)).IsFaulted, Is.True);
        Assert.That((await RemoveAsync(1)).IsFaulted, Is.True);
        Assert.That(await _shop.GetStockAsync(_book), Is.EqualTo(2));
    }

    [TestCase(OrderStateEnum.Preparing, 5)]
    [TestCase(OrderStateEnum.Completed, 2)]
    public async Task DeletingAnOrder_ReturnsOnlyBooksThatWereNotSent(OrderStateEnum state, int stock)
    {
        await _shop.RunAsync<IOrderService, Result<OrderDto>>(s =>
            s.UpdateOrder(_order, new UpdateOrderDto { OrderState = state, PaymentMethod = PaymentMethodEnum.Cash }));

        await _shop.RunAsync<IOrderService, bool>(async s =>
        {
            await s.DeleteOrder(_order);
            return true;
        });

        Assert.That(await _shop.GetStockAsync(_book), Is.EqualTo(stock));
    }

    [Test]
    public async Task ListOfBooks_IsUpToDateAfterAnOrder()
    {
        Task<int> StockInList() => _shop.RunAsync<IBookService, int>(async s =>
            (await s.GetBooksByIdsAsync(new[] { _book })).Match(b => b.Single().StockQuantity, ex => throw ex));
        Assert.That(await StockInList(), Is.EqualTo(2));

        await AddAsync(_book, 1);

        Assert.That(await StockInList(), Is.EqualTo(1));
    }
}
