using BusinessLayer.Dto.Order;
using DataAccessLayer.Enums;
using BusinessLayer.Extension;
using BusinessLayer.Mapping;
using DataAccessLayer;
using DataAccessLayer.Models;
using LanguageExt.Common;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.EntityFrameworkCore;

namespace BusinessLayer.Service;

public class OrderService : IOrderService
{
    private readonly IUnitOfWork _uow;
    private readonly IBookService _bookService;

    public OrderService(IUnitOfWork uow, IBookService bookService)
    {
        _uow = uow;
        _bookService = bookService;
    }

    public async Task<Result<OrderDto>> GetOrder(int id)
    {
        var order = await _uow.Orders.GetByIdAsync(id);
        return order is not null
            ? OrderMapper.ToDto(order)
            : new Result<OrderDto>(new Exception($"Order {id} not found"));
    }

    public async Task<Result<List<OrderDto>>> GetOrders(ODataQueryOptions<OrderDto>? options)
    {
        return await OrderMapper.ProjectToDto(_uow.Orders.Query()).ApplyIfNotNull(options).ToListAsync();
    }

    public async Task<Result<List<OrderDto>>> GetOrdersByUserId(int userId, ODataQueryOptions<OrderDto>? options)
    {
        return await OrderMapper.ProjectToDto(_uow.Orders.Query().Where(o => o.UserId == userId))
            .ApplyIfNotNull(options).ToListAsync();
    }

    public async Task<Result<OrderDto>> AddOrder(CreateOrderDto createOrderDto)
    {
        var order = new Order
        {
            UserId = createOrderDto.UserId,
            PaymentMethod = createOrderDto.PaymentMethod,
            OrderState = createOrderDto.OrderState,
            Paid = createOrderDto.Paid,
            TotalPrice = 0.0f,
            FirstName = createOrderDto.FirstName,
            LastName = createOrderDto.LastName,
            Email = createOrderDto.Email,
            PhoneNumber = createOrderDto.PhoneNumber,
            Street = createOrderDto.Street,
            City = createOrderDto.City,
            PostalCode = createOrderDto.PostalCode,
            Country = createOrderDto.Country,
            CouponId = createOrderDto.CouponId
        };
        
        _uow.Orders.Add(order);
        await _uow.SaveChangesAsync();
        return OrderMapper.ToDto(order);
    }
    
    public async Task<Result<OrderDto>> UpdateOrder(int id, UpdateOrderDto updateOrderDto)
    {
        var order = await _uow.Orders.GetByIdAsync(id);
        if (order is null)
        {
            return new Result<OrderDto>(new Exception($"Order {id} not found"));
        }
        
        order.PaymentMethod = updateOrderDto.PaymentMethod;
        order.OrderState = updateOrderDto.OrderState;
        order.Paid = updateOrderDto.Paid;
        
        _uow.Orders.Update(order);
        await _uow.SaveChangesAsync();
        return OrderMapper.ToDto(order);
    }

    public async Task<Result<OrderDto>> UpdateOrderTotalPriceUnsaved(int id, float totalPrice)
    {
        var order = await _uow.Orders.GetByIdAsync(id);
        if (order is null)
        {
            return new Result<OrderDto>(new Exception($"Order {id} not found"));
        }
        order.TotalPrice = totalPrice;
        _uow.Orders.Update(order);
        return OrderMapper.ToDto(order);
    }
    
    public async Task DeleteOrder(int id)
    {
        await _uow.ExecuteInTransactionAsync(async () => 
        {
            var order = await _uow.Orders.GetByIdAsync(id);
            if (order != null)
            {
                // Books of an order that was not sent yet are still in the shop.
                if (order.OrderState == OrderStateEnum.Preparing)
                    foreach (var item in await _uow.OrderItems.GetOrderItemsByOrderIdAsync(id))
                        await _bookService.ReturnToStockAsync(item.BookId, item.Quantity);
                _uow.Orders.Remove(order);
            }
            await _uow.SaveChangesAsync();
        });
    }

    public async Task<Result<OrderDto>> AddOrderItemToOrder(OrderItemDto orderItemDto)
    {
        return await ChangeItemsAsync(orderItemDto, async (order, items) =>
        {
            var book = (await _bookService.TakeFromStockAsync(orderItemDto.BookId, orderItemDto.Quantity))
                .IfFail(ex => throw ex);

            var item = items.FirstOrDefault(i => i.BookId == book.Id && i.Price == book.Price);
            if (item is not null)
            {
                item.Quantity += orderItemDto.Quantity;
                _uow.OrderItems.Update(item);
                return;
            }

            item = new OrderItem
            {
                Price = book.Price,
                OrderId = order.Id,
                BookId = book.Id,
                Quantity = orderItemDto.Quantity
            };
            _uow.OrderItems.Add(item);
            items.Add(item);
        });
    }

    /// <summary>Changes the items of an order that is still being prepared and recalculates its price.</summary>
    private async Task<Result<OrderDto>> ChangeItemsAsync(OrderItemDto change, Func<Order, List<OrderItem>, Task> action)
    {
        if (change.Quantity < 1)
            return new Result<OrderDto>(new ArgumentException("Quantity must be at least 1"));

        try
        {
            OrderDto? result = null;
            await _uow.ExecuteInTransactionAsync(async () =>
            {
                var order = await _uow.Orders.GetByIdAsync(change.OrderId)
                            ?? throw new Exception($"Order {change.OrderId} not found");
                if (order.Paid || order.OrderState != OrderStateEnum.Preparing)
                    throw new InvalidOperationException($"Order {order.Id} can no longer be changed");

                var items = await _uow.OrderItems.GetOrderItemsByOrderIdAsync(order.Id);
                await action(order, items);

                var coupon = order.CouponId is { } couponId ? await _uow.Coupons.GetByIdAsync(couponId) : null;
                order.TotalPrice = Math.Max(
                    items.Where(i => !i.IsRemoved).Sum(i => i.Price * i.Quantity)
                    - (float)(coupon?.GiftCard.ReductionAmount ?? 0m), 0f);
                _uow.Orders.Update(order);
                await _uow.SaveChangesAsync();
                result = OrderMapper.ToDto(order);
            });
            return result!;
        }
        catch (Exception exception)
        {
            return new Result<OrderDto>(exception);
        }
    }

    public async Task<Result<OrderDto>> AddOrderItemToOrderUnsaved(OrderItemDto orderItemDto)
    {
        var order = await _uow.Orders.GetByIdAsync(orderItemDto.OrderId);
        if (order is null)
            return new Result<OrderDto>(new Exception($"Order {orderItemDto.OrderId} not found"));
        
        var book = await _uow.Books.GetByIdAsync(orderItemDto.BookId);
        if (book is null)
            return new Result<OrderDto>(new Exception($"Book {orderItemDto.BookId} not found"));
        
        var orderItem = new OrderItem
        {
            Price = book.Price,
            OrderId = orderItemDto.OrderId, 
            BookId = orderItemDto.BookId, 
            Quantity = orderItemDto.Quantity
        }; 
        _uow.OrderItems.Add(orderItem);
        return OrderMapper.ToDto(order);
    }

    public async Task<Result<OrderDto>> RemoveOrderItemFromOrder(OrderItemDto orderItemDto)
    {
        return await ChangeItemsAsync(orderItemDto, async (order, items) =>
        {
            var item = items.FirstOrDefault(i => i.BookId == orderItemDto.BookId)
                       ?? throw new Exception($"Book {orderItemDto.BookId} is not in order {order.Id}");

            var removed = Math.Min(orderItemDto.Quantity, item.Quantity);
            if (removed == item.Quantity)
            {
                _uow.OrderItems.Remove(item);
            }
            else
            {
                item.Quantity -= removed;
                _uow.OrderItems.Update(item);
            }

            await _bookService.ReturnToStockAsync(item.BookId, removed);
        });
    }

    public async Task<Result<List<OrderItemDto>>> GetOrderItemsByOrderIdAsync(int orderId)
    {
        var order = await _uow.Orders.GetByIdAsync(orderId);
        if (order is null)
            return new Result<List<OrderItemDto>>(new Exception($"Order {orderId} not found"));
        var orderItems = await _uow.OrderItems.GetOrderItemsByOrderIdAsync(orderId);
        return OrderItemMapper.ProjectToDto(orderItems.AsQueryable()).ToList();
    }
}