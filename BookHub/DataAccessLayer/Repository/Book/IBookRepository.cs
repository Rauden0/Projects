     namespace DataAccessLayer.Repository.Book;

    public interface IBookRepository : IRepository<Models.Book>
    {
        Task<Models.Book?> GetBookByIdwithAuthorAndGenre(int id);

        //TODO will be in Author repository
        Task<List<Models.Author>> GetAuthorsByListIds(List<int> ids);

        //TODO will be in Genre rep
        Task<List<Models.Genre>> GetGenresByListIds(List<int> ids);

        /// <summary>Takes the quantity from stock in a single statement. Returns false when there is not enough.</summary>
        Task<bool> TryDecrementStockAsync(int id, int quantity);

        Task IncrementStockAsync(int id, int quantity);
    }