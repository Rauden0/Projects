namespace DataAccessLayer.Models;

public class Coupon : BaseEntity
{
    public string Code { get; set; } 
    public bool IsUsed { get; set; }
    public int? OrderId { get; set; } 
    public int? GiftCardId { get; set; }
    public virtual GiftCard GiftCard { get; set; }

    /// <summary>Why the coupon cannot be used right now, or null when it can.</summary>
    public string? GetProblem()
    {
        if (IsUsed)
            return "Code was already used";

        var now = DateTime.UtcNow;
        return now < GiftCard.ValidFrom || now > GiftCard.ValidTo ? "Code is not valid at this time" : null;
    }
}