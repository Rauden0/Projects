using BookHub.Mvc.Controller;
using BookHub.Mvc.Models.User;
using BusinessLayer.Dto.Order;
using BusinessLayer.Facade;
using BusinessLayer.Service;
using DataAccessLayer.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace Tests.IntegrationTests;

[TestFixture]
public class MvcCartAndOrderTests
{
    private ShopFixture _shop = null!;
    private IServiceScope _request = null!;

    [SetUp]
    public void SetUp()
    {
        _shop = new ShopFixture();
        _request = _shop.NewRequest();
    }

    [TearDown]
    public void TearDown()
    {
        _request.Dispose();
        _shop.Dispose();
    }

    private T Get<T>() where T : notnull => _request.ServiceProvider.GetRequiredService<T>();

    private static ICurrentUserService LoggedInAs(int? userId, bool isAdmin = false) =>
        Mock.Of<ICurrentUserService>(s => s.GetAsync() == Task.FromResult<CurrentUser?>(new CurrentUser(userId, isAdmin)));

    private UserOrderController OrderController(ICurrentUserService caller) =>
        new(Get<IOrderService>(), caller, Get<IBookService>(), Get<ICartService>(), Get<ICheckoutFacade>(),
            Mock.Of<ICouponService>());

    private async Task<int> AddOrderAsync(int userId)
    {
        var form = ShopFixture.OrderForm();
        form.UserId = userId;
        return (await Get<IOrderService>().AddOrder(form)).Match(o => o.Id, ex => throw ex);
    }

    [TestCase(typeof(UserOrderController))]
    [TestCase(typeof(UserCartController))]
    public void Controller_RequiresLogin(Type controller)
    {
        Assert.That(controller.IsDefined(typeof(AuthorizeAttribute), inherit: true), Is.True);
        Assert.That(controller.GetMethods().Any(m => m.IsDefined(typeof(AllowAnonymousAttribute), true)), Is.False);
    }

    [Test]
    public async Task OrderDetails_OfSomebodyElse_IsNotFound()
    {
        var order = await AddOrderAsync(await _shop.AddUserAsync());
        using var controller = OrderController(LoggedInAs(await _shop.AddUserAsync()));

        Assert.That(await controller.Details(order), Is.TypeOf<NotFoundResult>());
    }

    [Test]
    public async Task OrderDetails_AreVisibleToOwnerAndAdmin()
    {
        var owner = await _shop.AddUserAsync();
        var order = await AddOrderAsync(owner);
        using var asOwner = OrderController(LoggedInAs(owner));
        using var asAdmin = OrderController(LoggedInAs(null, isAdmin: true));

        foreach (var controller in new[] { asOwner, asAdmin })
        {
            var view = await controller.Details(order) as ViewResult;
            Assert.That((view?.Model as UserOrderDetailViewModel)?.Id, Is.EqualTo(order));
        }
    }

    [Test]
    public async Task OrderIndex_ListsOnlyOwnOrders()
    {
        var user = await _shop.AddUserAsync();
        var own = await AddOrderAsync(user);
        await AddOrderAsync(await _shop.AddUserAsync());
        using var controller = OrderController(LoggedInAs(user));

        var view = (ViewResult)await controller.Index();

        Assert.That(((IEnumerable<OrderDto>)view.Model!).Select(o => o.Id), Is.EqualTo(new[] { own }));
    }

    [Test]
    public async Task CartIndex_OfNewUser_ShowsEmptyCartWithoutError()
    {
        using var controller = new UserCartController(Get<IBookService>(), Get<ICartService>(),
            LoggedInAs(await _shop.AddUserAsync()));

        var view = (ViewResult)await controller.Index();

        Assert.That(((UserCartViewModel)view.Model!).CartItems, Is.Empty);
        Assert.That(controller.ModelState.IsValid, Is.True);
        Assert.That(view.ViewData["Error"], Is.Null);
    }

    [Test]
    public async Task AddingABook_CreatesTheCartOfANewUser()
    {
        var user = await _shop.AddUserAsync();
        var book = await _shop.AddBookAsync(stock: 1);
        using var controller = new UserCartController(Get<IBookService>(), Get<ICartService>(), LoggedInAs(user));

        await controller.IncreaseItemQuantity(book);

        var view = (ViewResult)await controller.Index();
        Assert.That(((UserCartViewModel)view.Model!).CartItems.Single().BookId, Is.EqualTo(book));
    }

    [Test]
    public async Task CheckoutPost_LeavesOtherUsersCartsAlone()
    {
        var book = await _shop.AddBookAsync(stock: 5);
        var victimCart = await _shop.AddCartAsync(await _shop.AddUserAsync(), book, 1);
        using var controller = OrderController(LoggedInAs(await _shop.AddUserAsync()));

        var result = await controller.Checkout(new CheckoutViewModel { PaymentMethod = PaymentMethodEnum.Cash });

        Assert.That(result, Is.TypeOf<ViewResult>());
        Assert.That(controller.ModelState.IsValid, Is.False);
        Assert.That(await _shop.CountCartItemsAsync(victimCart), Is.EqualTo(1));
        Assert.That(typeof(CheckoutViewModel).GetProperty("CartId"), Is.Null, "the cart must not come from the form");
    }
}
