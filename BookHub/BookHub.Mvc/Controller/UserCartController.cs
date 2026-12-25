using BookHub.Mvc.Models.User;
using BusinessLayer.Dto.Book;
using BusinessLayer.Dto.Cart;
using BusinessLayer.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookHub.Mvc.Controller;

[Authorize]
public class UserCartController : Microsoft.AspNetCore.Mvc.Controller
{
    private readonly IBookService _bookService;
    private readonly ICartService _cartService;
    private readonly ICurrentUserService _currentUser;

    public UserCartController(IBookService bookService, ICartService cartService, ICurrentUserService currentUser)
    {
        _bookService = bookService;
        _cartService = cartService;
        _currentUser = currentUser;
    }

    private async Task<int?> GetUserIdAsync() => (await _currentUser.GetAsync())?.UserId;

    private async Task FillModel(UserCartViewModel vm, int userId)
    {
        // A new user has no cart until the first book is added, which is shown as an empty cart.
        var cart = (await _cartService.GetCartByUserId(userId)).Match<CartDto?>(c => c, _ => null);
        if (cart is null)
            return;

        var cartItemsListResult = await _cartService.GetCartItemsByCartIdAsync(cart.Id);
        var cartItemsList = cartItemsListResult.Match(b => b, err =>
        {
            ModelState.AddModelError(string.Empty, $"Error loading cart item list: {err.Message}");
            return new List<CartItemDto>();
        });
        
        var bookIds = cartItemsList.Select(ci => ci.BookId).Distinct();
        var bookListResult = await _bookService.GetBooksByIdsAsync(bookIds, includeImages: true);
        var bookList = bookListResult.Match(b => b, err =>
        {
            ModelState.AddModelError(string.Empty, $"Error loading books.");
            return new List<BookDto>();
        });
        
        vm.Id = cart.Id;
        vm.CartItems = cartItemsList; 
        vm.Books = bookList;
    }
    
    public async Task<IActionResult> Index()
    {
        var vm = new UserCartViewModel();
        if (await GetUserIdAsync() is not { } userId)
            return Forbid();
        await FillModel(vm, userId);
        if (!ModelState.IsValid)
        {
            ViewData["Error"] = "Error loading model";
        }
        return View(vm);
    }
    
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DecreaseItemQuantity(int id)
    {
        if (await GetUserIdAsync() is not { } userId)
            return Forbid();
        var cart = (await _cartService.GetCartByUserId(userId)).Match<CartDto?>(c => c, _ => null);
        if (cart is null)
            return RedirectToAction(nameof(Index));
        var cartItemDto = new CartItemDto
        {
            BookId = id,
            CartId = cart.Id,
            Quantity = 1
        };
        await _cartService.RemoveCartItemFromCart(cartItemDto);
        return RedirectToAction(nameof(Index));
    }
    
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> IncreaseItemQuantity(int id)
    {
        if (await GetUserIdAsync() is not { } userId)
            return Forbid();
        var cart = (await _cartService.GetOrCreateCartByUserId(userId)).IfFail(ex => throw ex);
        var cartItemDto = new CartItemDto
        {
            BookId = id,
            CartId = cart.Id,
            Quantity = 1
        };
        var result = await _cartService.AddCartItemToCart(cartItemDto);
        if (result.IsFaulted) 
            ModelState.AddModelError(string.Empty, $"Error adding book {id} to cart.");
        return RedirectToAction(nameof(Index));
    }
}