using BusinessLayer.Dto.Review;
using BusinessLayer.Service;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;

namespace BookHub.Controller;

[ApiController]
[Route("/reviews")]
public class ReviewController : ControllerBase
{
    private const string LoginRequired = "A valid X-JWT header is required.";
    private readonly IReviewService _reviewService;
    private readonly ICurrentUserService _currentUser;

    public ReviewController(IReviewService reviewService, ICurrentUserService currentUser)
    {
        _reviewService = reviewService;
        _currentUser = currentUser;
    }

    /// <summary>Everybody can read reviews, but only the author or an admin can change them.</summary>
    private async Task<IActionResult?> CheckReviewAccessAsync(int reviewId)
    {
        if (await _currentUser.GetAsync() is not { } caller)
            return Unauthorized(LoginRequired);
        if (caller.IsAdmin)
            return null;

        var review = await _reviewService.GetReview(reviewId);
        return review.Match<IActionResult?>(
            r => caller.CanAccess(r.UserId) ? null : StatusCode(StatusCodes.Status403Forbidden),
            ex => NotFound(ex.Message));
    }

    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(List<ReviewDto>))]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> GetReviews([FromQuery] ODataQueryOptions<ReviewDto>? options)
    {
        var reviews = await _reviewService.GetReviews(options);
        return reviews.Match<IActionResult>(
            Ok,
            ex => NotFound(ex.Message)
        );
    }
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetReview(int id)
    {
        var review = await _reviewService.GetReview(id);
        return review.Match<IActionResult>(
            Ok,
            ex => NotFound(ex.Message)
        );
    }


    [HttpPost]
    public async Task<IActionResult> AddReview([FromBody] CreateReviewDto dto)
    {
        if (await _currentUser.GetAsync() is not { } caller)
            return Unauthorized(LoginRequired);
        if (!caller.CanAccess(dto.UserId))
            return StatusCode(StatusCodes.Status403Forbidden);

        var review = await _reviewService.AddReview(dto);
        return review.Match<IActionResult>(
            Ok,
            ex => NotFound(ex.Message)
        );
    }
    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateReview(int id, [FromBody] UpdateReviewDto dto)
    {
        if (await CheckReviewAccessAsync(id) is { } denied)
            return denied;

        var review = await _reviewService.UpdateReview(id, dto);
        return review.Match<IActionResult>(
            Ok,
            ex => NotFound(ex.Message)
        );
    }
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteReview(int id)
    {
        if (await CheckReviewAccessAsync(id) is { } denied)
            return denied;

        await _reviewService.DeleteReview(id);
        return NoContent();
    }
}