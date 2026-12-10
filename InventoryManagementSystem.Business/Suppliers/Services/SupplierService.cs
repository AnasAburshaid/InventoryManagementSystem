using InventoryManagementSystem.Business.Common;
using InventoryManagementSystem.Business.Suppliers.DTOs;
using InventoryManagementSystem.DataAccess.Entities;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagementSystem.Business.Suppliers.Services;

public class SupplierService : ISupplierService
{
    private readonly InventoryDbContext _context;

    public SupplierService(InventoryDbContext context)
    {
        _context = context;
    }

    private SupplierOperationStatus ValidateSupplierData(string? phone, string? email)
    {
        if (!string.IsNullOrWhiteSpace(phone))
        {
            var phoneRegex = new System.Text.RegularExpressions.Regex(@"^07\d{8}$");
            if (!phoneRegex.IsMatch(phone.Trim()))
            {
                return SupplierOperationStatus.InvalidPhone;
            }
        }

        if (!string.IsNullOrWhiteSpace(email))
        {
            try
            {
                var addr = new System.Net.Mail.MailAddress(email.Trim());
                if (addr.Address != email.Trim())
                {
                    return SupplierOperationStatus.InvalidEmail;
                }
            }
            catch
            {
                return SupplierOperationStatus.InvalidEmail;
            }
        }

        return SupplierOperationStatus.Success;
    }

    public async Task<IReadOnlyCollection<SupplierResponse>> GetAllAsync()
    {
        return await _context.Suppliers
            .AsNoTracking()
            .OrderBy(s => s.Name)
            .Select(s => new SupplierResponse
            {
                Id = s.Id,
                Name = s.Name,
                Phone = s.Phone,
                Email = s.Email,
                CreatedAt = s.CreatedAt,
                IsActive = s.IsActive,
                CanSupplyAllCategories = s.CanSupplyAllCategories,
                CanSupplyAllBrands = s.CanSupplyAllBrands
            })
            .ToListAsync();
    }

    public async Task<SupplierResponse?> GetByIdAsync(Guid id)
    {
        return await _context.Suppliers
            .AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new SupplierResponse
            {
                Id = s.Id,
                Name = s.Name,
                Phone = s.Phone,
                Email = s.Email,
                CreatedAt = s.CreatedAt,
                IsActive = s.IsActive,
                CanSupplyAllCategories = s.CanSupplyAllCategories,
                CanSupplyAllBrands = s.CanSupplyAllBrands
            })
            .FirstOrDefaultAsync();
    }

    public async Task<SupplierOperationResult<SupplierResponse>> CreateAsync(CreateSupplierRequest request)
    {
        var validationStatus = ValidateSupplierData(request.Phone, request.Email);
        if (validationStatus != SupplierOperationStatus.Success)
        {
            return new SupplierOperationResult<SupplierResponse> { Status = validationStatus };
        }

        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            bool emailExists = await _context.Suppliers.AnyAsync(s => s.Email == request.Email.Trim());
            if (emailExists)
            {
                return new SupplierOperationResult<SupplierResponse> { Status = SupplierOperationStatus.DuplicateEmail };
            }
        }

        var supplier = new Supplier
        {
            Name = request.Name.Trim(),
            Phone = request.Phone?.Trim(),
            Email = request.Email?.Trim(),
            IsActive = true,
            CanSupplyAllCategories = request.CanSupplyAllCategories,
            CanSupplyAllBrands = request.CanSupplyAllBrands
        };

        _context.Suppliers.Add(supplier);
        await _context.SaveChangesAsync();

        return new SupplierOperationResult<SupplierResponse>
        {
            Status = SupplierOperationStatus.Success,
            Data = await GetByIdAsync(supplier.Id)
        };
    }

    public async Task<SupplierOperationResult<SupplierResponse>> UpdateAsync(Guid id, UpdateSupplierRequest request)
    {
        var validationStatus = ValidateSupplierData(request.Phone, request.Email);
        if (validationStatus != SupplierOperationStatus.Success)
        {
            return new SupplierOperationResult<SupplierResponse> { Status = validationStatus };
        }

        var supplier = await _context.Suppliers.FindAsync(id);
        if (supplier is null)
        {
            return new SupplierOperationResult<SupplierResponse> { Status = SupplierOperationStatus.NotFound };
        }

        if (!string.IsNullOrWhiteSpace(request.Email) &&
            !string.Equals(supplier.Email, request.Email.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            bool emailExists = await _context.Suppliers.AnyAsync(s => s.Email == request.Email.Trim());
            if (emailExists)
            {
                return new SupplierOperationResult<SupplierResponse> { Status = SupplierOperationStatus.DuplicateEmail };
            }
        }

        supplier.Name = request.Name.Trim();
        supplier.Phone = request.Phone?.Trim();
        supplier.Email = request.Email?.Trim();
        supplier.CanSupplyAllCategories = request.CanSupplyAllCategories;
        supplier.CanSupplyAllBrands = request.CanSupplyAllBrands;

        await _context.SaveChangesAsync();

        return new SupplierOperationResult<SupplierResponse>
        {
            Status = SupplierOperationStatus.Success,
            Data = await GetByIdAsync(supplier.Id)
        };
    }

    public async Task<SupplierOperationResult<SupplierResponse>> ChangeStatusAsync(Guid id, ChangeSupplierStatusRequest request)
    {
        var supplier = await _context.Suppliers.FindAsync(id);
        if (supplier is null)
        {
            return new SupplierOperationResult<SupplierResponse> { Status = SupplierOperationStatus.NotFound };
        }

        supplier.IsActive = request.IsActive;
        await _context.SaveChangesAsync();

        return new SupplierOperationResult<SupplierResponse>
        {
            Status = SupplierOperationStatus.Success,
            Data = await GetByIdAsync(supplier.Id)
        };
    }

    public async Task<DeleteIntegrityReport?> GetDeleteCheckAsync(Guid id)
    {
        var supplier = await _context.Suppliers
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == id);
        if (supplier is null)
            return null;

        var blockers = new List<DeleteBlockerItem>();

        int poCount = await _context.PurchaseOrders.CountAsync(po => po.SupplierId == id);
        if (poCount > 0)
        {
            blockers.Add(new DeleteBlockerItem
            {
                Entity = "Purchase Orders",
                Count = poCount,
                Reason = "This supplier has historical or active purchase orders that cannot be orphaned.",
                ActionRequired = "Deactivate the supplier instead to preserve procurement history.",
                IsImmutableHistory = true
            });
        }

        int spCount = await _context.SupplierProducts.CountAsync(sp => sp.SupplierId == id);
        if (spCount > 0)
        {
            blockers.Add(new DeleteBlockerItem
            {
                Entity = "Supplier Catalog Mappings",
                Count = spCount,
                Reason = "Products are still linked to this supplier in the sourcing catalog.",
                ActionRequired = "Remove all supplier-product mappings or deactivate the supplier instead.",
                IsImmutableHistory = false
            });
        }

        int movementCount = await _context.SupplierStockMovements.CountAsync(m => m.SupplierId == id);
        if (movementCount > 0)
        {
            blockers.Add(new DeleteBlockerItem
            {
                Entity = "Supplier Stock Ledger",
                Count = movementCount,
                Reason = "Immutable supplier stock movements exist for this vendor.",
                ActionRequired = "Deactivate the supplier instead to preserve audit history.",
                IsImmutableHistory = true
            });
        }

        return new DeleteIntegrityReport
        {
            CanDeactivateInstead = supplier.IsActive,
            Message = blockers.Count == 0
                ? $"Supplier \"{supplier.Name}\" has no dependent records and can be permanently deleted."
                : $"Supplier \"{supplier.Name}\" cannot be deleted because it has {blockers.Count} dependent record group(s). You can deactivate it instead.",
            Blockers = blockers
        };
    }

    public async Task<SupplierOperationResult<bool>> DeleteAsync(Guid id)
    {
        var report = await GetDeleteCheckAsync(id);
        if (report is null)
            return new SupplierOperationResult<bool> { Status = SupplierOperationStatus.NotFound };

        if (!report.CanDelete)
        {
            return new SupplierOperationResult<bool>
            {
                Status = SupplierOperationStatus.HasDependencies,
                DeleteReport = report
            };
        }

        var supplier = await _context.Suppliers
            .Include(s => s.CategoryCapabilities)
            .Include(s => s.BrandCapabilities)
            .FirstOrDefaultAsync(s => s.Id == id);
        if (supplier is null)
            return new SupplierOperationResult<bool> { Status = SupplierOperationStatus.NotFound };

        _context.SupplierCategoryCapabilities.RemoveRange(supplier.CategoryCapabilities);
        _context.SupplierBrandCapabilities.RemoveRange(supplier.BrandCapabilities);
        _context.Suppliers.Remove(supplier);
        await _context.SaveChangesAsync();

        return new SupplierOperationResult<bool>
        {
            Status = SupplierOperationStatus.Success,
            Data = true
        };
    }
}
