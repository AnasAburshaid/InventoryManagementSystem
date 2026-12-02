using InventoryManagementSystem.Business.AuditLogs.Services;
using InventoryManagementSystem.Business.Common;
using InventoryManagementSystem.Business.Products.DTOs;
using InventoryManagementSystem.Business.WarehouseAssignments.Services;
using InventoryManagementSystem.Business.Warehouses;
using InventoryManagementSystem.Business.Warehouses.DTOs;
using InventoryManagementSystem.Business.Warehouses.Restrictions.DTOs;
using InventoryManagementSystem.Business.Warehouses.Restrictions.Services;
using InventoryManagementSystem.Business.Warehouses.Services;
using InventoryManagementSystem.DataAccess.Entities;
using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagementSystem.API.Controllers;

[ApiController]
[Route("api/warehouses")]
[Authorize]
public class WarehousesController : ControllerBase
{
    private readonly WarehouseService _warehouseService;
    private readonly IWarehouseRestrictionService _warehouseRestrictionService;
    private readonly WarehouseAccess _warehouseAccess;

    public WarehousesController(
        WarehouseService warehouseService,
        IWarehouseRestrictionService warehouseRestrictionService,
        WarehouseAccess warehouseAccess)
    {
        _warehouseService = warehouseService;
        _warehouseRestrictionService = warehouseRestrictionService;
        _warehouseAccess = warehouseAccess;
    }

    [HttpGet]
    [ProducesResponseType(
        typeof(IReadOnlyCollection<WarehouseResponse>),
        StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyCollection<WarehouseResponse>>> GetAll()
    {
        IReadOnlyCollection<WarehouseResponse> warehouses
            = await _warehouseService.GetAllAsync(WarehouseAccess.IsAdmin(User) ? null
                : _warehouseAccess.AssignedWarehouseIds(User, WarehouseAssignmentRole.Employee));
        return Ok(warehouses);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(
        typeof(WarehouseResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WarehouseResponse>> GetById(Guid id)
    {
        if (!await CanReadWarehouseAsync(id))
            return NotFound();

        WarehouseResponse? warehouse =
            await _warehouseService.GetByIdAsync(id);

        if (warehouse is null)
        {
            return NotFound(new
            {
                message = "Warehouse was not found."
            });
        }

        return Ok(warehouse);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ProducesResponseType(
        typeof(WarehouseResponse),
        StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<WarehouseResponse>> Create(
        [FromBody] CreateWarehouseRequest request)
    {
        WarehouseOperationResult<WarehouseResponse> result =
            await _warehouseService.CreateAsync(request);

        if (result.Status == WarehouseOperationStatus.DuplicateWarehouse)
        {
            return Conflict(new
            {
                message ="A warehouse with the same name and address already exists."
            });
        }

        if (result.Status != WarehouseOperationStatus.Success ||
            result.Data is null)
        {
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new { message = "An unexpected error occurred." });
        }

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Data.Id },
            result.Data);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(
        typeof(WarehouseResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<WarehouseResponse>> Update(
        Guid id,
        [FromBody] UpdateWarehouseRequest request)
    {
        WarehouseOperationResult<WarehouseResponse> result =
            await _warehouseService.UpdateAsync(id, request);

        if (result.Status == WarehouseOperationStatus.NotFound)
        {
            return NotFound(new
            {
                message = "Warehouse was not found."
            });
        }

        if (result.Status == WarehouseOperationStatus.DuplicateWarehouse)
        {
            return Conflict(new
            {
                message = "A warehouse with the same name and address already exists."
            });
        }

        if (result.Status != WarehouseOperationStatus.Success ||
            result.Data is null)
        {
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new { message = "An unexpected error occurred." });
        }

        return Ok(result.Data);
    }

    [Authorize(Roles = "Admin")]
    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType(
        typeof(WarehouseResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<WarehouseResponse>> ChangeStatus(
        Guid id,
        [FromBody] ChangeWarehouseStatusRequest request)
    {
        WarehouseOperationResult<WarehouseResponse> result =
            await _warehouseService.ChangeStatusAsync(id, request);

        if (result.Status == WarehouseOperationStatus.NotFound)
        {
            return NotFound(new
            {
                message = "Warehouse was not found."
            });
        }

        if (result.Status != WarehouseOperationStatus.Success ||
            result.Data is null)
        {
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new { message = "An unexpected error occurred." });
        }

        return Ok(result.Data);
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("{id:guid}/delete-check")]
    [ProducesResponseType(typeof(DeleteIntegrityReport), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DeleteIntegrityReport>> GetDeleteCheck(Guid id)
    {
        DeleteIntegrityReport? report = await _warehouseService.GetDeleteCheckAsync(id);
        if (report is null)
        {
            return NotFound(new { message = "Warehouse was not found." });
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
        WarehouseOperationResult<bool> result = await _warehouseService.DeleteAsync(id);

        if (result.Status == WarehouseOperationStatus.NotFound)
        {
            return NotFound(new { message = "Warehouse was not found." });
        }

        if (result.Status == WarehouseOperationStatus.HasDependencies && result.DeleteReport is not null)
        {
            return Conflict(result.DeleteReport);
        }

        if (result.Status != WarehouseOperationStatus.Success)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new { message = "An unexpected error occurred." });
        }

        return Ok(new { message = "Warehouse permanently deleted." });
    }

    [HttpGet("{id:guid}/categories")]
    [ProducesResponseType(typeof(WarehouseCategoryRestrictionsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WarehouseCategoryRestrictionsResponse>> GetCategories(Guid id)
    {
        if (!await CanReadWarehouseAsync(id))
            return NotFound();

        var response = await _warehouseRestrictionService.GetRestrictionsAsync(id);
        if (response is null)
        {
            return NotFound(new { message = "Warehouse was not found." });
        }
        return Ok(response);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:guid}/categories")]
    [ProducesResponseType(typeof(WarehouseCategoryRestrictionsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WarehouseCategoryRestrictionsResponse>> SetCategories(
        Guid id,
        [FromBody] SetWarehouseCategoryRestrictionsRequest request)
    {
        var (isSuccess, error, data) = await _warehouseRestrictionService.SetCategoriesAsync(id, request.CategoryIds);
        if (!isSuccess)
        {
            if (error != null && error.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(new { message = error });
            return BadRequest(new { message = error });
        }
        return Ok(data);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:guid}/category-flag")]
    [ProducesResponseType(typeof(WarehouseCategoryRestrictionsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WarehouseCategoryRestrictionsResponse>> UpdateCategoryFlag(
        Guid id,
        [FromBody] UpdateWarehouseCategoryFlagsRequest request)
    {
        var (isSuccess, error, data) = await _warehouseRestrictionService.UpdateFlagAsync(id, request.CanAcceptAllCategories);
        if (!isSuccess)
        {
            if (error != null && error.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(new { message = error });
            return BadRequest(new { message = error });
        }
        return Ok(data);
    }

    [HttpGet("{id:guid}/category-eligibility/{categoryId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult> CheckCategoryEligibility(Guid id, Guid categoryId)
    {
        if (!await CanReadWarehouseAsync(id))
            return NotFound();

        var (isEligible, reason) = await _warehouseRestrictionService.ValidateCategoryEligibilityAsync(id, categoryId);
        return Ok(new { isEligible, reason });
    }

    [HttpGet("{id:guid}/eligible-products")]
    [ProducesResponseType(typeof(IReadOnlyCollection<ProductResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyCollection<ProductResponse>>> GetEligibleProducts(Guid id)
    {
        if (!await CanReadWarehouseAsync(id))
            return NotFound();

        var products = await _warehouseRestrictionService.GetEligibleProductsAsync(id);
        return Ok(products);
    }

    [HttpGet("{warehouseId:guid}/selling-prices")]
    [Authorize(Policy = "RequireWarehouseEmployee")]
    public async Task<ActionResult> GetWarehouseSellingPrices(
        Guid warehouseId,
        [FromServices] InventoryDbContext db,
        CancellationToken ct)
    {
        var warehouse = await db.Warehouses.AsNoTracking().FirstOrDefaultAsync(w => w.Id == warehouseId, ct);
        if (warehouse is null)
            return NotFound(new { message = "Warehouse was not found." });

        var settings = await db.WarehouseProductSettings.AsNoTracking()
            .Where(s => s.WarehouseId == warehouseId && s.SellingPrice != null)
            .Select(s => new
            {
                s.ProductId,
                s.SellingPrice,
                s.UpdatedAt
            })
            .ToListAsync(ct);

        return Ok(settings);
    }

    [HttpPut("{warehouseId:guid}/selling-prices/{productId:guid}")]
    [Authorize(Policy = "RequireWarehouseSupervisor")]
    public async Task<ActionResult> UpsertWarehouseSellingPrice(
        Guid warehouseId,
        Guid productId,
        [FromBody] UpdateWarehouseSellingPriceRequest request,
        [FromServices] InventoryDbContext db,
        [FromServices] IAuditLogService auditLogService,
        CancellationToken ct)
    {
        if (request.SellingPrice is < 0)
            return BadRequest(new { message = "Selling price cannot be negative." });

        var warehouse = await db.Warehouses.AsNoTracking().FirstOrDefaultAsync(w => w.Id == warehouseId && w.IsActive, ct);
        if (warehouse is null)
            return NotFound(new { message = "Active warehouse was not found." });

        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId && p.IsActive, ct);
        if (product is null)
            return NotFound(new { message = "Active product was not found." });

        var setting = await db.WarehouseProductSettings
            .FirstOrDefaultAsync(s => s.WarehouseId == warehouseId && s.ProductId == productId, ct);

        decimal? previousPrice = setting?.SellingPrice;
        if (setting is null)
        {
            setting = new WarehouseProductSetting
            {
                Id = Guid.NewGuid(),
                WarehouseId = warehouseId,
                ProductId = productId,
                ReorderPoint = 0m,
                TargetStockLevel = 0m,
                MinOrderQuantity = 1m,
                SellingPrice = request.SellingPrice,
                IsActive = false,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            db.WarehouseProductSettings.Add(setting);
        }
        else
        {
            setting.SellingPrice = request.SellingPrice;
            setting.UpdatedAt = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);

        await auditLogService.LogAsync(
            "UpdateWarehouseSellingPrice",
            "WarehouseProductSetting",
            setting.Id.ToString(),
            warehouseId,
            new
            {
                warehouseName = warehouse.Name,
                productName = product.Name,
                productSku = product.Sku,
                previousSellingPrice = previousPrice,
                sellingPrice = request.SellingPrice
            },
            ct);

        return Ok(new
        {
            warehouseId,
            productId,
            sellingPrice = setting.SellingPrice,
            updatedAt = setting.UpdatedAt
        });
    }

    public sealed record UpdateWarehouseSellingPriceRequest(decimal? SellingPrice);

    private Task<bool> CanReadWarehouseAsync(Guid id) =>
        _warehouseAccess.CanAccessAsync(User, id, WarehouseAssignmentRole.Employee, HttpContext.RequestAborted);
}
