using System.ComponentModel.DataAnnotations;

namespace BusinessLayer.Dto.GiftCard;

public class GiftCardCreateDto
{
    [Range(typeof(decimal), "0.01", "1000000", ParseLimitsInInvariantCulture = true)]
    public decimal ReductionAmount { get; set; }
    public DateTime ValidFrom { get; set; }
    public DateTime ValidTo { get; set; }
    
}