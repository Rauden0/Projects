using BusinessLayer.Dto.Wishlist;
using BusinessLayer.Service;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;

namespace BookHub.Controller;

[ApiController]
[Route("/wishlists")]
public class WishListController : ControllerBase
{
    private const string LoginRequired = "A valid X-JWT header is required.";
    private readonly IWishListService _wishListService;
    private readonly ICurrentUserService _currentUser;

    public WishListController(IWishListService wishListService, ICurrentUserService currentUser)
    {
        _wishListService = wishListService;
        _currentUser = currentUser;
    }

    /// <summary>Returns null when the caller may use the list. A foreign list looks the same as a missing one.</summary>
    private async Task<IActionResult?> CheckWishListAccessAsync(int wishListId)
    {
        if (await _currentUser.GetAsync() is not { } caller)
            return Unauthorized(LoginRequired);
        if (caller.IsAdmin)
            return null;

        var ownerId = (await _wishListService.GetWishList(wishListId)).Match<int?>(w => w.UserId, _ => null);
        return ownerId is { } id && caller.CanAccess(id) ? null : NotFound($"Wishlist {wishListId} not found");
    }

    [HttpGet]
    [Route("{id}")]
    public async Task<IActionResult> GetWishList(int id)
    {
        if (await CheckWishListAccessAsync(id) is { } denied)
            return denied;

        var wishList = await _wishListService.GetWishList(id);
        return wishList.Match<IActionResult>(
            Ok,
            ex => NotFound(ex.Message)
        );
    }

    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(List<WishListDto>))]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> GetWishLists([FromQuery] ODataQueryOptions<WishListDto>? options)
    {
        if (await _currentUser.GetAsync() is not { } caller)
            return Unauthorized(LoginRequired);

        var wishList = caller.IsAdmin
            ? await _wishListService.GetWishLists(options)
            : await _wishListService.GetWishListsByUserId(caller.UserId ?? 0);
        return wishList.Match<IActionResult>(
            Ok,
            ex => NotFound(ex.Message)
        );
    }

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(WishListDto))]
    public async Task<IActionResult> AddWishList([FromBody] CreateWithListDto createWithListDto)
    {
        if (await _currentUser.GetAsync() is not { } caller)
            return Unauthorized(LoginRequired);
        if (!caller.CanAccess(createWithListDto.UserId))
            return StatusCode(StatusCodes.Status403Forbidden);

        var wishList = await _wishListService.AddWishList(createWithListDto);
        return wishList.Match<IActionResult>(
            Ok,
            ex => BadRequest(ex.Message)
        );
    }

    [HttpPut]
    [Route("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(WishListDto))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateWishList(int id, [FromBody] UpdateWishListDto dto)
    {
        if (await CheckWishListAccessAsync(id) is { } denied)
            return denied;

        var wishList = await _wishListService.UpdateWishList(id, dto.Name);
        return wishList.Match<IActionResult>(
            Ok,
            ex => NotFound(ex.Message)
        );
    }

    [HttpDelete]
    [Route("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteWishList(int id)
    {
        if (await CheckWishListAccessAsync(id) is { } denied)
            return denied;

        await _wishListService.DeleteWishList(id);
        return NoContent();
    }

    [HttpPost]
    [Route("items")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(WishListDto))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddBookToWishList([FromBody] AddWishListItemDto dto)
    {
        if (await CheckWishListAccessAsync(dto.WishlistId) is { } denied)
            return denied;

        var wishList = await _wishListService.AddBookToWishList(dto.WishlistId, dto.BookId);
        return wishList.Match<IActionResult>(
            Ok,
            ex => NotFound(ex.Message)
        );
    }

    [HttpDelete]
    [Route("items")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveBookFromWishList([FromBody] RemoveWishListItemDto dto)
    {
        if (await CheckWishListAccessAsync(dto.WishlistId) is { } denied)
            return denied;

        await _wishListService.RemoveBookFromWishList(dto.WishlistId, dto.BookId);
        return NoContent();
    }

    [HttpGet]
    [Route("{id}/items")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(List<WishListItemDto>))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetGetWishlistItemsInWishListInWishList(int id)
    {
        if (await CheckWishListAccessAsync(id) is { } denied)
            return denied;

        var items = await _wishListService.GetWishlistItemsInWishList(id);
        return items.Match<IActionResult>(
            Ok,
            ex => NotFound(ex.Message)
        );
    }
}