namespace DataAccessLayer.Repository.WishListItem;

public interface IWishListItemRepository : IRepository<Models.WishlistItem>
{
    Task<Models.WishlistItem?> GetWishListItemByWishListIdAndBookIdAsync(int wishId, int bookId);
    
    Task<List<Models.WishlistItem>> GetWishListItemsByWishListIdAsync(int wishId);
    /// <summary>Marks the items as removed, the caller saves the change.</summary>
    Task RemoveByBookIdAsync(int bookId);
}