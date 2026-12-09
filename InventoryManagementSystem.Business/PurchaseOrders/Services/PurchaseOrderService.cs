using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using InventoryManagementSystem.Business.AuditLogs.Services;
using InventoryManagementSystem.Business.Orders;
using InventoryManagementSystem.Business.PurchaseOrders.DTOs;
using InventoryManagementSystem.Business.Suppliers.Capabilities.Services;
using InventoryManagementSystem.Business.Suppliers.Stock.Services;
using InventoryManagementSystem.Business.Warehouses.Restrictions.Services;
using InventoryManagementSystem.DataAccess.Entities;
using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagementSystem.Business.PurchaseOrders.Services;

public class PurchaseOrderService : IPurchaseOrderService
{
    private readonly InventoryDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly OrderWarehouseScope _warehouseScope;
    private readonly PurchaseOrderNumberGenerator _numberGenerator;
    private readonly ISupplierCapabilityService _capabilityService;
    private readonly IWarehouseRestrictionService _warehouseRestrictionService;
    private readonly IAuditLogService? _auditLogService;

    public PurchaseOrderService(
        InventoryDbContext context,
        IHttpContextAccessor httpContextAccessor,
        PurchaseOrderNumberGenerator numberGenerator,
        ISupplierCapabilityService capabilityService,
        IWarehouseRestrictionService warehouseRestrictionService,
        IAuditLogService? auditLogService = null)
    {
        _context = context;
        _httpContextAccessor = httpContextAccessor;
        _warehouseScope = new OrderWarehouseScope(context, httpContextAccessor);
        _numberGenerator = numberGenerator;
        _capabilityService = capabilityService;
        _warehouseRestrictionService = warehouseRestrictionService;
        _auditLogService = auditLogService;
    }

    private string GetCurrentUserId()
    {
        return _httpContextAccessor.HttpContext?.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "system";
    }

    public async Task<IReadOnlyCollection<PurchaseOrderResponse>?> GetAllAsync(
        Guid? warehouseId = null,
        Guid? supplierId = null,
        string? status = null,
        DateTime? fromDate = null,
        DateTime? toDate = null)
    {
        if (warehouseId is Guid requestedWarehouse && !await _warehouseScope.CanReadAsync(requestedWarehouse))
            return null;

        var query = _warehouseScope.PurchaseOrders()
            .AsNoTracking()
            .AsSplitQuery()
            .AsQueryable();

        if (warehouseId.HasValue)
        {
            query = query.Where(po => po.WarehouseId == warehouseId.Value);
        }

        if (supplierId.HasValue)
        {
            query = query.Where(po => po.SupplierId == supplierId.Value);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(po => po.Status == status);
        }

        if (fromDate.HasValue)
        {
            DateTime startBoundary = fromDate.Value.Kind == DateTimeKind.Utc ? fromDate.Value : fromDate.Value.Date;
            query = query.Where(po => po.OrderDate >= startBoundary);
        }

        if (toDate.HasValue)
        {
            DateTime endBoundary = toDate.Value.TimeOfDay == TimeSpan.Zero
                ? toDate.Value.Date.AddDays(1).AddTicks(-1)
                : toDate.Value;
            query = query.Where(po => po.OrderDate <= endBoundary);
        }

        return await query
            .OrderByDescending(po => po.UpdatedAt ?? po.CreatedAt)
            .ThenByDescending(po => po.CreatedAt)
            .Select(po => new PurchaseOrderResponse
            {
                Id = po.Id,
                PurchaseOrderNumber = po.PurchaseOrderNumber,
                SupplierId = po.SupplierId,
                SupplierName = po.Supplier != null ? po.Supplier.Name : string.Empty,
                WarehouseId = po.WarehouseId,
                WarehouseName = po.Warehouse != null ? po.Warehouse.Name : string.Empty,
                WarehouseCode = po.Warehouse != null ? po.Warehouse.Code : string.Empty,
                OrderDate = po.OrderDate,
                ExpectedDeliveryDate = po.ExpectedDeliveryDate,
                Status = po.Status,
                Notes = po.Notes,
                CreatedByUserId = po.CreatedByUserId,
                CreatedAt = po.CreatedAt,
                UpdatedAt = po.UpdatedAt,
                Lines = po.PurchaseOrderLines
                    .OrderBy(l => l.LineNumber)
                    .Select(l => new PurchaseOrderLineResponse
                    {
                        Id = l.Id,
                        PurchaseOrderId = l.PurchaseOrderId,
                        LineNumber = l.LineNumber,
                        ProductId = l.ProductId,
                        ProductName = l.Product != null ? l.Product.Name : string.Empty,
                        ProductSku = l.Product != null ? l.Product.Sku : string.Empty,
                        QuantityOrdered = l.QuantityOrdered,
                        QuantityReceived = l.QuantityReceived,
                        UnitCost = l.UnitCost,
                        CreatedAt = l.CreatedAt
                    })
                    .ToList()
            })
            .ToListAsync();
    }

    public Task<PurchaseOrderResponse?> GetByIdAsync(Guid id) =>
        LoadByIdAsync(_warehouseScope.PurchaseOrders(), id);

    private static async Task<PurchaseOrderResponse?> LoadByIdAsync(IQueryable<PurchaseOrder> orders, Guid id)
    {
        var po = await orders
            .AsNoTracking()
            .Include(p => p.Supplier)
            .Include(p => p.Warehouse)
            .Include(p => p.PurchaseOrderLines)
                .ThenInclude(pol => pol.Product)
            .FirstOrDefaultAsync(p => p.Id == id);

        return po is null ? null : MapToResponse(po);
    }

    public async Task<PurchaseOrderResponse?> GetByNumberAsync(string purchaseOrderNumber)
    {
        var po = await _warehouseScope.PurchaseOrders()
            .AsNoTracking()
            .Include(p => p.Supplier)
            .Include(p => p.Warehouse)
            .Include(p => p.PurchaseOrderLines)
                .ThenInclude(pol => pol.Product)
            .FirstOrDefaultAsync(p => p.PurchaseOrderNumber == purchaseOrderNumber);

        return po is null ? null : MapToResponse(po);
    }

    public async Task<PurchaseOrderOperationResult<PurchaseOrderResponse>> CreateAsync(CreatePurchaseOrderRequest request)
    {
        if (!await _warehouseScope.CanWriteAsync(request.WarehouseId))
            return new() { Status = PurchaseOrderOperationStatus.UnauthorizedActor };

        if (request.Lines == null || request.Lines.Count == 0)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.EmptyLines,
                Message = "Purchase order must contain at least one line item."
            };
        }

        var supplier = await _context.Suppliers.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.SupplierId);
        if (supplier == null)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.SupplierNotFound,
                Message = "Supplier was not found."
            };
        }

        if (!supplier.IsActive)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.SupplierInactive,
                Message = "Cannot create a purchase order for an inactive supplier."
            };
        }

        var warehouse = await _context.Warehouses.AsNoTracking().FirstOrDefaultAsync(w => w.Id == request.WarehouseId);
        if (warehouse == null)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.WarehouseNotFound,
                Message = "Destination warehouse was not found."
            };
        }

        if (!warehouse.IsActive)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.WarehouseInactive,
                Message = "Cannot create a purchase order for an inactive warehouse."
            };
        }

        DateTime orderDate = request.OrderDate ?? DateTime.UtcNow;
        DateTime? expectedDeliveryDate = null;
        if (request.ExpectedDeliveryDate.HasValue)
        {
            if (request.ExpectedDeliveryDate.Value.Date < orderDate.Date)
            {
                return new PurchaseOrderOperationResult<PurchaseOrderResponse>
                {
                    Status = PurchaseOrderOperationStatus.InvalidDeliveryDate,
                    Message = "Expected delivery date cannot be earlier than the order date."
                };
            }

            DateTime exp = request.ExpectedDeliveryDate.Value;
            if (exp < orderDate)
            {
                exp = exp.Date.AddDays(1).AddTicks(-1);
            }
            expectedDeliveryDate = exp;
        }

        var productIds = request.Lines.Select(l => l.ProductId).Distinct().ToList();
        if (productIds.Count != request.Lines.Count)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.DuplicateProductInLines,
                Message = "A product cannot appear multiple times in the same purchase order. Please combine quantities."
            };
        }

        var existingProducts = await _context.Products
            .AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id);

        foreach (var lineReq in request.Lines)
        {
            existingProducts.TryGetValue(lineReq.ProductId, out var product);
            var lineValidationError = await ValidateDraftLineAsync(request.SupplierId, request.WarehouseId, lineReq, product);
            if (lineValidationError != null)
                return lineValidationError;
        }

        string orderNumber;
        do
        {
            orderNumber = _numberGenerator.Generate();
        } while (await _context.PurchaseOrders.AnyAsync(po => po.PurchaseOrderNumber == orderNumber));

        string userId = GetCurrentUserId();

        var purchaseOrder = new PurchaseOrder
        {
            Id = Guid.NewGuid(),
            PurchaseOrderNumber = orderNumber,
            SupplierId = request.SupplierId,
            WarehouseId = request.WarehouseId,
            OrderDate = orderDate,
            ExpectedDeliveryDate = expectedDeliveryDate,
            Status = PurchaseOrderStatuses.Draft,
            Notes = request.Notes?.Trim(),
            CreatedByUserId = userId,
            CreatedAt = DateTime.UtcNow
        };

        int lineNumber = 1;
        foreach (var lineReq in request.Lines)
        {
            var product = existingProducts[lineReq.ProductId];
            purchaseOrder.PurchaseOrderLines.Add(new PurchaseOrderLine
            {
                Id = Guid.NewGuid(),
                PurchaseOrderId = purchaseOrder.Id,
                LineNumber = lineNumber++,
                ProductId = lineReq.ProductId,
                QuantityOrdered = lineReq.QuantityOrdered,
                QuantityReceived = 0,
                UnitCost = lineReq.UnitCost,
                ProductNameSnapshot = product.Name,
                ProductSkuSnapshot = product.Sku,
                CreatedAt = DateTime.UtcNow
            });
        }

        _context.PurchaseOrders.Add(purchaseOrder);
        await _context.SaveChangesAsync();

        var createdPo = await LoadByIdAsync(_context.PurchaseOrders, purchaseOrder.Id);

        if (_auditLogService != null && createdPo != null)
        {
            await _auditLogService.LogAsync(
                "CreatePurchaseOrder",
                "PurchaseOrder",
                createdPo.Id.ToString(),
                createdPo.WarehouseId,
                new
                {
                    createdPo.PurchaseOrderNumber,
                    createdPo.WarehouseName,
                    createdPo.SupplierName,
                    createdPo.TotalAmount,
                    TotalLines = createdPo.Lines.Count,
                    Items = createdPo.Lines.Select(l => new
                    {
                        l.ProductName,
                        l.ProductSku,
                        Quantity = l.QuantityOrdered,
                        UnitPrice = l.UnitCost,
                        l.LineTotal
                    }).ToList()
                });
        }

        return new PurchaseOrderOperationResult<PurchaseOrderResponse>
        {
            Status = PurchaseOrderOperationStatus.Success,
            Data = createdPo
        };
    }

    public async Task<PurchaseOrderOperationResult<PurchaseOrderResponse>> UpdateAsync(Guid id, UpdatePurchaseOrderRequest request)
    {
        var po = await _warehouseScope.PurchaseOrders()
            .Include(p => p.PurchaseOrderLines)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (po == null)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.NotFound,
                Message = "Purchase order was not found."
            };
        }

        if (!await _warehouseScope.CanWriteAsync(po.WarehouseId))
            return new() { Status = PurchaseOrderOperationStatus.UnauthorizedActor };

        if (po.Status != PurchaseOrderStatuses.Draft)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.OrderNotEditable,
                Message = $"Purchase order cannot be edited because it is in '{po.Status}' status."
            };
        }

        DateTime currentOrderDate = po.OrderDate;

        if (request.ExpectedDeliveryDate.HasValue)
        {
            if (request.ExpectedDeliveryDate.Value.Date < currentOrderDate.Date)
            {
                return new PurchaseOrderOperationResult<PurchaseOrderResponse>
                {
                    Status = PurchaseOrderOperationStatus.InvalidDeliveryDate,
                    Message = "Expected delivery date cannot be earlier than the order date."
                };
            }

            DateTime exp = request.ExpectedDeliveryDate.Value;
            if (exp < currentOrderDate)
            {
                exp = exp.Date.AddDays(1).AddTicks(-1);
            }
            po.ExpectedDeliveryDate = exp;
        }

        po.Notes = request.Notes?.Trim();
        po.UpdatedAt = DateTime.UtcNow;

        if (request.Lines != null)
        {
            if (request.Lines.Count == 0)
            {
                return new PurchaseOrderOperationResult<PurchaseOrderResponse>
                {
                    Status = PurchaseOrderOperationStatus.EmptyLines,
                    Message = "Purchase order must contain at least one line item."
                };
            }

            var productIds = request.Lines.Select(l => l.ProductId).Distinct().ToList();
            if (productIds.Count != request.Lines.Count)
            {
                return new PurchaseOrderOperationResult<PurchaseOrderResponse>
                {
                    Status = PurchaseOrderOperationStatus.DuplicateProductInLines,
                    Message = "A product cannot appear multiple times in the same purchase order. Please combine quantities."
                };
            }

            var existingProducts = await _context.Products
                .AsNoTracking()
                .Where(p => productIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);

            foreach (var lineReq in request.Lines)
            {
                existingProducts.TryGetValue(lineReq.ProductId, out var product);
                var lineValidationError = await ValidateDraftLineAsync(po.SupplierId, po.WarehouseId, lineReq, product);
                if (lineValidationError != null)
                    return lineValidationError;
            }

            _context.PurchaseOrderLines.RemoveRange(po.PurchaseOrderLines);

            int lineNumber = 1;
            foreach (var lineReq in request.Lines)
            {
                var product = existingProducts[lineReq.ProductId];
                po.PurchaseOrderLines.Add(new PurchaseOrderLine
                {
                    Id = Guid.NewGuid(),
                    PurchaseOrderId = po.Id,
                    LineNumber = lineNumber++,
                    ProductId = lineReq.ProductId,
                    QuantityOrdered = lineReq.QuantityOrdered,
                    QuantityReceived = 0,
                    UnitCost = lineReq.UnitCost,
                    ProductNameSnapshot = product.Name,
                    ProductSkuSnapshot = product.Sku,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }

        await _context.SaveChangesAsync();

        var updatedPo = await LoadByIdAsync(_context.PurchaseOrders, po.Id);

        if (_auditLogService != null && updatedPo != null)
        {
            await _auditLogService.LogAsync(
                "UpdatePurchaseOrder",
                "PurchaseOrder",
                updatedPo.Id.ToString(),
                updatedPo.WarehouseId,
                new { updatedPo.PurchaseOrderNumber, Status = updatedPo.Status, LinesCount = request.Lines?.Count ?? 0 });
        }

        return new PurchaseOrderOperationResult<PurchaseOrderResponse>
        {
            Status = PurchaseOrderOperationStatus.Success,
            Data = updatedPo
        };
    }

    public async Task<PurchaseOrderOperationResult<PurchaseOrderResponse>> SubmitAsync(Guid id)
    {
        var po = await _warehouseScope.PurchaseOrders()
            .Include(p => p.PurchaseOrderLines)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (po == null)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.NotFound,
                Message = "Purchase order was not found."
            };
        }

        if (!await _warehouseScope.CanWriteAsync(po.WarehouseId))
            return new() { Status = PurchaseOrderOperationStatus.UnauthorizedActor };

        if (po.Status != PurchaseOrderStatuses.Draft)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.InvalidStatusTransition,
                Message = $"Only 'Draft' purchase orders can be submitted to 'Ordered'. Current status: '{po.Status}'."
            };
        }

        if (po.PurchaseOrderLines.Count == 0)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.EmptyLines,
                Message = "Cannot submit a purchase order with zero line items."
            };
        }

        var supplier = await _context.Suppliers.AsNoTracking().FirstOrDefaultAsync(s => s.Id == po.SupplierId);
        if (supplier == null || !supplier.IsActive)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = supplier == null ? PurchaseOrderOperationStatus.SupplierNotFound : PurchaseOrderOperationStatus.SupplierInactive,
                Message = supplier == null ? "Supplier was not found." : $"Supplier '{supplier.Name}' is inactive and cannot receive orders."
            };
        }

        var warehouse = await _context.Warehouses.AsNoTracking().FirstOrDefaultAsync(w => w.Id == po.WarehouseId);
        if (warehouse == null || !warehouse.IsActive)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = warehouse == null ? PurchaseOrderOperationStatus.WarehouseNotFound : PurchaseOrderOperationStatus.WarehouseInactive,
                Message = warehouse == null ? "Warehouse was not found." : $"Warehouse '{warehouse.Name}' is inactive and cannot receive orders."
            };
        }

        var lineProductIds = po.PurchaseOrderLines.Select(l => l.ProductId).Distinct().ToList();
        var lineProducts = await _context.Products.AsNoTracking()
            .Where(p => lineProductIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id);

        foreach (var line in po.PurchaseOrderLines)
        {
            lineProducts.TryGetValue(line.ProductId, out var product);
            var validationError = await ValidateDraftLineAsync(
                po.SupplierId,
                po.WarehouseId,
                new CreatePurchaseOrderLineRequest
                {
                    ProductId = line.ProductId,
                    QuantityOrdered = line.QuantityOrdered,
                    UnitCost = line.UnitCost
                },
                product);
            if (validationError != null)
                return validationError;
        }

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            po.Status = PurchaseOrderStatuses.Ordered;
            po.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.ConcurrencyConflict,
                Message = $"Failed to submit purchase order: {ex.Message}"
            };
        }

        var updatedPo = await LoadByIdAsync(_context.PurchaseOrders, po.Id);

        if (_auditLogService != null && updatedPo != null)
        {
            await _auditLogService.LogAsync(
                "SubmitPurchaseOrder",
                "PurchaseOrder",
                updatedPo.Id.ToString(),
                updatedPo.WarehouseId,
                new { updatedPo.PurchaseOrderNumber, Status = updatedPo.Status });
        }

        return new PurchaseOrderOperationResult<PurchaseOrderResponse>
        {
            Status = PurchaseOrderOperationStatus.Success,
            Data = updatedPo
        };
    }

    public async Task<PurchaseOrderOperationResult<PurchaseOrderResponse>> ReceiveGoodsAsync(Guid id, ReceivePurchaseOrderRequest request)
    {
        var po = await _warehouseScope.PurchaseOrders()
            .Include(p => p.PurchaseOrderLines)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (po == null)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.NotFound,
                Message = "Purchase order was not found."
            };
        }

        if (!await _warehouseScope.CanWriteAsync(po.WarehouseId))
            return new() { Status = PurchaseOrderOperationStatus.UnauthorizedActor };

        if (request.Items == null || request.Items.Count == 0)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.InvalidLineQuantity,
                Message = "At least one item receipt must be specified."
            };
        }

        if (po.Status == PurchaseOrderStatuses.Draft)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.CannotReceiveDraftOrder,
                Message = "Cannot receive goods for a 'Draft' order. Please submit the purchase order first."
            };
        }

        if (po.Status == PurchaseOrderStatuses.Received)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.OrderAlreadyReceived,
                Message = "This purchase order has already been fully received."
            };
        }

        if (po.Status == PurchaseOrderStatuses.Cancelled)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.OrderAlreadyCancelled,
                Message = "Cannot receive goods for a cancelled purchase order."
            };
        }

        foreach (var item in request.Items)
        {
            if (item.QuantityToReceive <= 0)
            {
                return new PurchaseOrderOperationResult<PurchaseOrderResponse>
                {
                    Status = PurchaseOrderOperationStatus.InvalidLineQuantity,
                    Message = "Quantity to receive must be greater than 0."
                };
            }
        }

        string userId = GetCurrentUserId();

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            if (_context.Database.IsRelational())
            {
                await AcquirePurchaseOrderLockAsync(po.Id);
                foreach (var trackedLine in po.PurchaseOrderLines)
                {
                    await _context.Entry(trackedLine).ReloadAsync();
                }
            }

            var linesById = po.PurchaseOrderLines.ToDictionary(l => l.Id);

            foreach (var item in request.Items)
            {
                if (!linesById.TryGetValue(item.PurchaseOrderLineId, out _))
                {
                    await transaction.RollbackAsync();
                    return new PurchaseOrderOperationResult<PurchaseOrderResponse>
                    {
                        Status = PurchaseOrderOperationStatus.NotFound,
                        Message = $"Purchase order line with ID '{item.PurchaseOrderLineId}' was not found in this order."
                    };
                }
            }

            foreach (var lineGroup in request.Items.GroupBy(i => i.PurchaseOrderLineId))
            {
                var line = linesById[lineGroup.Key];
                decimal totalToReceive = lineGroup.Sum(i => i.QuantityToReceive);
                decimal remainingAllowed = line.QuantityOrdered - line.QuantityReceived;
                if (totalToReceive > remainingAllowed)
                {
                    await transaction.RollbackAsync();
                    return new PurchaseOrderOperationResult<PurchaseOrderResponse>
                    {
                        Status = PurchaseOrderOperationStatus.OverReceiptNotAllowed,
                        Message = $"Cannot receive {totalToReceive} units for line {line.LineNumber}. Only {remainingAllowed} units remain unreceived."
                    };
                }
            }

            string? docRef = string.IsNullOrWhiteSpace(request.ReceiptReferenceId)
                ? null
                : request.ReceiptReferenceId.Trim();

            if (!string.IsNullOrWhiteSpace(docRef))
            {
                bool alreadyProcessed = await _context.GoodsReceipts.AnyAsync(gr =>
                    gr.PurchaseOrderId == po.Id &&
                    gr.ReceiptReferenceNumber == docRef);
                if (alreadyProcessed)
                {
                    await transaction.RollbackAsync();
                    return new PurchaseOrderOperationResult<PurchaseOrderResponse>
                    {
                        Status = PurchaseOrderOperationStatus.InvalidStatusTransition,
                        Message = $"Receipt with reference '{request.ReceiptReferenceId}' has already been processed for this purchase order."
                    };
                }
            }

            var goodsReceipt = new GoodsReceipt
            {
                Id = Guid.NewGuid(),
                ReceiptNumber = _numberGenerator.GenerateReceiptNumber(),
                PurchaseOrderId = po.Id,
                WarehouseId = po.WarehouseId,
                ReceiptReferenceNumber = docRef,
                ReceivedByUserId = userId,
                ReceivedAt = DateTime.UtcNow
            };
            _context.GoodsReceipts.Add(goodsReceipt);

            foreach (var item in request.Items)
            {
                var line = linesById[item.PurchaseOrderLineId];
                line.QuantityReceived += item.QuantityToReceive;

                var stockMovement = new StockMovement
                {
                    Id = Guid.NewGuid(),
                    ProductId = line.ProductId,
                    WarehouseId = po.WarehouseId,
                    Quantity = item.QuantityToReceive,
                    UnitCost = line.UnitCost,
                    Type = StockMovementType.Purchase,
                    ReferenceType = "GoodsReceipt",
                    ReferenceId = goodsReceipt.ReceiptNumber,
                    CreatedByUserId = userId,
                    CreatedAt = DateTime.UtcNow
                };

                _context.StockMovements.Add(stockMovement);

                _context.GoodsReceiptLines.Add(new GoodsReceiptLine
                {
                    Id = Guid.NewGuid(),
                    GoodsReceiptId = goodsReceipt.Id,
                    PurchaseOrderLineId = line.Id,
                    ProductId = line.ProductId,
                    QuantityReceived = item.QuantityToReceive,
                    UnitCost = line.UnitCost,
                    StockMovementId = stockMovement.Id,
                    Notes = string.IsNullOrWhiteSpace(item.Notes) ? null : item.Notes.Trim(),
                    CreatedAt = DateTime.UtcNow
                });
            }

            bool allLinesFullyReceived = po.PurchaseOrderLines.All(l => l.QuantityReceived >= l.QuantityOrdered);
            po.Status = allLinesFullyReceived
                ? PurchaseOrderStatuses.Received
                : PurchaseOrderStatuses.PartiallyReceived;

            po.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.InvalidStatusTransition,
                Message = $"Failed to record receipt and stock movement: {ex.Message}"
            };
        }

        var updatedPo = await LoadByIdAsync(_context.PurchaseOrders, po.Id);

        if (_auditLogService != null && updatedPo != null)
        {
            await _auditLogService.LogAsync(
                "ReceivePurchaseOrder",
                "PurchaseOrder",
                updatedPo.Id.ToString(),
                updatedPo.WarehouseId,
                new { updatedPo.PurchaseOrderNumber, Status = updatedPo.Status, ItemsReceived = request.Items?.Count });
        }

        return new PurchaseOrderOperationResult<PurchaseOrderResponse>
        {
            Status = PurchaseOrderOperationStatus.Success,
            Data = updatedPo
        };
    }

    public async Task<PurchaseOrderOperationResult<PurchaseOrderResponse>> CancelAsync(Guid id, string? reason = null)
    {
        var po = await _warehouseScope.PurchaseOrders()
            .Include(p => p.PurchaseOrderLines)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (po == null)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.NotFound,
                Message = "Purchase order was not found."
            };
        }

        if (!await _warehouseScope.CanWriteAsync(po.WarehouseId))
            return new() { Status = PurchaseOrderOperationStatus.UnauthorizedActor };

        if (po.Status == PurchaseOrderStatuses.Cancelled)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.OrderAlreadyCancelled,
                Message = "Purchase order is already cancelled."
            };
        }

        if (po.Status == PurchaseOrderStatuses.Received || po.Status == PurchaseOrderStatuses.PartiallyReceived)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.InvalidStatusTransition,
                Message = $"Cannot cancel a purchase order with status '{po.Status}' because stock has already been received."
            };
        }

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            po.Status = PurchaseOrderStatuses.Cancelled;
            po.UpdatedAt = DateTime.UtcNow;

            if (!string.IsNullOrWhiteSpace(reason))
            {
                po.Notes = string.IsNullOrWhiteSpace(po.Notes)
                    ? $"[Cancelled: {reason.Trim()}]"
                    : $"{po.Notes} | [Cancelled: {reason.Trim()}]";
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.ConcurrencyConflict,
                Message = $"Failed to cancel purchase order: {ex.Message}"
            };
        }

        var updatedPo = await LoadByIdAsync(_context.PurchaseOrders, po.Id);

        if (_auditLogService != null && updatedPo != null)
        {
            await _auditLogService.LogAsync(
                "CancelPurchaseOrder",
                "PurchaseOrder",
                updatedPo.Id.ToString(),
                updatedPo.WarehouseId,
                new { updatedPo.PurchaseOrderNumber, Reason = reason, Status = updatedPo.Status });
        }

        return new PurchaseOrderOperationResult<PurchaseOrderResponse>
        {
            Status = PurchaseOrderOperationStatus.Success,
            Data = updatedPo
        };
    }

    public async Task<PurchaseOrderOperationResult<bool>> DeleteAsync(Guid id)
    {
        var po = await _warehouseScope.PurchaseOrders()
            .Include(p => p.PurchaseOrderLines)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (po == null)
        {
            return new PurchaseOrderOperationResult<bool>
            {
                Status = PurchaseOrderOperationStatus.NotFound,
                Data = false,
                Message = "Purchase order was not found."
            };
        }

        if (!await _warehouseScope.CanWriteAsync(po.WarehouseId))
            return new() { Status = PurchaseOrderOperationStatus.UnauthorizedActor };

        if (po.Status != PurchaseOrderStatuses.Draft)
        {
            return new PurchaseOrderOperationResult<bool>
            {
                Status = PurchaseOrderOperationStatus.OrderNotEditable,
                Data = false,
                Message = $"Only 'Draft' purchase orders can be deleted. Current status: '{po.Status}'."
            };
        }

        _context.PurchaseOrderLines.RemoveRange(po.PurchaseOrderLines);
        _context.PurchaseOrders.Remove(po);

        await _context.SaveChangesAsync();

        return new PurchaseOrderOperationResult<bool>
        {
            Status = PurchaseOrderOperationStatus.Success,
            Data = true
        };
    }

    private static PurchaseOrderResponse MapToResponse(PurchaseOrder po)
    {
        return new PurchaseOrderResponse
        {
            Id = po.Id,
            PurchaseOrderNumber = po.PurchaseOrderNumber,
            SupplierId = po.SupplierId,
            SupplierName = po.Supplier?.Name ?? string.Empty,
            WarehouseId = po.WarehouseId,
            WarehouseName = po.Warehouse?.Name ?? string.Empty,
            WarehouseCode = po.Warehouse?.Code ?? string.Empty,
            OrderDate = po.OrderDate,
            ExpectedDeliveryDate = po.ExpectedDeliveryDate,
            Status = po.Status,
            Notes = po.Notes,
            CreatedByUserId = po.CreatedByUserId,
            CreatedAt = po.CreatedAt,
            UpdatedAt = po.UpdatedAt,
            Lines = po.PurchaseOrderLines
                .OrderBy(l => l.LineNumber)
                .Select(l => new PurchaseOrderLineResponse
                {
                    Id = l.Id,
                    PurchaseOrderId = l.PurchaseOrderId,
                    LineNumber = l.LineNumber,
                    ProductId = l.ProductId,
                    ProductName = !string.IsNullOrWhiteSpace(l.ProductNameSnapshot) ? l.ProductNameSnapshot : (l.Product?.Name ?? string.Empty),
                    ProductSku = !string.IsNullOrWhiteSpace(l.ProductSkuSnapshot) ? l.ProductSkuSnapshot : (l.Product?.Sku ?? string.Empty),
                    QuantityOrdered = l.QuantityOrdered,
                    QuantityReceived = l.QuantityReceived,
                    UnitCost = l.UnitCost,
                    CreatedAt = l.CreatedAt
                })
                .ToList()
        };
    }

    private async Task<PurchaseOrderOperationResult<PurchaseOrderResponse>?> ValidateDraftLineAsync(
        Guid supplierId,
        Guid warehouseId,
        CreatePurchaseOrderLineRequest lineReq,
        Product? product)
    {
        if (product == null)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.ProductNotFound,
                Message = $"Product with ID '{lineReq.ProductId}' was not found."
            };
        }

        if (!product.IsActive)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.ProductInactive,
                Message = $"Product '{product.Name}' is inactive and cannot be ordered."
            };
        }

        var (isEligible, reason) = await _capabilityService.ValidateProductEligibilityAsync(supplierId, lineReq.ProductId);
        if (!isEligible)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.ProductNotOfferedBySupplier,
                Message = reason ?? $"Product '{product.Name}' violates supplier capability rules."
            };
        }

        var (isWhEligible, whReason) = await _warehouseRestrictionService.ValidateCategoryEligibilityAsync(warehouseId, product.CategoryId);
        if (!isWhEligible)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.CategoryNotAllowedInWarehouse,
                Message = whReason ?? $"Destination warehouse is not authorized to accept products in category '{product.CategoryId}'."
            };
        }

        if (lineReq.QuantityOrdered <= 0)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.InvalidLineQuantity,
                Message = $"Quantity ordered for product '{product.Name}' must be greater than 0."
            };
        }

        if (lineReq.UnitCost < 0)
        {
            return new PurchaseOrderOperationResult<PurchaseOrderResponse>
            {
                Status = PurchaseOrderOperationStatus.InvalidLineCost,
                Message = $"Unit cost for product '{product.Name}' cannot be negative."
            };
        }

        return null;
    }

    public async Task<IReadOnlyCollection<GoodsReceiptResponse>?> GetReceiptsAsync(Guid purchaseOrderId)
    {
        var po = await _warehouseScope.PurchaseOrders()
            .AsNoTracking()
            .Select(p => new { p.Id, p.WarehouseId, p.PurchaseOrderNumber, WarehouseName = p.Warehouse.Name })
            .FirstOrDefaultAsync(p => p.Id == purchaseOrderId);

        if (po == null || !await _warehouseScope.CanReadAsync(po.WarehouseId))
            return null;

        var receipts = await _context.GoodsReceipts
            .AsNoTracking()
            .Where(gr => gr.PurchaseOrderId == purchaseOrderId)
            .Include(gr => gr.GoodsReceiptLines)
                .ThenInclude(l => l.PurchaseOrderLine)
            .Include(gr => gr.GoodsReceiptLines)
                .ThenInclude(l => l.Product)
            .OrderByDescending(gr => gr.ReceivedAt)
            .ToListAsync();

        return receipts.Select(gr => new GoodsReceiptResponse
        {
            Id = gr.Id,
            ReceiptNumber = gr.ReceiptNumber,
            PurchaseOrderId = gr.PurchaseOrderId,
            PurchaseOrderNumber = po.PurchaseOrderNumber,
            WarehouseId = gr.WarehouseId,
            WarehouseName = po.WarehouseName,
            ReceiptReferenceNumber = gr.ReceiptReferenceNumber,
            Notes = gr.Notes,
            ReceivedByUserId = gr.ReceivedByUserId,
            ReceivedAt = gr.ReceivedAt,
            Lines = gr.GoodsReceiptLines
                .OrderBy(l => l.PurchaseOrderLine.LineNumber)
                .Select(l => new GoodsReceiptLineResponse
                {
                    Id = l.Id,
                    PurchaseOrderLineId = l.PurchaseOrderLineId,
                    LineNumber = l.PurchaseOrderLine.LineNumber,
                    ProductId = l.ProductId,
                    ProductName = !string.IsNullOrWhiteSpace(l.PurchaseOrderLine.ProductNameSnapshot)
                        ? l.PurchaseOrderLine.ProductNameSnapshot
                        : (l.Product?.Name ?? string.Empty),
                    ProductSku = !string.IsNullOrWhiteSpace(l.PurchaseOrderLine.ProductSkuSnapshot)
                        ? l.PurchaseOrderLine.ProductSkuSnapshot
                        : (l.Product?.Sku ?? string.Empty),
                    QuantityReceived = l.QuantityReceived,
                    UnitCost = l.UnitCost,
                    StockMovementId = l.StockMovementId,
                    Notes = l.Notes
                })
                .ToList()
        }).ToList();
    }

    private async Task AcquirePurchaseOrderLockAsync(Guid purchaseOrderId, int timeoutSeconds = 15)
    {
        if (!_context.Database.IsRelational())
            return;

        string resourceKey = $"PurchaseOrder_{purchaseOrderId:N}";
        var resourceParam = new Microsoft.Data.SqlClient.SqlParameter("@Resource", resourceKey);
        var timeoutParam = new Microsoft.Data.SqlClient.SqlParameter("@Timeout", timeoutSeconds * 1000);
        var resultParam = new Microsoft.Data.SqlClient.SqlParameter
        {
            ParameterName = "@Result",
            SqlDbType = System.Data.SqlDbType.Int,
            Direction = System.Data.ParameterDirection.Output
        };

        await _context.Database.ExecuteSqlRawAsync(
            "EXEC @Result = sp_getapplock @Resource = @Resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = @Timeout",
            resourceParam, timeoutParam, resultParam);

        int returnCode = (int)(resultParam.Value ?? -99);
        if (returnCode < 0)
        {
            throw new InvalidOperationException($"Could not acquire purchase order lock (code {returnCode}).");
        }
    }
}
