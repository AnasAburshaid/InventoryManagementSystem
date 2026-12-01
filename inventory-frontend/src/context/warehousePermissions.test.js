import test from 'node:test';
import assert from 'node:assert/strict';
import { createWarehousePermissions } from './warehousePermissions.js';

test('permissions use the selected active assignment and ignore inactive warehouses', () => {
    const permissions = createWarehousePermissions({
        hasGlobalAccess: false,
        warehouseAssignments: [
            { warehouseId: 'amman', role: 'Employee', isActive: true, isWarehouseActive: true },
            { warehouseId: 'zarqa', role: 'Supervisor', isActive: true, isWarehouseActive: true },
            { warehouseId: 'irbid', role: 'Manager', isActive: false, isWarehouseActive: true },
            { warehouseId: 'closed', role: 'Manager', isActive: true, isWarehouseActive: false }
        ]
    });
    assert.equal(permissions.canWarehouse('amman', 'Supervisor'), false);
    assert.equal(permissions.canWarehouse('zarqa', 'Supervisor'), true);
    assert.equal(permissions.canWarehouse('irbid'), false);
    assert.equal(permissions.canWarehouse('closed'), false);
    assert.equal(permissions.canVisit('/stock-movements'), true);
    assert.equal(permissions.canVisit('/warehouses/unassigned'), false);
    assert.equal(permissions.canVisit('/warehouses/AMMAN'), true);
    assert.deepEqual(permissions.filterWarehouses([{ id: 'amman' }, { id: 'zarqa' }], 'Supervisor'), [{ id: 'zarqa' }]);
});

test('employees, unassigned members and global admins see different navigation', () => {
    const employee = createWarehousePermissions({ warehouseAssignments: [
        { warehouseId: '1', role: 'Employee', isActive: true, isWarehouseActive: true }
    ] });
    assert.equal(employee.canVisit('/stock-movements?productId=123'), false);
    assert.equal(employee.canVisit('/audit-logs'), false);
    assert.equal(employee.canVisit('/stock-counts'), true);
    assert.equal(employee.canVisit('/purchase-orders'), true);
    assert.equal(employee.isAdmin, false);
    assert.equal(createWarehousePermissions({}).canVisit('/warehouses'), false);
    assert.equal(createWarehousePermissions({}).canVisit('/products'), true);
    assert.equal(createWarehousePermissions({ hasGlobalAccess: true }).canVisit('/warehouses/123'), true);
    assert.equal(createWarehousePermissions(null).canVisit('/products'), false);
});
