using BusinessLayer.Dto.Author;
using BusinessLayer.Dto.Book;
using BusinessLayer.Dto.Genre;
using BusinessLayer.Dto.Publisher;
using BusinessLayer.Service;
using BookHub.Mvc.Models.User;
using BookHub.Mvc.Models.User.Review;
using BusinessLayer.Dto.Cart;
using BusinessLayer.Dto.Review;
using BusinessLayer.Dto.User;
using BusinessLayer.Dto.Wishlist;
using DataAccessLayer.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace BookHub.Mvc.Controller;

public class UserBookController : Microsoft.AspNetCore.Mvc.Controller
{
    private readonly IBookService _bookService;
    private readonly IAuthorService _authorService;
    private readonly IGenreService _genreService;
    private readonly IPublisherService _publisherService;
    private readonly ICartService _cartService;
    private readonly IUserService _userService;
    private readonly IReviewService _reviewService;
    private readonly IWishListService _wishListService;
    private readonly ICurrentUserService _currentUser;

    public UserBookController(
        IBookService bookService,
        IAuthorService authorService,
        IGenreService genreService,
        IPublisherService publisherService,
        ICartService cartService,
        IUserService userService, 
        IReviewService reviewService,
        IWishListService wishListService,
        ICurrentUserService currentUser)
    {
        _bookService = bookService;
        _authorService = authorService;
        _genreService = genreService;
        _publisherService = publisherService;
        _cartService = cartService;
        _userService = userService;
        _reviewService = reviewService;
        _wishListService = wishListService;
        _currentUser = currentUser;
    }


    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddToCartFromDetail(int id)
    {
        if ((await _currentUser.GetAsync())?.UserId is not { } userId)
            return Forbid();

        var cart = (await _cartService.GetOrCreateCartByUserId(userId)).IfFail(ex => throw ex);
        await _cartService.AddCartItemToCart(new CartItemDto { BookId = id, CartId = cart.Id, Quantity = 1 });
        return RedirectToAction(nameof(Detail), new { id });
    }
    
    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddToWishListFromDetail(int bookId, int wishListId)
    {
        if (!await _wishListService.IsOwnedByAsync(wishListId, await _currentUser.GetAsync()))
            return NotFound();

        await _wishListService.AddBookToWishList(wishListId, bookId);
        return RedirectToAction(nameof(Detail), new { id = bookId });
    }

    private async Task<BookDetailViewModel> BuildDetailVmAsync(BookDto book)
    {
    var email = User.Identity?.Name;
    UserDto? currentUser = null;
    if (!string.IsNullOrEmpty(email) && email != "unknown")
    {
        var userResult = await _userService.GetUserByEmailAsync(email);
        currentUser = userResult.Match(u => u, _ => null);
    }

    var reviewsResult = await _reviewService.GetAllReviewsByBookId(book.Id);
    var reviews = reviewsResult.Match(r => r, _ => new List<ReviewDto>());

    var authors = (await _authorService.GetAuthorsByIdsAsync(book.AuthorsIds ?? new()))
        .Match(a => a, _ => new List<AuthorDto>());

    var genres = (await _genreService.GetGenresByIdsAsync(book.GenresIds ?? new()))
        .Match(g => g, _ => new List<GenreDto>());
    
    var pubResult = await _publisherService.GetPublisherAsync(book.PublisherId);
    var publisherName = pubResult.Match(p => p.Name, _ => "");
    

    List<SelectListItem> wishLists = new();
    if (currentUser != null)
    {
        var wlResult = await _wishListService.GetWishListsByUserId(currentUser.Id);
        wishLists = wlResult.Match(
            lists => lists.Select(l => new SelectListItem { Value = l.Id.ToString(), Text = l.Name }).ToList(),
            _ => new List<SelectListItem>()
        );
    }

    return new BookDetailViewModel
    {
        Book = book,
        WishLists = wishLists,
        AuthorsText = string.Join(", ", authors.Select(a => a.Name)),
        GenresText = string.Join(", ", genres.Select(g => g.Name)),
        PublisherText = publisherName,
        Reviews = reviews,
        NewReview = new AddReviewViewModel { BookId = book.Id },
        CurrentUserId = currentUser?.Id ?? 0
    };

    }
    public async Task<IActionResult> Detail(int id)
    {
        var result = await _bookService.GetBook(id);
        var book = result.Match(b => b, _ => null);

        if (book == null) return NotFound();

    
        var vm = await BuildDetailVmAsync(book);
    

        return View(vm);
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddReview([Bind(Prefix = "NewReview")] AddReviewViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return RedirectToAction("Detail", new { id = model.BookId });
        }

        if ((await _currentUser.GetAsync())?.UserId is not { } userId)
            return Forbid();

        var createReviewDto = new CreateReviewDto
        {
            BookId = model.BookId,
            UserId = userId,
            Rating = model.Rating,
            Comment = model.Comment
        };

        await _reviewService.AddReview(createReviewDto);

        return RedirectToAction("Detail", new { id = model.BookId });
    }
    
    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateReview(int id, int bookId, Rating rating, string comment)
    {
        var caller = await _currentUser.GetAsync();
        var ownerId = (await _reviewService.GetReview(id)).Match<int?>(r => r.UserId, _ => null);
        if (caller is null || ownerId is not { } owner || !caller.CanAccess(owner))
            return NotFound();

        var updateDto = new UpdateReviewDto 
        { 
            Rating = rating,
            Comment = comment 
        };

        await _reviewService.UpdateReview(id, updateDto);

        return RedirectToAction("Detail", new { id = bookId });
    }
}
