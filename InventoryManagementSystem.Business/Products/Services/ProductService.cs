using InventoryManagementSystem.Business.Common;
using InventoryManagementSystem.Business.Products.DTOs;
using InventoryManagementSystem.DataAccess.Entities;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagementSystem.Business.Products.Services
{
    public class ProductService
    {
        private readonly InventoryDbContext _context;
        private readonly SkuGenerator _skuGenerator;

        public ProductService(InventoryDbContext context, SkuGenerator skuGenerator)
        {
            _context = context;
            _skuGenerator = skuGenerator;
        }

        private async Task<string> GenerateUniqueSkuAsync()
        {
            string sku;

            do
            {
                sku = _skuGenerator.Generate();
            }
            while (await _context.Products
                .AnyAsync(product => product.Sku == sku));

            return sku;
        }

        private async Task<bool> IsDuplicateProductAsync(
            string name,
            Guid categoryId,
            Guid? brandId,
            Guid unitOfMeasureId,
            Guid? excludeProductId = null)
        {
            var query = _context.Products.AsNoTracking()
                .Where(product =>
                    product.Name == name &&
                    product.CategoryId == categoryId &&
                    product.BrandId == brandId &&
                    product.UnitOfMeasureId == unitOfMeasureId);

            if (excludeProductId.HasValue)
            {
                query = query.Where(product => product.Id != excludeProductId.Value);
            }

            return await query.AnyAsync();
        }

        public async Task<IReadOnlyCollection<ProductResponse>> GetAllAsync()
        {
            return await _context.Products
                .AsNoTracking()
                .OrderBy(product => product.Name)
                .Select(product => new ProductResponse
                {
                    Id = product.Id,
                    SKU = product.Sku,
                    Name = product.Name,
                    UnitOfMeasureId = product.UnitOfMeasureId,
                    UnitOfMeasureName = product.UnitOfMeasure.Name,
                    UnitOfMeasureCode = product.UnitOfMeasure.Code,
                    UnitOfMeasure = product.UnitOfMeasure.Name,
                    ReorderThreshold = product.ReorderThreshold,
                    SellingPrice = product.SellingPrice,

                    CategoryId = product.CategoryId,
                    CategoryName = product.Category.Name,

                    BrandId = product.BrandId,
                    BrandName = product.Brand != null
                        ? product.Brand.Name
                        : null,

                    CreatedAt = product.CreatedAt,
                    IsActive = product.IsActive
                })
                .ToListAsync();
        }

        public async Task<ProductResponse?> GetByIdAsync(Guid id)
        {
            return await _context.Products
                .AsNoTracking()
                .Where(product => product.Id == id)
                .Select(product => new ProductResponse
                {
                    Id = product.Id,
                    SKU = product.Sku,
                    Name = product.Name,
                    UnitOfMeasureId = product.UnitOfMeasureId,
                    UnitOfMeasureName = product.UnitOfMeasure.Name,
                    UnitOfMeasureCode = product.UnitOfMeasure.Code,
                    UnitOfMeasure = product.UnitOfMeasure.Name,
                    ReorderThreshold = product.ReorderThreshold,
                    SellingPrice = product.SellingPrice,

                    CategoryId = product.CategoryId,
                    CategoryName = product.Category.Name,

                    BrandId = product.BrandId,
                    BrandName = product.Brand != null
                        ? product.Brand.Name
                        : null,

                    CreatedAt = product.CreatedAt,
                    IsActive = product.IsActive
                })
                .FirstOrDefaultAsync();
        }

        public async Task<ProductOperationResult<ProductResponse>> CreateAsync(CreateProductRequest request)
        {
            string sku = await GenerateUniqueSkuAsync();
            string name = request.Name.Trim();

            UnitOfMeasure? unitOfMeasure = await _context.UnitOfMeasures
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == request.UnitOfMeasureId);

            if (unitOfMeasure is null)
            {
                return new ProductOperationResult<ProductResponse>
                {
                    Status = ProductOperationStatus.UnitOfMeasureNotFound
                };
            }

            if (!unitOfMeasure.IsActive)
            {
                return new ProductOperationResult<ProductResponse>
                {
                    Status = ProductOperationStatus.UnitOfMeasureInactive
                };
            }

            Category? category = await _context.Categories
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == request.CategoryId);

            if (category is null)
            {
                return new ProductOperationResult<ProductResponse>
                {
                    Status = ProductOperationStatus.CategoryNotFound
                };
            }

            if (!category.IsActive)
            {
                return new ProductOperationResult<ProductResponse>
                {
                    Status = ProductOperationStatus.CategoryInactive
                };
            }

            Brand? brand = null;
            if (request.BrandId.HasValue)
            {
                brand = await _context.Brands
                    .AsNoTracking()
                    .FirstOrDefaultAsync(b => b.Id == request.BrandId.Value);

                if (brand is null)
                {
                    return new ProductOperationResult<ProductResponse>
                    {
                        Status = ProductOperationStatus.BrandNotFound
                    };
                }

                if (!brand.IsActive)
                {
                    return new ProductOperationResult<ProductResponse>
                    {
                        Status = ProductOperationStatus.BrandInactive
                    };
                }
            }

            if (await IsDuplicateProductAsync(
                name,
                request.CategoryId,
                request.BrandId,
                request.UnitOfMeasureId))
            {
                return new ProductOperationResult<ProductResponse>
                {
                    Status = ProductOperationStatus.DuplicateProduct
                };
            }

            Product product = new()
            {
                Sku = sku,
                Name = name,
                UnitOfMeasureId = unitOfMeasure.Id,
                ReorderThreshold = request.ReorderThreshold,
                CategoryId = request.CategoryId,
                BrandId = request.BrandId,
                SellingPrice = request.SellingPrice,
                IsActive = true
            };

            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            return new ProductOperationResult<ProductResponse>
            {
                Status = ProductOperationStatus.Success,
                Data = new ProductResponse
                {
                    Id = product.Id,
                    SKU = product.Sku,
                    Name = product.Name,
                    UnitOfMeasureId = product.UnitOfMeasureId,
                    UnitOfMeasureName = unitOfMeasure.Name,
                    UnitOfMeasureCode = unitOfMeasure.Code,
                    UnitOfMeasure = unitOfMeasure.Name,
                    ReorderThreshold = product.ReorderThreshold,
                    SellingPrice = product.SellingPrice,

                    CategoryId = product.CategoryId,
                    CategoryName = category.Name,

                    BrandId = product.BrandId,
                    BrandName = brand?.Name,

                    CreatedAt = product.CreatedAt,
                    IsActive = product.IsActive
                }
            };
        }

        public async Task<ProductOperationResult<ProductResponse>> UpdateAsync(Guid id, UpdateProductRequest request)
        {
            Product? product = await _context.Products.FindAsync(id);

            if (product is null)
            {
                return new ProductOperationResult<ProductResponse>
                {
                    Status = ProductOperationStatus.NotFound
                };
            }

            string name = request.Name.Trim();

            UnitOfMeasure? unitOfMeasure = await _context.UnitOfMeasures
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == request.UnitOfMeasureId);

            if (unitOfMeasure is null)
            {
                return new ProductOperationResult<ProductResponse>
                {
                    Status = ProductOperationStatus.UnitOfMeasureNotFound
                };
            }

            if (!unitOfMeasure.IsActive)
            {
                return new ProductOperationResult<ProductResponse>
                {
                    Status = ProductOperationStatus.UnitOfMeasureInactive
                };
            }

            Category? category = await _context.Categories
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == request.CategoryId);

            if (category is null)
            {
                return new ProductOperationResult<ProductResponse>
                {
                    Status = ProductOperationStatus.CategoryNotFound
                };
            }

            if (!category.IsActive)
            {
                return new ProductOperationResult<ProductResponse>
                {
                    Status = ProductOperationStatus.CategoryInactive
                };
            }

            Brand? brand = null;
            if (request.BrandId.HasValue)
            {
                brand = await _context.Brands
                    .AsNoTracking()
                    .FirstOrDefaultAsync(b => b.Id == request.BrandId.Value);

                if (brand is null)
                {
                    return new ProductOperationResult<ProductResponse>
                    {
                        Status = ProductOperationStatus.BrandNotFound
                    };
                }

                if (!brand.IsActive)
                {
                    return new ProductOperationResult<ProductResponse>
                    {
                        Status = ProductOperationStatus.BrandInactive
                    };
                }
            }

            if (await IsDuplicateProductAsync(
                name,
                request.CategoryId,
                request.BrandId,
                request.UnitOfMeasureId,
                id))
            {
                return new ProductOperationResult<ProductResponse>
                {
                    Status = ProductOperationStatus.DuplicateProduct
                };
            }

            product.Name = name;
            product.UnitOfMeasureId = unitOfMeasure.Id;
            product.ReorderThreshold = request.ReorderThreshold;
            product.CategoryId = request.CategoryId;
            product.BrandId = request.BrandId;
            product.SellingPrice = request.SellingPrice;

            await _context.SaveChangesAsync();

            return new ProductOperationResult<ProductResponse>
            {
                Status = ProductOperationStatus.Success,
                Data = new ProductResponse
                {
                    Id = product.Id,
                    SKU = product.Sku,
                    Name = product.Name,
                    UnitOfMeasureId = product.UnitOfMeasureId,
                    UnitOfMeasureName = unitOfMeasure.Name,
                    UnitOfMeasureCode = unitOfMeasure.Code,
                    UnitOfMeasure = unitOfMeasure.Name,
                    ReorderThreshold = product.ReorderThreshold,
                    SellingPrice = product.SellingPrice,
                    CategoryId = product.CategoryId,
                    CategoryName = category.Name,
                    BrandId = product.BrandId,
                    BrandName = brand?.Name,
                    CreatedAt = product.CreatedAt,
                    IsActive = product.IsActive
                }
            };
        }

        public async Task<ProductOperationResult<ProductResponse>> ChangeStatusAsync(Guid id, ChangeProductStatusRequest request)
        {
            Product? product = await _context.Products.FindAsync(id);

            if (product is null)
            {
                return new ProductOperationResult<ProductResponse>
                {
                    Status = ProductOperationStatus.NotFound
                };
            }

            product.IsActive = request.IsActive;

            await _context.SaveChangesAsync();

            ProductResponse? response = await GetByIdAsync(product.Id);

            return new ProductOperationResult<ProductResponse>
            {
                Status = ProductOperationStatus.Success,
                Data = response
            };
        }

        public async Task<DeleteIntegrityReport?> GetDeleteCheckAsync(Guid id)
        {
            Product? product = await _context.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
            if (product is null)
            {
                return null;
            }

            return await BuildDeleteReportAsync(product);
        }

        public async Task<ProductOperationResult<bool>> DeleteAsync(Guid id)
        {
            Product? product = await _context.Products.FindAsync(id);
            if (product is null)
            {
                return new ProductOperationResult<bool>
                {
                    Status = ProductOperationStatus.NotFound
                };
            }

            DeleteIntegrityReport report = await BuildDeleteReportAsync(product);
            if (!report.CanDelete)
            {
                return new ProductOperationResult<bool>
                {
                    Status = ProductOperationStatus.HasDependencies,
                    Data = false,
                    DeleteReport = report
                };
            }

            _context.Products.Remove(product);
            await _context.SaveChangesAsync();

            return new ProductOperationResult<bool>
            {
                Status = ProductOperationStatus.Success,
                Data = true
            };
        }

        private async Task<DeleteIntegrityReport> BuildDeleteReportAsync(Product product)
        {
            var blockers = new List<DeleteBlockerItem>();

            int stockMovementCount = await _context.StockMovements.CountAsync(m => m.ProductId == product.Id);
            if (stockMovementCount > 0)
            {
                blockers.Add(new DeleteBlockerItem
                {
                    Entity = "StockMovements",
                    Count = stockMovementCount,
                    Reason = $"Referenced by {stockMovementCount} stock movement ledger record(s).",
                    ActionRequired = "Stock movements are part of the immutable audit ledger and cannot be deleted. Deactivate this product instead to prevent future orders or movements.",
                    IsImmutableHistory = true
                });
            }

            int supplierMovementCount = await _context.SupplierStockMovements.CountAsync(m => m.ProductId == product.Id);
            if (supplierMovementCount > 0)
            {
                blockers.Add(new DeleteBlockerItem
                {
                    Entity = "SupplierStockMovements",
                    Count = supplierMovementCount,
                    Reason = $"Referenced by {supplierMovementCount} supplier stock ledger record(s).",
                    ActionRequired = "Supplier stock movements are immutable audit records. Deactivate this product instead.",
                    IsImmutableHistory = true
                });
            }

            int poLineCount = await _context.PurchaseOrderLines.CountAsync(l => l.ProductId == product.Id);
            if (poLineCount > 0)
            {
                int nonDraftPoLines = await _context.PurchaseOrderLines.CountAsync(l => l.ProductId == product.Id && l.PurchaseOrder.Status != "Draft");
                blockers.Add(new DeleteBlockerItem
                {
                    Entity = "PurchaseOrderLines",
                    Count = poLineCount,
                    Reason = $"Included in {poLineCount} purchase order line(s)" + (nonDraftPoLines > 0 ? $" ({nonDraftPoLines} on submitted/received/cancelled orders)." : " (all in Draft orders)."),
                    ActionRequired = nonDraftPoLines > 0
                        ? "Historical or active purchase orders cannot be erased. Deactivate this product instead."
                        : "Remove this product from all Draft purchase orders (or delete those Draft orders) before deleting.",
                    IsImmutableHistory = nonDraftPoLines > 0
                });
            }

            int soLineCount = await _context.SalesOrderLines.CountAsync(l => l.ProductId == product.Id);
            if (soLineCount > 0)
            {
                int nonDraftSoLines = await _context.SalesOrderLines.CountAsync(l => l.ProductId == product.Id && l.SalesOrder.Status != "Draft");
                blockers.Add(new DeleteBlockerItem
                {
                    Entity = "SalesOrderLines",
                    Count = soLineCount,
                    Reason = $"Included in {soLineCount} sales order line(s)" + (nonDraftSoLines > 0 ? $" ({nonDraftSoLines} on confirmed/fulfilled/cancelled orders)." : " (all in Draft orders)."),
                    ActionRequired = nonDraftSoLines > 0
                        ? "Historical or active sales orders cannot be erased. Deactivate this product instead."
                        : "Remove this product from all Draft sales orders (or delete those Draft orders) before deleting.",
                    IsImmutableHistory = nonDraftSoLines > 0
                });
            }

            int stockCountItemCount = await _context.StockCountItems.CountAsync(i => i.ProductId == product.Id);
            if (stockCountItemCount > 0)
            {
                blockers.Add(new DeleteBlockerItem
                {
                    Entity = "StockCountItems",
                    Count = stockCountItemCount,
                    Reason = $"Recorded in {stockCountItemCount} stock count session item(s).",
                    ActionRequired = "Stock count history preserves reconciliation records. Deactivate this product instead.",
                    IsImmutableHistory = true
                });
            }

            int supplierProductCount = await _context.SupplierProducts.CountAsync(sp => sp.ProductId == product.Id);
            if (supplierProductCount > 0)
            {
                blockers.Add(new DeleteBlockerItem
                {
                    Entity = "SupplierProducts",
                    Count = supplierProductCount,
                    Reason = $"Linked to {supplierProductCount} supplier catalog offering(s).",
                    ActionRequired = "Remove or unlink this product from all suppliers in Supplier Products before deleting.",
                    IsImmutableHistory = false
                });
            }

            int settingCount = await _context.WarehouseProductSettings.CountAsync(s => s.ProductId == product.Id);
            if (settingCount > 0)
            {
                blockers.Add(new DeleteBlockerItem
                {
                    Entity = "WarehouseProductSettings",
                    Count = settingCount,
                    Reason = $"Configured in {settingCount} warehouse replenishment/price setting(s).",
                    ActionRequired = "Remove the warehouse product settings for this product before deleting.",
                    IsImmutableHistory = false
                });
            }

            bool canDeactivateInstead = product.IsActive;
            string message = blockers.Count == 0
                ? $"Product '{product.Name}' ({product.Sku}) has no dependent records and can be permanently deleted."
                : blockers.Any(b => b.IsImmutableHistory)
                    ? $"Cannot delete product '{product.Name}' ({product.Sku}) because it is referenced by historical or immutable records. Deactivating it is recommended to preserve data integrity."
                    : $"Cannot delete product '{product.Name}' ({product.Sku}) until {blockers.Count} dependent configuration group(s) are removed.";

            return new DeleteIntegrityReport
            {
                CanDeactivateInstead = canDeactivateInstead,
                Message = message,
                Blockers = blockers
            };
        }
    }
}
