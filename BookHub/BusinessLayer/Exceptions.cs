namespace BusinessLayer;

public class InsufficientStockException : Exception
{
    public InsufficientStockException(string bookName, int requested, int available)
        : base(available > 0
            ? $"Not enough copies of \"{bookName}\" in stock: you want {requested}, only {available} left."
            : $"\"{bookName}\" is sold out.")
    {
    }
}
