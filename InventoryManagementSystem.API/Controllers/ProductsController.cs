using InventoryManagementSystem.Business.Common;
using InventoryManagementSystem.Business.Products;
using InventoryManagementSystem.Business.Products.DTOs;
using InventoryManagementSystem.Business.Products.Services;
using InventoryManagementSystem.Business.Suppliers.Capabilities.Services;
using InventoryManagementSystem.Business.Suppliers.DTOs;
using InventoryManagementSystem.Business.WarehouseAssignments.Services;
using InventoryManagementSystem.DataAccess.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagementSystem.API.Controllers;

[ApiController]
[Route("api/products")]
[Authorize]
public class ProductsController : ControllerBase
{
    private readonly ProductService _productService;
    private readonly ISupplierCapabilityService _supplierCapabilityService;
    private readonly WarehouseAccess _warehouseAccess;

    public ProductsController(ProductService productService, ISupplierCapabilityService supplierCapabilityService, WarehouseAccess warehouseAccess)
    {
        _productService = productService;
        _supplierCapabilityService = supplierCapabilityService;
        _warehouseAccess = warehouseAccess;
    }

    [HttpGet]
    [ProducesResponseType(
        typeof(IReadOnlyCollection<ProductResponse>),
        StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyCollection<ProductResponse>>> GetAll()
    {
        IReadOnlyCollection<ProductResponse> products =
            await _productService.GetAllAsync();

        return Ok(products);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(
        typeof(ProductResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductResponse>> GetById(Guid id)
    {
        ProductResponse? product =
            await _productService.GetByIdAsync(id);

        if (product is null)
        {
            return NotFound(new
            {
                message = "Product was not found."
            });
        }

        return Ok(product);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ProducesResponseType(
        typeof(ProductResponse),
        StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ProductResponse>> Create(
        [FromBody] CreateProductRequest request)
    {
        ProductOperationResult<ProductResponse> result =
            await _productService.CreateAsync(request);

        switch (result.Status)
        {
            case ProductOperationStatus.DuplicateSKU:
                return Conflict(new
                {
                    message = "A product with this SKU already exists."
                });

            case ProductOperationStatus.CategoryNotFound:
                return NotFound(new
                {
                    message = "Category was not found."
                });

            case ProductOperationStatus.CategoryInactive:
                return BadRequest(new
                {
                    message = "The selected category is inactive."
                });

            case ProductOperationStatus.BrandNotFound:
                return NotFound(new
                {
                    message = "Brand was not found."
                });

            case ProductOperationStatus.BrandInactive:
                return BadRequest(new
                {
                    message = "The selected brand is inactive."
                });

            case ProductOperationStatus.InvalidUnitOfMeasure:
            case ProductOperationStatus.UnitOfMeasureNotFound:
                return NotFound(new
                {
                    message = "Unit of measure was not found."
                });

            case ProductOperationStatus.UnitOfMeasureInactive:
                return BadRequest(new
                {
                    message = "The selected unit of measure is inactive."
                });
            case ProductOperationStatus.DuplicateProduct:
                return Conflict(new
                {
                    message = "A product with the same name, category, brand, and unit of measure already exists."
                });
        }

        if (result.Status != ProductOperationStatus.Success ||
            result.Data is null)
        {
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new
                {
                    message = "An unexpected error occurred."
                });
        }

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Data.Id },
            result.Data);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(
    typeof(ProductResponse),
    StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ProductResponse>> Update(
    Guid id,
    [FromBody] UpdateProductRequest request)
    {
        ProductOperationResult<ProductResponse> result =
            await _productService.UpdateAsync(id, request);

        switch (result.Status)
        {
            case ProductOperationStatus.NotFound:
                return NotFound(new
                {
                    message = "Product was not found."
                });

            case ProductOperationStatus.DuplicateProduct:
                return Conflict(new
                {
                    message =
                        "A product with the same name, category, brand, and unit of measure already exists."
                });

            case ProductOperationStatus.CategoryNotFound:
                return NotFound(new
                {
                    message = "Category was not found."
                });

            case ProductOperationStatus.CategoryInactive:
                return BadRequest(new
                {
                    message = "The selected category is inactive."
                });

            case ProductOperationStatus.BrandNotFound:
                return NotFound(new
                {
                    message = "Brand was not found."
                });

            case ProductOperationStatus.BrandInactive:
                return BadRequest(new
                {
                    message = "The selected brand is inactive."
                });

            case ProductOperationStatus.InvalidUnitOfMeasure:
            case ProductOperationStatus.UnitOfMeasureNotFound:
                return NotFound(new
                {
                    message = "Unit of measure was not found."
                });

            case ProductOperationStatus.UnitOfMeasureInactive:
                return BadRequest(new
                {
                    message = "The selected unit of measure is inactive."
                });
        }

        if (result.Status != ProductOperationStatus.Success ||
            result.Data is null)
        {
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new
                {
                    message = "An unexpected error occurred."
                });
        }

        return Ok(result.Data);
    }


    [Authorize(Roles = "Admin")]
    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType(
    typeof(ProductResponse),
    StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ProductResponse>> ChangeStatus(
    Guid id,
    [FromBody] ChangeProductStatusRequest request)
    {
        ProductOperationResult<ProductResponse> result =
            await _productService.ChangeStatusAsync(id, request);

        if (result.Status == ProductOperationStatus.NotFound)
        {
            return NotFound(new
            {
                message = "Product was not found."
            });
        }

        if (result.Status != ProductOperationStatus.Success ||
            result.Data is null)
        {
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new
                {
                    message = "An unexpected error occurred."
                });
        }

        return Ok(result.Data);
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("{id:guid}/delete-check")]
    [ProducesResponseType(typeof(DeleteIntegrityReport), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DeleteIntegrityReport>> GetDeleteCheck(Guid id)
    {
        DeleteIntegrityReport? report = await _productService.GetDeleteCheckAsync(id);
        if (report is null)
        {
            return NotFound(new { message = "Product was not found." });
        }

        return Ok(report);
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(DeleteIntegrityReport), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id)
    {
        ProductOperationResult<bool> result = await _productService.DeleteAsync(id);

        if (result.Status == ProductOperationStatus.NotFound)
        {
            return NotFound(new { message = "Product was not found." });
        }

        if (result.Status == ProductOperationStatus.HasDependencies && result.DeleteReport is not null)
        {
            return Conflict(result.DeleteReport);
        }

        if (result.Status != ProductOperationStatus.Success)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new { message = "An unexpected error occurred." });
        }

        return Ok(new { message = "Product permanently deleted." });
    }

    [HttpGet("{id:guid}/eligible-suppliers")]
    [ProducesResponseType(typeof(IReadOnlyCollection<EligibleSupplierDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyCollection<EligibleSupplierDto>>> GetEligibleSuppliers(Guid id)
    {
        var suppliers = await _supplierCapabilityService.GetEligibleSuppliersForProductAsync(id);
        if (!WarehouseAccess.IsAdmin(User))
        {
            var canSourceStock = await _warehouseAccess.AssignedWarehouseIds(User, WarehouseAssignmentRole.Supervisor)
                .AnyAsync(HttpContext.RequestAborted);
            foreach (var supplier in suppliers)
            {
                supplier.OnHandQuantity = null;
                supplier.ReservedQuantity = null;
                if (!canSourceStock)
                    supplier.AvailableToPromiseQuantity = null;
            }

            if (!canSourceStock)
                return Ok(suppliers.OrderByDescending(supplier => supplier.IsPreferred).ThenBy(supplier => supplier.SupplierName).ToList());
        }

        return Ok(suppliers);
    }
}
