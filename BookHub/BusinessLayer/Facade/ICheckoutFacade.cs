using BusinessLayer.Dto.Order;
using LanguageExt.Common;

namespace BusinessLayer.Facade;

public interface ICheckoutFacade
{
    /// <summary>Orders everything in the user's own cart. The user must come from the login, not from the request.</summary>
    Task<Result<OrderDto>> GenerateOrderFromCartAsync(int userId, CreateOrderDto createOrderDto);
}
