using BookHub.Mvc.Controller;
using BusinessLayer.Dto.Review;
using BusinessLayer.Dto.Wishlist;
using BusinessLayer.Service;
using DataAccessLayer.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace Tests.IntegrationTests;

[TestFixture]
public class MvcWishListAndReviewTests
{
    private ShopFixture _shop = null!;
    private IServiceScope _request = null!;
    private int _owner;
    private int _stranger;
    private int _book;

    [SetUp]
    public async Task SetUp()
    {
        _shop = new ShopFixture();
        _request = _shop.NewRequest();
        _owner = await _shop.AddUserAsync();
        _stranger = await _shop.AddUserAsync();
        _book = await _shop.AddBookAsync(stock: 1);
    }

    [TearDown]
    public void TearDown()
    {
        _request.Dispose();
        _shop.Dispose();
    }

    private T Get<T>() where T : notnull => _request.ServiceProvider.GetRequiredService<T>();

    private static ICurrentUserService LoggedInAs(int userId) =>
        Mock.Of<ICurrentUserService>(s => s.GetAsync() == Task.FromResult<CurrentUser?>(new CurrentUser(userId, false)));

    private UserWishListController WishLists(int user) =>
        new(Get<IBookService>(), Get<IWishListService>(), Mock.Of<IUserService>(), LoggedInAs(user));

    private UserBookController Books(int user) =>
        new(Get<IBookService>(), Mock.Of<IAuthorService>(), Mock.Of<IGenreService>(), Mock.Of<IPublisherService>(),
            Get<ICartService>(), Mock.Of<IUserService>(), Get<IReviewService>(), Get<IWishListService>(),
            LoggedInAs(user));

    private HomeController Home(int user) =>
        new(Get<IBookService>(), Mock.Of<IGlobalSearchService>(), Mock.Of<IAuthorService>(), Mock.Of<IGenreService>(),
            Mock.Of<IPublisherService>(), Mock.Of<IUserService>(), Get<ICartService>(), Get<IWishListService>(),
            LoggedInAs(user));

    private async Task<int> AddWishListAsync() =>
        (await Get<IWishListService>().AddWishList(new CreateWithListDto { UserId = _owner, Name = "Mine" }))
        .Match(w => w.Id, ex => throw ex);

    private async Task<int> CountItemsAsync(int wishList) =>
        (await Get<IWishListService>().GetWishlistItemsInWishList(wishList)).Match(i => i.Count, ex => throw ex);

    [Test]
    public async Task WishList_OfSomebodyElse_IsNotFound()
    {
        var wishList = await AddWishListAsync();
        await Get<IWishListService>().AddBookToWishList(wishList, _book);
        using var wishLists = WishLists(_stranger);
        using var books = Books(_stranger);
        using var home = Home(_stranger);

        Assert.That(await wishLists.Details(wishList), Is.TypeOf<NotFoundResult>());
        Assert.That(await wishLists.RemoveItem(_book, wishList), Is.TypeOf<NotFoundResult>());
        Assert.That(await wishLists.DeleteWishList(wishList), Is.TypeOf<NotFoundResult>());
        Assert.That(await books.AddToWishListFromDetail(_book, wishList), Is.TypeOf<NotFoundResult>());
        Assert.That(await home.AddToWishListFromHome(_book, wishList), Is.TypeOf<NotFoundResult>());
        Assert.That(await CountItemsAsync(wishList), Is.EqualTo(1));
    }

    [Test]
    public async Task Owner_CanUseTheWishList()
    {
        var wishList = await AddWishListAsync();
        using var home = Home(_owner);
        using var wishLists = WishLists(_owner);

        await home.AddToWishListFromHome(_book, wishList);
        Assert.That(await CountItemsAsync(wishList), Is.EqualTo(1));

        await wishLists.DeleteWishList(wishList);
        Assert.That(await _shop.RunAsync<IWishListService, bool>(async s => (await s.GetWishList(wishList)).IsFaulted),
            Is.True);
    }

    [Test]
    public async Task Review_CanBeChangedOnlyByItsAuthor()
    {
        var reviews = Get<IReviewService>();
        var review = (await reviews.AddReview(new CreateReviewDto
        {
            UserId = _owner, BookId = _book, Rating = Enum.GetValues<Rating>().Last(), Comment = "Original"
        })).Match(r => r.Id, ex => throw ex);
        using var asStranger = Books(_stranger);
        using var asAuthor = Books(_owner);
        async Task<string> Comment() => (await reviews.GetReview(review)).Match(r => r.Comment, ex => throw ex);

        Assert.That(await asStranger.UpdateReview(review, _book, default, "Changed"), Is.TypeOf<NotFoundResult>());
        Assert.That(await Comment(), Is.EqualTo("Original"));

        await asAuthor.UpdateReview(review, _book, default, "Changed");
        Assert.That(await Comment(), Is.EqualTo("Changed"));
    }

    [Test]
    public async Task AddingFromHome_CreatesTheCartOfANewUser()
    {
        using var home = Home(_owner);

        await home.AddToCartFromHome(_book);

        var cart = (await Get<ICartService>().GetCartByUserId(_owner)).Match(c => c.Id, ex => throw ex);
        Assert.That(await _shop.CountCartItemsAsync(cart), Is.EqualTo(1));
    }
}
