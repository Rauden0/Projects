using BookHub.Mvc.Models.User;
using BusinessLayer.Dto.Book;
using BusinessLayer.Dto.Cart;
using BusinessLayer.Dto.Coupon;
using BusinessLayer.Dto.Order;
using BusinessLayer.Facade;
using BusinessLayer.Mapping.Enums;
using BusinessLayer.Service;
using DataAccessLayer.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookHub.Mvc.Controller;

[Authorize]
public class UserOrderController : Microsoft.AspNetCore.Mvc.Controller
{
    private readonly IOrderService _orderService;
    private readonly ICurrentUserService _currentUser;
    private readonly IBookService _bookService;
    private readonly ICartService _cartService;
    private readonly ICheckoutFacade _checkoutFacade;
    private readonly ICouponService _couponService;

    public UserOrderController(IOrderService orderService, ICurrentUserService currentUser, IBookService bookService,
        ICartService cartService, ICheckoutFacade checkoutFacade, ICouponService couponService)
    {
        _orderService = orderService;
        _currentUser = currentUser;
        _bookService = bookService;
        _cartService = cartService;
        _checkoutFacade = checkoutFacade;
        _couponService = couponService;
    }

    private async Task<int?> GetUserIdAsync() => (await _currentUser.GetAsync())?.UserId;

    private async Task FillDetailModel(OrderDto orderDto, UserOrderDetailViewModel dvm)
    {
        var orderItemListResult = await _orderService.GetOrderItemsByOrderIdAsync(orderDto.Id);
        var orderItemList = orderItemListResult.Match(b => b, err =>
        {
            ModelState.AddModelError(string.Empty, $"Error loading order item list: {err.Message}");
            return new List<OrderItemDto>();
        });

        var bookIds = orderItemList.Select(ci => ci.BookId).Distinct();
        var bookListResult = await _bookService.GetBooksByIdsAsync(bookIds, includeImages: false);
        var bookList = bookListResult.Match(b => b, err =>
        {
            ModelState.AddModelError(string.Empty, $"Error loading books.");
            return new List<BookDto>();
        });

        dvm.Id = orderDto.Id;
        dvm.TotalPrice = orderDto.TotalPrice;
        dvm.OrderState = OrderStateEnumMapper.ToCode(orderDto.OrderState);
        dvm.PaymentMethod = PaymentMethodEnumMapper.ToCode(orderDto.PaymentMethod);
        dvm.Paid = orderDto.Paid;
        dvm.OrderItems = orderItemList;
        dvm.Books = bookList;
        dvm.FirstName = orderDto.FirstName;
        dvm.LastName = orderDto.LastName;
        dvm.Email = orderDto.Email;
        dvm.PhoneNumber = orderDto.PhoneNumber;
        dvm.Street = orderDto.Street;
        dvm.City = orderDto.City;
        dvm.PostalCode = orderDto.PostalCode;
        dvm.Country = orderDto.Country;
    }

    public async Task<IActionResult> Index()
    {
        if (await GetUserIdAsync() is not { } userId)
            return Forbid();

        var result = await _orderService.GetOrdersByUserId(userId, null);
        var orders = result.Match(b => b, err =>
        {
            ViewData["Error"] = err.Message;
            return new List<OrderDto>();
        });

        return View(orders);
    }

    public async Task<IActionResult> Details(int id)
    {
        var caller = await _currentUser.GetAsync();
        var order = (await _orderService.GetOrder(id)).Match<OrderDto?>(o => o, _ => null);

        // The same answer for a missing and a foreign order, so order numbers cannot be probed.
        if (caller is null || order is null || !caller.CanAccess(order.UserId))
            return NotFound();

        var dvm = new UserOrderDetailViewModel();
        await FillDetailModel(order, dvm);

        if (!ModelState.IsValid)
        {
            ViewData["Error"] = "Error loading order";
        }

        return View(dvm);
    }

    [HttpGet]
    public async Task<IActionResult> Checkout()
    {
        var model = new CheckoutViewModel();
        await FillCheckoutModel(model);

        if (model.Cart == null || !model.Cart.CartItemsIds.Any())
            return RedirectToAction("Index", "UserCart");

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApplyCoupon(CheckoutViewModel model)
    {
        if (await GetUserIdAsync() is not { } userId)
            return Forbid();

        var cart = (await _cartService.GetCartByUserId(userId)).Match<CartDto?>(c => c, _ => null);
        if (cart is null)
            return RedirectToAction("Index", "UserCart");

        if (!string.IsNullOrWhiteSpace(model.CouponCode))
        {
            var result = await _cartService.ApplyCoupon(cart.Id, model.CouponCode);
            result.IfFail(err => ModelState.AddModelError(nameof(model.CouponCode), err.Message));
        }
        else
        {
            ModelState.AddModelError(nameof(model.CouponCode), "Please enter a code.");
        }

        await FillCheckoutModel(model);

        return View(nameof(Checkout), model);
    }

    private async Task FillCheckoutModel(CheckoutViewModel model)
    {
        if (await GetUserIdAsync() is not { } userId)
            return;

        var cartResult = await _cartService.GetCartByUserId(userId);
        model.Cart = cartResult.Match<CartDto?>(c => c, _ => null);
        if (model.Cart == null)
            return;

        var itemsResult = await _cartService.GetCartItemsByCartIdAsync(model.Cart.Id);
        var items = itemsResult.Match(i => i, _ => new List<CartItemDto>());

        var bookIds = items.Select(i => i.BookId).Distinct().ToList();
        var booksResult = await _bookService.GetBooksByIdsAsync(bookIds, false);
        var books = booksResult.Match(b => b, _ => new List<BookDto>()).ToDictionary(b => b.Id);

        model.CartItems = items
            .Where(i => books.ContainsKey(i.BookId))
            .ToList();

        model.Books = model.CartItems
            .Select(i => books[i.BookId])
            .ToList();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Checkout(CheckoutViewModel model)
    {
        if (await GetUserIdAsync() is not { } userId)
            return Forbid();

        if (!ModelState.IsValid)
        {
            await FillCheckoutModel(model);
            return View(model);
        }

        var coupon = null as CouponDto;
        if (model.CouponCode != null)
        {
            var couponResult = await _couponService.GetCouponByCodeAsync(model.CouponCode);
            coupon = couponResult.Match(c => c, _ => null!);
        }

        var createOrderDto = new CreateOrderDto
        {
            UserId = userId,
            PaymentMethod = (PaymentMethodEnum)model.PaymentMethod!,
            OrderState = OrderStateEnum.Preparing,
            Paid = false,
            CouponId = coupon?.Id,
            FirstName = model.FirstName,
            LastName = model.LastName,
            Email = model.Email,
            PhoneNumber = model.PhoneNumber,
            Street = model.Street,
            City = model.City,
            PostalCode = model.PostalCode,
            Country = model.Country
        };

        var result = await _checkoutFacade.GenerateOrderFromCartAsync(userId, createOrderDto);
        if (result.IsSuccess)
            return RedirectToAction("Details", new { id = result.Match(order => order.Id, _ => 0) });

        result.IfFail(err => ModelState.AddModelError(string.Empty, err.Message));
        await FillCheckoutModel(model);
        return View(model);
    }
}