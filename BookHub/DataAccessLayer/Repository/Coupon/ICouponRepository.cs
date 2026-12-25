namespace DataAccessLayer.Repository.Coupon;

public interface ICouponRepository  : IRepository<Models.Coupon>
{
    /// <summary>Marks the coupon as used in a single statement. Returns false when it already was.</summary>
    Task<bool> TryMarkUsedAsync(int id);
}