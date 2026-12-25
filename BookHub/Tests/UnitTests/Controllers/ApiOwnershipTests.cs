using BookHub.Controller;
using BusinessLayer;
using BusinessLayer.Dto.Cart;
using BusinessLayer.Dto.Order;
using BusinessLayer.Facade;
using BusinessLayer.Service;
using DataAccessLayer.Enums;
using LanguageExt.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Moq;

namespace Tests.UnitTests.Controllers;

[TestFixture]
public class ApiOwnershipTests
{
    private const int Owner = 1, Stranger = 2, CartId = 10, OrderId = 20;
    private Mock<ICartService> _carts = null!;
    private Mock<IOrderService> _orders = null!;
    private Mock<ICheckoutFacade> _checkout = null!;
    private Mock<ICurrentUserService> _caller = null!;
    private CartController _cartController = null!;
    private OrderController _orderController = null!;

    [SetUp]
    public void SetUp()
    {
        _carts = new Mock<ICartService>();
        _orders = new Mock<IOrderService>();
        _checkout = new Mock<ICheckoutFacade>();
        _caller = new Mock<ICurrentUserService>();
        _carts.Setup(s => s.GetCart(CartId)).ReturnsAsync(new CartDto { Id = CartId, UserId = Owner });
        _orders.Setup(s => s.GetOrder(OrderId)).ReturnsAsync(new OrderDto { Id = OrderId, UserId = Owner });
        _cartController = new CartController(_carts.Object, _caller.Object);
        _orderController = new OrderController(_orders.Object, _checkout.Object, _caller.Object);
    }

    private void LoginAs(int? userId, bool isAdmin = false) =>
        _caller.Setup(c => c.GetAsync()).ReturnsAsync(new CurrentUser(userId, isAdmin));

    private static int? Status(IActionResult result) => ((IStatusCodeActionResult)result).StatusCode;

    private IEnumerable<Func<Task<IActionResult>>> OwnedEndpoints()
    {
        var cartItem = new CartItemDto { CartId = CartId, BookId = 1, Quantity = 1 };
        var orderItem = new OrderItemDto { OrderId = OrderId, BookId = 1, Quantity = 1 };
        yield return () => _cartController.GetCart(CartId);
        yield return () => _cartController.DeleteCart(CartId);
        yield return () => _cartController.AddCartItemToCart(cartItem);
        yield return () => _cartController.RemoveCartItemFromCart(cartItem);
        yield return () => _cartController.GetCartItemInCartByCartId(CartId);
        yield return () => _cartController.ApplyCoupon(CartId, "CODE");
        yield return () => _orderController.GetOrder(OrderId);
        yield return () => _orderController.DeleteOrder(OrderId);
        yield return () => _orderController.AddOrderItemToOrder(orderItem);
        yield return () => _orderController.RemoveOrderItemFromOrder(orderItem);
        yield return () => _orderController.GetOrderItemInOrderByOrderId(OrderId);
    }

    private void VerifyNothingChanged()
    {
        _carts.Verify(s => s.DeleteCart(It.IsAny<int>()), Times.Never);
        _carts.Verify(s => s.AddCartItemToCart(It.IsAny<CartItemDto>()), Times.Never);
        _carts.Verify(s => s.RemoveCartItemFromCart(It.IsAny<CartItemDto>()), Times.Never);
        _carts.Verify(s => s.ApplyCoupon(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
        _orders.Verify(s => s.DeleteOrder(It.IsAny<int>()), Times.Never);
        _orders.Verify(s => s.AddOrderItemToOrder(It.IsAny<OrderItemDto>()), Times.Never);
        _orders.Verify(s => s.RemoveOrderItemFromOrder(It.IsAny<OrderItemDto>()), Times.Never);
    }

    [Test]
    public async Task OwnedEndpoints_WithoutLogin_AreUnauthorized()
    {
        foreach (var call in OwnedEndpoints())
            Assert.That(Status(await call()), Is.EqualTo(401));
        Assert.That(Status(await _cartController.GetCarts(null)), Is.EqualTo(401));
        Assert.That(Status(await _orderController.GetOrders(null)), Is.EqualTo(401));
        VerifyNothingChanged();
    }

    [Test]
    public async Task OwnedEndpoints_OfSomebodyElse_AreNotFound()
    {
        LoginAs(Stranger);
        foreach (var call in OwnedEndpoints())
            Assert.That(Status(await call()), Is.EqualTo(404));
        VerifyNothingChanged();
    }

    [Test]
    public async Task Lists_AreLimitedToTheCaller()
    {
        LoginAs(Owner);
        _carts.Setup(s => s.GetCartsByUserId(Owner, null)).ReturnsAsync(new List<CartDto>());
        _orders.Setup(s => s.GetOrdersByUserId(Owner, null)).ReturnsAsync(new List<OrderDto>());

        Assert.That(Status(await _cartController.GetCarts(null)), Is.EqualTo(200));
        Assert.That(Status(await _orderController.GetOrders(null)), Is.EqualTo(200));
        _carts.Verify(s => s.GetCarts(null), Times.Never);
        _orders.Verify(s => s.GetOrders(null), Times.Never);
    }

    [Test]
    public async Task Customer_CannotCreateForOthers_OrUpdateOrders()
    {
        LoginAs(Stranger);

        Assert.That(Status(await _cartController.AddCart(new CreateCartDto { UserId = Owner })), Is.EqualTo(403));
        Assert.That(Status(await _orderController.AddOrder(new CreateOrderDto { UserId = Owner })), Is.EqualTo(403));
        Assert.That(Status(await _orderController.UpdateOrder(OrderId, new UpdateOrderDto { Paid = true })), Is.EqualTo(403));
    }

    [Test]
    public async Task Checkout_UsesTheLogin_AndIgnoresPaidStateAndUserFromTheBody()
    {
        LoginAs(Stranger);
        var body = new CreateOrderDto { UserId = Owner, Paid = true, OrderState = OrderStateEnum.Completed };
        _checkout.Setup(f => f.GenerateOrderFromCartAsync(Stranger, body)).ReturnsAsync(new OrderDto());

        Assert.That(Status(await _orderController.TestCreateOrder(body)), Is.EqualTo(200));
        Assert.Multiple(() =>
        {
            Assert.That(body.UserId, Is.EqualTo(Stranger));
            Assert.That(body.Paid, Is.False);
            Assert.That(body.OrderState, Is.EqualTo(OrderStateEnum.Preparing));
        });
    }

    [Test]
    public async Task Checkout_WithoutEnoughStock_IsConflict()
    {
        LoginAs(Owner);
        _checkout.Setup(f => f.GenerateOrderFromCartAsync(Owner, It.IsAny<CreateOrderDto>()))
            .ReturnsAsync(new Result<OrderDto>(new InsufficientStockException("Book", 2, 1)));

        Assert.That(Status(await _orderController.TestCreateOrder(new CreateOrderDto())), Is.EqualTo(409));
    }
}
