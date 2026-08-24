using Common.Caching.SampleApi.Models;
using Common.Caching.SampleApi.Services;

namespace Common.Caching.SampleApi.Endpoints;

public static class ProductEndpoints
{
    public static IEndpointRouteBuilder MapProductEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/products").WithTags("Products");

        group.MapGet("/{id:int}", GetProductAsync);
        group.MapMethods("/{id:int}", ["HEAD"], ProductExistsAsync);
        group.MapPut("/{id:int}", UpdateProductAsync);

        return endpoints;
    }

    private static async Task<IResult> GetProductAsync(
        int id,
        IProductService productService,
        CancellationToken cancellationToken)
    {
        var product = await productService.GetProductAsync(id, cancellationToken);

        return product is null ? Results.NotFound() : Results.Ok(product);
    }

    private static async Task<IResult> ProductExistsAsync(
        int id,
        IProductService productService,
        CancellationToken cancellationToken)
    {
        var exists = await productService.ProductExistsAsync(id, cancellationToken);

        return exists ? Results.Ok() : Results.NotFound();
    }

    private static async Task<IResult> UpdateProductAsync(
        int id,
        Product product,
        IProductService productService,
        CancellationToken cancellationToken)
    {
        if (id != product.Id)
        {
            return Results.BadRequest("Route id and product id must match.");
        }

        await productService.UpdateProductAsync(product, cancellationToken);

        return Results.NoContent();
    }
}
