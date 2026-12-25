using BusinessLayer;
using BusinessLayer.Dto.Order;
using BusinessLayer.Service;
using BusinessLayer.Facade;
using DataAccessLayer.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;

namespace BookHub.Controller;

[ApiController]
[Route("/orders")]
public class OrderController : ControllerBase
{
    private const string LoginRequired = "A valid X-JWT header is required.";
    private readonly IOrderService _orderService;
    private readonly ICheckoutFacade _checkoutFacade;
    private readonly ICurrentUserService _currentUser;

    public OrderController(IOrderService orderService, ICheckoutFacade checkoutFacade, ICurrentUserService currentUser)
    {
        _orderService = orderService;
        _checkoutFacade = checkoutFacade;
        _currentUser = currentUser;
    }

    /// <summary>Returns null when the caller may use the order. A foreign order looks the same as a missing one.</summary>
    private async Task<IActionResult?> CheckOrderAccessAsync(int orderId)
    {
        if (await _currentUser.GetAsync() is not { } caller)
            return Unauthorized(LoginRequired);

        var ownerId = (await _orderService.GetOrder(orderId)).Match<int?>(o => o.UserId, _ => null);
        return ownerId is { } id && caller.CanAccess(id) ? null : NotFound($"Order {orderId} not found");
    }

    /// <summary>Customers cannot order for somebody else, mark an order as paid or choose its state.</summary>
    private static bool TryApplyCaller(CurrentUser caller, CreateOrderDto order)
    {
        if (caller.IsAdmin)
            return true;
        if (caller.UserId is not { } userId || order.UserId != userId)
            return false;

        order.Paid = false;
        order.CouponId = null;
        order.OrderState = OrderStateEnum.Preparing;
        return true;
    }

    private IActionResult ToItemError(Exception exception) => exception switch
    {
        ArgumentException => BadRequest(exception.Message),
        InsufficientStockException or InvalidOperationException => Conflict(exception.Message),
        _ => NotFound(exception.Message)
    };

    [HttpGet]
    [Route("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(OrderDto))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOrder(int id)
    {
        if (await _currentUser.GetAsync() is not { } caller)
            return Unauthorized(LoginRequired);

        var order = await _orderService.GetOrder(id);
        if (order.Match(o => !caller.CanAccess(o.UserId), _ => false))
            return NotFound($"Order {id} not found");

        return order.Match<IActionResult>(
            Ok,
            ex => NotFound(ex.Message)
            );
    }

    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(List<OrderDto>))]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> GetOrders(ODataQueryOptions<OrderDto>? options)
    {
        if (await _currentUser.GetAsync() is not { } caller)
            return Unauthorized(LoginRequired);

        var orders = caller.IsAdmin
            ? await _orderService.GetOrders(options)
            : await _orderService.GetOrdersByUserId(caller.UserId ?? 0, options);
        return orders.Match<IActionResult>(
            Ok,
            ex => NotFound(ex.Message)
        );
    }

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(OrderDto))]
    public async Task<IActionResult> AddOrder([FromBody] CreateOrderDto createOrderDto)
    {
        if (await _currentUser.GetAsync() is not { } caller)
            return Unauthorized(LoginRequired);
        if (!TryApplyCaller(caller, createOrderDto))
            return StatusCode(StatusCodes.Status403Forbidden);

        var order = await _orderService.AddOrder(createOrderDto);
        return order.Match<IActionResult>(
            Ok,
            ex => BadRequest(ex.Message)
        );
    }

    [HttpPut]
    [Route("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(OrderDto))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateOrder(int id, [FromBody] UpdateOrderDto updateOrderDto)
    {
        // Sets the paid flag and the state, so it is not for customers.
        if (await _currentUser.GetAsync() is not { } caller)
            return Unauthorized(LoginRequired);
        if (!caller.IsAdmin)
            return StatusCode(StatusCodes.Status403Forbidden);

        var order = await _orderService.UpdateOrder(id, updateOrderDto);
        return order.Match<IActionResult>(
            Ok,
            ex => NotFound(ex.Message)
        );
    }

    [HttpDelete]
    [Route("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteOrder(int id)
    {
        if (await CheckOrderAccessAsync(id) is { } denied)
            return denied;

        await _orderService.DeleteOrder(id);
        return NoContent();
    }

    [HttpPost]
    [Route("items")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(OrderDto))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddOrderItemToOrder([FromBody] OrderItemDto orderItemDto)
    {
        if (await CheckOrderAccessAsync(orderItemDto.OrderId) is { } denied)
            return denied;

        var order = await _orderService.AddOrderItemToOrder(orderItemDto);
        return order.Match<IActionResult>(Ok, ToItemError);
    }

    [HttpDelete]
    [Route("items")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveOrderItemFromOrder([FromBody] OrderItemDto orderItemDto)
    {
        if (await CheckOrderAccessAsync(orderItemDto.OrderId) is { } denied)
            return denied;

        var order = await _orderService.RemoveOrderItemFromOrder(orderItemDto);
        return order.Match<IActionResult>(_ => NoContent(), ToItemError);
    }

    [HttpPost]
    [Route("{id}/items")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(List<OrderItemDto>))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOrderItemInOrderByOrderId(int id)
    {
        if (await CheckOrderAccessAsync(id) is { } denied)
            return denied;

        var items = await _orderService.GetOrderItemsByOrderIdAsync(id);
        return items.Match<IActionResult>(
            Ok,
            ex => NotFound(ex.Message)
        );
    }
    
    [HttpPut]
    [Route("test-buy")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(OrderDto))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> TestCreateOrder([FromBody] CreateOrderDto createOrderDto)
    {
        if (await _currentUser.GetAsync() is not { } caller)
            return Unauthorized(LoginRequired);
        if (caller.UserId is not { } userId)
            return StatusCode(StatusCodes.Status403Forbidden);

        // Always the caller's own cart.
        createOrderDto.UserId = userId;
        TryApplyCaller(caller, createOrderDto);

        var order = await _checkoutFacade.GenerateOrderFromCartAsync(userId, createOrderDto);
        return order.Match<IActionResult>(
            Ok,
            ex => ex is InsufficientStockException or CouponNotUsableException ? Conflict(ex.Message) : NotFound(ex.Message)
        );
    }
}