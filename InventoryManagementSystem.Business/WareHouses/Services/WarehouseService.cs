using InventoryManagementSystem.Business.Common;
using InventoryManagementSystem.Business.Warehouses.DTOs;
using InventoryManagementSystem.DataAccess.Entities;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagementSystem.Business.Warehouses.Services;

public class WarehouseService
{
    private readonly InventoryDbContext _context;
    private readonly WarehouseCodeGenerator _codeGenerator;

    public WarehouseService(
        InventoryDbContext context,
        WarehouseCodeGenerator codeGenerator)
    {
        _context = context;
        _codeGenerator = codeGenerator;
    }

    private async Task<string> GenerateUniqueCodeAsync()
    {
        string code;

        do
        {
            code = _codeGenerator.Generate();
        }
        while (await _context.Warehouses
            .AnyAsync(warehouse => warehouse.Code == code));

        return code;
    }

    private async Task<bool> IsDuplicateWarehouseAsync(
        string name,
        string? address,
        Guid? excludeWarehouseId = null)
    {
        return await _context.Warehouses
            .AnyAsync(warehouse =>
                warehouse.Name == name &&
                warehouse.Address == address &&
                (!excludeWarehouseId.HasValue ||
                 warehouse.Id != excludeWarehouseId.Value));
    }

    public async Task<IReadOnlyCollection<WarehouseResponse>> GetAllAsync(IQueryable<Guid>? allowedWarehouseIds = null)
    {
        var warehouses = _context.Warehouses.AsNoTracking();
        if (allowedWarehouseIds is not null)
            warehouses = warehouses.Where(warehouse => allowedWarehouseIds.Contains(warehouse.Id));

        return await warehouses
            .OrderBy(warehouse => warehouse.Name)
            .Select(warehouse => new WarehouseResponse
            {
                Id = warehouse.Id,
                Name = warehouse.Name,
                Code = warehouse.Code,
                Address = warehouse.Address,
                CreatedAt = warehouse.CreatedAt,
                IsActive = warehouse.IsActive,
                CanAcceptAllCategories = warehouse.CanAcceptAllCategories
            })
            .ToListAsync();
    }

    public async Task<WarehouseResponse?> GetByIdAsync(Guid id)
    {
        return await _context.Warehouses
            .AsNoTracking()
            .Where(warehouse => warehouse.Id == id)
            .Select(warehouse => new WarehouseResponse
            {
                Id = warehouse.Id,
                Name = warehouse.Name,
                Code = warehouse.Code,
                Address = warehouse.Address,
                CreatedAt = warehouse.CreatedAt,
                IsActive = warehouse.IsActive,
                CanAcceptAllCategories = warehouse.CanAcceptAllCategories
            })
            .FirstOrDefaultAsync();
    }

    public async Task<WarehouseOperationResult<WarehouseResponse>> CreateAsync(
        CreateWarehouseRequest request)
    {
        string name = request.Name.Trim();

        string? address = string.IsNullOrWhiteSpace(request.Address)
            ? null
            : request.Address.Trim();

        if (await IsDuplicateWarehouseAsync(name, address))
        {
            return new WarehouseOperationResult<WarehouseResponse>
            {
                Status = WarehouseOperationStatus.DuplicateWarehouse
            };
        }

        string code = await GenerateUniqueCodeAsync();

        Warehouse warehouse = new()
        {
            Name = name,
            Code = code,
            Address = address,
            IsActive = true,
            CanAcceptAllCategories = request.CanAcceptAllCategories
        };

        _context.Warehouses.Add(warehouse);
        await _context.SaveChangesAsync();

        return Success(warehouse);
    }

    public async Task<WarehouseOperationResult<WarehouseResponse>> UpdateAsync(
        Guid id,
        UpdateWarehouseRequest request)
    {
        Warehouse? warehouse =
            await _context.Warehouses.FindAsync(id);

        if (warehouse is null)
        {
            return new WarehouseOperationResult<WarehouseResponse>
            {
                Status = WarehouseOperationStatus.NotFound
            };
        }

        string name = request.Name.Trim();

        string? address = string.IsNullOrWhiteSpace(request.Address)
            ? null
            : request.Address.Trim();

        if (await IsDuplicateWarehouseAsync(
            name,
            address,
            id))
        {
            return new WarehouseOperationResult<WarehouseResponse>
            {
                Status = WarehouseOperationStatus.DuplicateWarehouse
            };
        }

        warehouse.Name = name;
        warehouse.Address = address;
        warehouse.CanAcceptAllCategories = request.CanAcceptAllCategories;

        await _context.SaveChangesAsync();

        return Success(warehouse);
    }

    public async Task<WarehouseOperationResult<WarehouseResponse>> ChangeStatusAsync(
        Guid id,
        ChangeWarehouseStatusRequest request)
    {
        Warehouse? warehouse =
            await _context.Warehouses.FindAsync(id);

        if (warehouse is null)
        {
            return new WarehouseOperationResult<WarehouseResponse>
            {
                Status = WarehouseOperationStatus.NotFound
            };
        }

        warehouse.IsActive = request.IsActive;

        await _context.SaveChangesAsync();

        return Success(warehouse);
    }

    public async Task<DeleteIntegrityReport?> GetDeleteCheckAsync(Guid id)
    {
        Warehouse? warehouse = await _context.Warehouses.AsNoTracking().FirstOrDefaultAsync(w => w.Id == id);
        if (warehouse is null)
        {
            return null;
        }

        return await BuildDeleteReportAsync(warehouse);
    }

    public async Task<WarehouseOperationResult<bool>> DeleteAsync(Guid id)
    {
        Warehouse? warehouse = await _context.Warehouses.FindAsync(id);
        if (warehouse is null)
        {
            return new WarehouseOperationResult<bool>
            {
                Status = WarehouseOperationStatus.NotFound
            };
        }

        DeleteIntegrityReport report = await BuildDeleteReportAsync(warehouse);
        if (!report.CanDelete)
        {
            return new WarehouseOperationResult<bool>
            {
                Status = WarehouseOperationStatus.HasDependencies,
                Data = false,
                DeleteReport = report
            };
        }

        _context.Warehouses.Remove(warehouse);
        await _context.SaveChangesAsync();

        return new WarehouseOperationResult<bool>
        {
            Status = WarehouseOperationStatus.Success,
            Data = true
        };
    }

    private async Task<DeleteIntegrityReport> BuildDeleteReportAsync(Warehouse warehouse)
    {
        var blockers = new List<DeleteBlockerItem>();

        int stockMovementCount = await _context.StockMovements.CountAsync(m => m.WarehouseId == warehouse.Id);
        if (stockMovementCount > 0)
        {
            blockers.Add(new DeleteBlockerItem
            {
                Entity = "StockMovements",
                Count = stockMovementCount,
                Reason = $"Contains {stockMovementCount} stock movement ledger record(s).",
                ActionRequired = "Stock movements are immutable audit history and cannot be deleted. Deactivate this warehouse instead to close it from operations.",
                IsImmutableHistory = true
            });
        }

        int poCount = await _context.PurchaseOrders.CountAsync(po => po.WarehouseId == warehouse.Id);
        if (poCount > 0)
        {
            int nonDraftPoCount = await _context.PurchaseOrders.CountAsync(po => po.WarehouseId == warehouse.Id && po.Status != "Draft");
            blockers.Add(new DeleteBlockerItem
            {
                Entity = "PurchaseOrders",
                Count = poCount,
                Reason = $"Referenced by {poCount} purchase order(s)" + (nonDraftPoCount > 0 ? $" ({nonDraftPoCount} submitted/received/cancelled)." : " (all Drafts)."),
                ActionRequired = nonDraftPoCount > 0
                    ? "Non-draft purchase orders cannot be deleted. Deactivate this warehouse instead."
                    : "Delete all Draft purchase orders for this warehouse before deleting the warehouse.",
                IsImmutableHistory = nonDraftPoCount > 0
            });
        }

        int soCount = await _context.SalesOrders.CountAsync(so => so.WarehouseId == warehouse.Id);
        if (soCount > 0)
        {
            int nonDraftSoCount = await _context.SalesOrders.CountAsync(so => so.WarehouseId == warehouse.Id && so.Status != "Draft");
            blockers.Add(new DeleteBlockerItem
            {
                Entity = "SalesOrders",
                Count = soCount,
                Reason = $"Referenced by {soCount} sales order(s)" + (nonDraftSoCount > 0 ? $" ({nonDraftSoCount} confirmed/fulfilled/cancelled)." : " (all Drafts)."),
                ActionRequired = nonDraftSoCount > 0
                    ? "Non-draft sales orders cannot be deleted. Deactivate this warehouse instead."
                    : "Delete all Draft sales orders for this warehouse before deleting the warehouse.",
                IsImmutableHistory = nonDraftSoCount > 0
            });
        }

        int countSessions = await _context.StockCountSessions.CountAsync(s => s.WarehouseId == warehouse.Id);
        if (countSessions > 0)
        {
            blockers.Add(new DeleteBlockerItem
            {
                Entity = "StockCountSessions",
                Count = countSessions,
                Reason = $"Contains {countSessions} stock count session(s).",
                ActionRequired = "Stock count sessions are part of inventory audit records. Deactivate this warehouse instead.",
                IsImmutableHistory = true
            });
        }

        int assignmentCount = await _context.WarehouseAssignments.CountAsync(a => a.WarehouseId == warehouse.Id);
        if (assignmentCount > 0)
        {
            blockers.Add(new DeleteBlockerItem
            {
                Entity = "WarehouseAssignments",
                Count = assignmentCount,
                Reason = $"{assignmentCount} user warehouse assignment(s) exist.",
                ActionRequired = "Remove all user assignments for this warehouse in Users & Permissions before deleting.",
                IsImmutableHistory = false
            });
        }

        int restrictionCount = await _context.WarehouseCategoryRestrictions.CountAsync(r => r.WarehouseId == warehouse.Id);
        if (restrictionCount > 0)
        {
            blockers.Add(new DeleteBlockerItem
            {
                Entity = "WarehouseCategoryRestrictions",
                Count = restrictionCount,
                Reason = $"{restrictionCount} category restriction rule(s) configured.",
                ActionRequired = "Clear category restrictions (or enable 'Accept All Categories') on the warehouse before deleting.",
                IsImmutableHistory = false
            });
        }

        int settingCount = await _context.WarehouseProductSettings.CountAsync(s => s.WarehouseId == warehouse.Id);
        if (settingCount > 0)
        {
            blockers.Add(new DeleteBlockerItem
            {
                Entity = "WarehouseProductSettings",
                Count = settingCount,
                Reason = $"{settingCount} warehouse product setting(s) configured.",
                ActionRequired = "Remove all replenishment/price settings for this warehouse before deleting.",
                IsImmutableHistory = false
            });
        }

        bool canDeactivateInstead = warehouse.IsActive;
        string message = blockers.Count == 0
            ? $"Warehouse '{warehouse.Name}' ({warehouse.Code}) has no dependent records and can be permanently deleted."
            : blockers.Any(b => b.IsImmutableHistory)
                ? $"Cannot delete warehouse '{warehouse.Name}' ({warehouse.Code}) because it has historical or immutable records. Deactivating it is recommended to preserve audit integrity."
                : $"Cannot delete warehouse '{warehouse.Name}' ({warehouse.Code}) until {blockers.Count} dependent configuration group(s) are removed.";

        return new DeleteIntegrityReport
        {
            CanDeactivateInstead = canDeactivateInstead,
            Message = message,
            Blockers = blockers
        };
    }

    private static WarehouseOperationResult<WarehouseResponse> Success(
        Warehouse warehouse)
    {
        return new WarehouseOperationResult<WarehouseResponse>
        {
            Status = WarehouseOperationStatus.Success,
            Data = new WarehouseResponse
            {
                Id = warehouse.Id,
                Name = warehouse.Name,
                Code = warehouse.Code,
                Address = warehouse.Address,
                CreatedAt = warehouse.CreatedAt,
                IsActive = warehouse.IsActive,
                CanAcceptAllCategories = warehouse.CanAcceptAllCategories
            }
        };
    }
}
