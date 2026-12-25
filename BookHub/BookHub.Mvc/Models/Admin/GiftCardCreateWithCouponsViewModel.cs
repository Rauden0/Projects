using BusinessLayer.Dto.GiftCard;

namespace BookHub.Mvc.Models.Admin;

public class GiftCardCreateWithCouponsViewModel
{
    public GiftCardCreateDto GiftCard { get; set; } = new GiftCardCreateDto();

    [System.ComponentModel.DataAnnotations.Range(1, 1000)]
    public int CouponCount { get; set; } = 1;
}