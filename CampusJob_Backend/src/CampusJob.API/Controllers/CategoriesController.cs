using CampusJob.Application.Features.Categories.DTOs;
using CampusJob.Application.Features.Categories.Queries.GetCategories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/categories")]
public class CategoriesController : ControllerBase
{
    private readonly GetCategoriesHandler _getCategoriesHandler;

    public CategoriesController(GetCategoriesHandler getCategoriesHandler)
    {
        _getCategoriesHandler = getCategoriesHandler;
    }

    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<CategoryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CategoryDto>>> GetCategories(CancellationToken cancellationToken)
    {
        var result = await _getCategoriesHandler.HandleAsync(new GetCategoriesQuery(), cancellationToken);
        return Ok(result.Value);
    }
}
