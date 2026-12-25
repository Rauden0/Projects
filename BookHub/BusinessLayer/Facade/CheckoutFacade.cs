using BusinessLayer.Dto.Cart;
using BusinessLayer.Dto.Order;
using BusinessLayer.Dto.Book;
using BusinessLayer.Mapping;
using BusinessLayer.Service;
using DataAccessLayer;
using DataAccessLayer.Models;
using LanguageExt.Common;

namespace BusinessLayer.Facade;

public class CheckoutFacade : ICheckoutFacade
{
    private readonly ICartService _cartService;
    private readonly IOrderService _orderService;
    private readonly IBookService _bookService;
    private readonly IUnitOfWork _uow;

    public CheckoutFacade(ICartService cartService, IOrderService orderService, IBookService bookService, IUnitOfWork uow)
    {
        _cartService = cartService;
        _orderService = orderService;
        _bookService = bookService;
        _uow = uow;
    }
    
    public async Task<Result<OrderDto>> GenerateOrderFromCartAsync(int userId, CreateOrderDto createOrderDto)
    {
        var orderResult = new Result<OrderDto>();
        createOrderDto.UserId = userId;
        
        try
        {
            await _uow.ExecuteInTransactionAsync(async () =>
            {
                var cart = (await _cartService.GetCartByUserId(userId)).IfFail(ex => throw ex);
                var cartItems = (await _cartService.GetCartItemsByCartIdAsync(cart.Id)).IfFail(ex => throw ex);
                if (cartItems.Count == 0)
                    throw new Exception("Cart is empty");

                // Stock first: when a book is missing, nothing else has been written yet.
                var totalPrice = 0f;
                foreach (var item in cartItems)
                {
                    var book = (await _bookService.TakeFromStockAsync(item.BookId, item.Quantity))
                        .IfFail(ex => throw ex);
                    totalPrice += item.Quantity * book.Price;
                }

                var newOrder = (await _orderService.AddOrder(createOrderDto)).IfFail(ex => throw ex);

                foreach (var item in cartItems)
                {
                    (await _orderService.AddOrderItemToOrderUnsaved(new OrderItemDto
                            {BookId = item.BookId, Quantity = item.Quantity, OrderId = newOrder.Id}))
                        .IfFail(ex => throw ex);

                    await _cartService.RemoveCartItemFromCartUnsaved(new CartItemDto
                        {CartId = item.CartId, BookId = item.BookId, Quantity = item.Quantity});
                }

                var coupon = cart.AppliedCouponId is not null
                    ? await _uow.Coupons.GetByIdAsync(cart.AppliedCouponId.Value)
                    : null;
                orderResult = await _orderService.UpdateOrderTotalPriceUnsaved(
                    newOrder.Id, 
                    Math.Max(totalPrice - (float)(coupon?.GiftCard.ReductionAmount ?? 0m), 0f)
                );
                if (coupon is not null)
                {
                    coupon.IsUsed = true;
                    coupon.OrderId = newOrder.Id;
                }
                await _cartService.RemoveCoupon(cart.Id);
                await _uow.SaveChangesAsync();
            });
            return orderResult;
        }
        catch (Exception exception)
        {
            return new Result<OrderDto>(exception);
        }
    }
}