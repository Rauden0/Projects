namespace BusinessLayer;

public class CouponNotUsableException : Exception
{
    public int CartId { get; }

    public CouponNotUsableException(int cartId, string reason)
        : base($"{reason}. It was removed from the cart, please check the new price.")
    {
        CartId = cartId;
    }
}
