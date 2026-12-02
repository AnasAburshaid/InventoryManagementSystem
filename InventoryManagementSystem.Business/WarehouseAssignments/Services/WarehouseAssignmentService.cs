using InventoryManagementSystem.Business.Authentication;
using InventoryManagementSystem.Business.DTOs.WarehouseAssignment;
using InventoryManagementSystem.Business.WarehouseAssignments.DTOs;
using InventoryManagementSystem.DataAccess.Entities;
using InventoryManagementSystem.DataAccess.Identity;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace InventoryManagementSystem.Business.WarehouseAssignments.Services;

public class WarehouseAssignmentService : IWarehouseAssignmentService
{
    private readonly InventoryDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IConfiguration? _configuration;

    public WarehouseAssignmentService(
        InventoryDbContext context,
        UserManager<ApplicationUser> userManager,
        IConfiguration? configuration = null)
    {
        _context = context;
        _userManager = userManager;
        _configuration = configuration;
    }

    public async Task<WarehouseAssignmentOperationResult<WarehouseAssignmentResponse>> CreateAsync(CreateWarehouseAssignmentRequest request)
    {
        if (!Enum.IsDefined(request.Role))
        {
            return new WarehouseAssignmentOperationResult<WarehouseAssignmentResponse>
            {
                Status = WarehouseAssignmentOperationStatus.InvalidRole
            };
        }

        var targetStatus = await GetTargetStatusAsync(request.UserId, request.WarehouseId);
        if (targetStatus != WarehouseAssignmentOperationStatus.Success)
        {
            return new WarehouseAssignmentOperationResult<WarehouseAssignmentResponse>
            {
                Status = targetStatus
            };
        }

        bool isDuplicate = await _context.WarehouseAssignments
            .AnyAsync(wa => wa.UserId == request.UserId && wa.WarehouseId == request.WarehouseId);

        if (isDuplicate)
        {
            return new WarehouseAssignmentOperationResult<WarehouseAssignmentResponse>
            {
                Status = WarehouseAssignmentOperationStatus.DuplicateAssignment
            };
        }

        var assignment = new WarehouseAssignment
        {
            UserId = request.UserId,
            WarehouseId = request.WarehouseId,
            Role = request.Role,
            IsActive = true
        };

        _context.WarehouseAssignments.Add(assignment);
        await _context.SaveChangesAsync();

        var response = new WarehouseAssignmentResponse
        {
            Id = assignment.Id,
            UserId = assignment.UserId,
            WarehouseId = assignment.WarehouseId,
            Role = assignment.Role,
            AssignedAt = assignment.AssignedAt,
            IsActive = assignment.IsActive
        };

        return new WarehouseAssignmentOperationResult<WarehouseAssignmentResponse>
        {
            Status = WarehouseAssignmentOperationStatus.Success,
            Data = response
        };


    }
    public async Task<IReadOnlyCollection<WarehouseAssignmentResponse>> GetAllAsync()
    {
        return await _context.WarehouseAssignments
            .AsNoTracking()
            .OrderByDescending(wa => wa.AssignedAt)
           .Select(wa => new WarehouseAssignmentResponse
           {
               Id = wa.Id,
               UserId = wa.UserId,
               WarehouseId = wa.WarehouseId,
               Role = wa.Role, 
               AssignedAt = wa.AssignedAt,
               IsActive = wa.IsActive
           })
            .ToListAsync();
    }

    public async Task<WarehouseAssignmentResponse?> GetByIdAsync(Guid id)
    {
        return await _context.WarehouseAssignments
            .AsNoTracking()
            .Where(wa => wa.Id == id)
           .Select(wa => new WarehouseAssignmentResponse
           {
               Id = wa.Id,
               UserId = wa.UserId,
               WarehouseId = wa.WarehouseId,
               Role = wa.Role,
               AssignedAt = wa.AssignedAt,
               IsActive = wa.IsActive
           })
            .FirstOrDefaultAsync();
    }

    public async Task<IReadOnlyCollection<WarehouseAssignmentResponse>> GetByUserIdAsync(string userId)
    {
        return await _context.WarehouseAssignments
            .AsNoTracking()
            .Where(wa => wa.UserId == userId)
            .OrderByDescending(wa => wa.AssignedAt)
            .Select(wa => new WarehouseAssignmentResponse
            {
                Id = wa.Id,
                UserId = wa.UserId,
                WarehouseId = wa.WarehouseId,
                Role = wa.Role,
                AssignedAt = wa.AssignedAt,
                IsActive = wa.IsActive
            })
            .ToListAsync();
    }
    public async Task<IReadOnlyCollection<WarehouseAssignmentResponse>> GetByWarehouseIdAsync(Guid warehouseId)
    {
        return await _context.WarehouseAssignments
            .AsNoTracking()
            .Where(wa => wa.WarehouseId == warehouseId)
            .OrderByDescending(wa => wa.AssignedAt)
            .Select(wa => new WarehouseAssignmentResponse
            {
                Id = wa.Id,
                UserId = wa.UserId,
                WarehouseId = wa.WarehouseId,
                Role = wa.Role,
                AssignedAt = wa.AssignedAt,
                IsActive = wa.IsActive
            })
            .ToListAsync();
    }

    public async Task<WarehouseAssignmentOperationResult<WarehouseAssignmentResponse>> ChangeStatusAsync(Guid id, ChangeWarehouseAssignmentStatusRequest request)
    {
        WarehouseAssignment? assignment = await _context.WarehouseAssignments.FindAsync(id);

        if (assignment is null)
        {
            return new WarehouseAssignmentOperationResult<WarehouseAssignmentResponse>
            {
                Status = WarehouseAssignmentOperationStatus.NotFound
            };
        }

        var assignedUser = await _userManager.FindByIdAsync(assignment.UserId);
        if (DemoAccountProtection.IsProtectedDemoEmail(assignedUser?.Email, _configuration))
        {
            return new WarehouseAssignmentOperationResult<WarehouseAssignmentResponse>
            {
                Status = WarehouseAssignmentOperationStatus.ProtectedDemoAccount
            };
        }

        if (request.IsActive)
        {
            if (!Enum.IsDefined(assignment.Role))
            {
                return new WarehouseAssignmentOperationResult<WarehouseAssignmentResponse>
                {
                    Status = WarehouseAssignmentOperationStatus.InvalidRole
                };
            }

            var targetStatus = await GetTargetStatusAsync(assignment.UserId, assignment.WarehouseId);
            if (targetStatus != WarehouseAssignmentOperationStatus.Success)
            {
                return new WarehouseAssignmentOperationResult<WarehouseAssignmentResponse>
                {
                    Status = targetStatus
                };
            }
        }

        assignment.IsActive = request.IsActive;

        await _context.SaveChangesAsync();

        WarehouseAssignmentResponse? response = await GetByIdAsync(assignment.Id);

        return new WarehouseAssignmentOperationResult<WarehouseAssignmentResponse>
        {
            Status = WarehouseAssignmentOperationStatus.Success,
            Data = response
        };
    }
    public async Task<WarehouseAssignmentOperationResult<WarehouseAssignmentResponse>> ChangeRoleAsync(Guid id, ChangeWarehouseAssignmentRoleRequest request)
    {
        if (request.Role is not { } role || !Enum.IsDefined(role))
        {
            return new WarehouseAssignmentOperationResult<WarehouseAssignmentResponse>
            {
                Status = WarehouseAssignmentOperationStatus.InvalidRole
            };
        }

        WarehouseAssignment? assignment = await _context.WarehouseAssignments.FindAsync(id);

        if (assignment is null)
        {
            return new WarehouseAssignmentOperationResult<WarehouseAssignmentResponse>
            {
                Status = WarehouseAssignmentOperationStatus.NotFound
            };
        }

        var assignedUser = await _userManager.FindByIdAsync(assignment.UserId);
        if (DemoAccountProtection.IsProtectedDemoEmail(assignedUser?.Email, _configuration))
        {
            return new WarehouseAssignmentOperationResult<WarehouseAssignmentResponse>
            {
                Status = WarehouseAssignmentOperationStatus.ProtectedDemoAccount
            };
        }

        assignment.Role = role;

        await _context.SaveChangesAsync();

        WarehouseAssignmentResponse? response = await GetByIdAsync(assignment.Id);

        return new WarehouseAssignmentOperationResult<WarehouseAssignmentResponse>
        {
            Status = WarehouseAssignmentOperationStatus.Success,
            Data = response
        };
    }

    private async Task<WarehouseAssignmentOperationStatus> GetTargetStatusAsync(string userId, Guid warehouseId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null || !user.IsActive)
            return WarehouseAssignmentOperationStatus.UserNotFound;

        if (DemoAccountProtection.IsProtectedDemoEmail(user.Email, _configuration))
            return WarehouseAssignmentOperationStatus.ProtectedDemoAccount;

        bool warehouseIsActive = await _context.Warehouses
            .AnyAsync(warehouse => warehouse.Id == warehouseId && warehouse.IsActive);

        return warehouseIsActive
            ? WarehouseAssignmentOperationStatus.Success
            : WarehouseAssignmentOperationStatus.WarehouseNotFound;
    }
}
