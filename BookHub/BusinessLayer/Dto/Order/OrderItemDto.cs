namespace BusinessLayer.Dto.Order;

public class OrderItemDto
{
    public int BookId { get; set; }
    public int OrderId { get; set; }
    public int Quantity { get; set; }

    /// <summary>Unit price at the time of the order. Only for reading, changes take the price from the shop.</summary>
    public float? Price { get; set; }
}