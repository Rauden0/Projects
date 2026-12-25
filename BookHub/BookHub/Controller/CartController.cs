using BusinessLayer.Dto.Cart;
using BusinessLayer.Service;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;

namespace BookHub.Controller;

[ApiController]
[Route("/carts")]
public class CartController : ControllerBase
{
    private const string LoginRequired = "A valid X-JWT header is required.";
    private readonly ICartService _cartService;
    private readonly ICurrentUserService _currentUser;

    public CartController(ICartService cartService, ICurrentUserService currentUser)
    {
        _cartService = cartService;
        _currentUser = currentUser;
    }

    /// <summary>Returns null when the caller may use the cart. A foreign cart looks the same as a missing one.</summary>
    private async Task<IActionResult?> CheckCartAccessAsync(int cartId)
    {
        if (await _currentUser.GetAsync() is not { } caller)
            return Unauthorized(LoginRequired);

        var ownerId = (await _cartService.GetCart(cartId)).Match<int?>(c => c.UserId, _ => null);
        return ownerId is { } id && caller.CanAccess(id) ? null : NotFound($"Cart {cartId} not found");
    }

    [HttpGet]
    [Route("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(CartDto))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCart(int id)
    {
        if (await CheckCartAccessAsync(id) is { } denied)
            return denied;

        var cart = await _cartService.GetCart(id);
        return cart.Match<IActionResult>(
            Ok,
                ex => NotFound(ex.Message)
            );
    }
    
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(List<CartDto>))]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> GetCarts([FromQuery] ODataQueryOptions<CartDto>? options)
    {
        if (await _currentUser.GetAsync() is not { } caller)
            return Unauthorized(LoginRequired);

        var carts = caller.IsAdmin
            ? await _cartService.GetCarts(options)
            : await _cartService.GetCartsByUserId(caller.UserId ?? 0, options);
        return carts.Match<IActionResult>(
            Ok,
            ex => NotFound(ex.Message)
        );
    }
    
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(CartDto))]
    public async Task<IActionResult> AddCart([FromBody] CreateCartDto createCartDto)
    {
        if (await _currentUser.GetAsync() is not { } caller)
            return Unauthorized(LoginRequired);
        if (!caller.CanAccess(createCartDto.UserId))
            return StatusCode(StatusCodes.Status403Forbidden);

        var cart = await _cartService.AddCart(createCartDto);
        return cart.Match<IActionResult>(
            Ok,
            ex => BadRequest(ex.Message)
        );
    }
    
    [HttpDelete]
    [Route("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteCart(int id)
    {
        if (await CheckCartAccessAsync(id) is { } denied)
            return denied;

        await _cartService.DeleteCart(id);
        return NoContent();
    }
    
    [HttpPost]
    [Route("items")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(CartDto))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddCartItemToCart([FromBody] CartItemDto cartItemDto)
    {
        if (await CheckCartAccessAsync(cartItemDto.CartId) is { } denied)
            return denied;

        var cart = await _cartService.AddCartItemToCart(cartItemDto);
        return cart.Match<IActionResult>(
            Ok,
            ex => ex is ArgumentException ? BadRequest(ex.Message) : NotFound(ex.Message)
        );
    }
    
    [HttpDelete]
    [Route("items")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveCartItemFromCart([FromBody] CartItemDto cartItemDto)
    {
        if (await CheckCartAccessAsync(cartItemDto.CartId) is { } denied)
            return denied;

        await _cartService.RemoveCartItemFromCart(cartItemDto);
        return NoContent();
    }
    
    [HttpPost]
    [Route("{id}/items")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(List<CartItemDto>))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCartItemInCartByCartId(int id)
    {
        if (await CheckCartAccessAsync(id) is { } denied)
            return denied;

        var items = await _cartService.GetCartItemsByCartIdAsync(id);
        return items.Match<IActionResult>(
            Ok,
            ex => NotFound(ex.Message)
        );
    }
    
    [HttpPost]
    [Route("{cartId}/apply-coupon")]
    public async Task<IActionResult> ApplyCoupon(int cartId, [FromQuery] string code)
    {
        if (await CheckCartAccessAsync(cartId) is { } denied)
            return denied;

        var result = await _cartService.ApplyCoupon(cartId, code);
        return result.Match<IActionResult>(
            Ok,
            ex => BadRequest(ex.Message)
        );
    }
}