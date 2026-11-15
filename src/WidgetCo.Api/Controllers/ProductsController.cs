using MediatR;
using Microsoft.AspNetCore.Mvc;
using WidgetCo.Api.Contracts;
using WidgetCo.Application.Common.Models;
using WidgetCo.Application.Products.Commands.CreateProduct;
using WidgetCo.Application.Products.Commands.UpdateProduct;
using WidgetCo.Application.Products.Commands.UploadProductImage;
using WidgetCo.Application.Products.Dtos;
using WidgetCo.Application.Products.Queries.GetProduct;
using WidgetCo.Application.Products.Queries.ListProducts;
using WidgetCo.Application.Reviews.Commands.PostReview;
using WidgetCo.Application.Reviews.Dtos;
using WidgetCo.Application.Reviews.Queries.GetProductReviews;

namespace WidgetCo.Api.Controllers;

[ApiController]
[Route("api/products")]
public sealed class ProductsController(IMediator mediator) : ControllerBase
{
    /// <summary>Active products, paged (pageSize max 50), optionally per category.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<ProductSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] int? categoryId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
        => Ok(await mediator.Send(new ListProductsQuery(categoryId, page, pageSize), cancellationToken));

    /// <summary>Product details, with short-lived (15 min) read-only image URLs.</summary>
    [HttpGet("{id:guid}", Name = RouteNames.GetProduct)]
    [ProducesResponseType<ProductDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
        => Ok(await mediator.Send(new GetProductQuery(id), cancellationToken));

    [HttpPost]
    [ProducesResponseType<CreatedResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(CreateProductCommand command, CancellationToken cancellationToken)
    {
        var id = await mediator.Send(command, cancellationToken);
        return CreatedAtRoute(RouteNames.GetProduct, new { id }, new CreatedResponse(id));
    }

    /// <summary>Update a product. Send the "version" from GET; 409 means someone else changed it first.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(Guid id, UpdateProductRequest body, CancellationToken cancellationToken)
    {
        await mediator.Send(new UpdateProductCommand(id, body.Name, body.Description, body.Specifications, body.Price,
            body.IsActive, body.Version), cancellationToken);
        return NoContent();
    }

    /// <summary>Upload a product image (jpeg/png/webp, max 5 MB) as multipart/form-data field "file".</summary>
    [HttpPost("{id:guid}/images")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [ProducesResponseType<CreatedResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UploadImage(Guid id, IFormFile file, CancellationToken cancellationToken)
    {
        await using var content = file.OpenReadStream();
        var imageId = await mediator.Send(new UploadProductImageCommand(id, file.ContentType, file.Length, content), cancellationToken);
        return CreatedAtRoute(RouteNames.GetProduct, new { id }, new CreatedResponse(imageId));
    }
}

[ApiController]
[Route("api/products/{productId:guid}/reviews")]
public sealed class ProductReviewsController(IMediator mediator) : ControllerBase
{
    /// <summary>Reviews of one product, newest first. Pass the returned continuationToken to get the next page.</summary>
    [HttpGet(Name = RouteNames.GetProductReviews)]
    [ProducesResponseType<TokenPage<ReviewDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(Guid productId, [FromQuery] string? continuationToken, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
        => Ok(await mediator.Send(new GetProductReviewsQuery(productId, continuationToken, pageSize), cancellationToken));

    /// <summary>Post an anonymous review. No login, no user id; e-mail addresses in the text are rejected.</summary>
    [HttpPost]
    [ProducesResponseType<CreatedResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Post(Guid productId, PostReviewRequest body, CancellationToken cancellationToken)
    {
        var id = await mediator.Send(new PostReviewCommand(productId, body.Rating, body.Title, body.Body, body.Alias), cancellationToken);
        return CreatedAtRoute(RouteNames.GetProductReviews, new { productId }, new CreatedResponse(id));
    }
}
