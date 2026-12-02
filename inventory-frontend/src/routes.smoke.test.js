import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { createWarehousePermissions, navigationShortcuts } from './context/warehousePermissions.js';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const appSource = fs.readFileSync(path.join(__dirname, 'App.jsx'), 'utf8');

const declaredPaths = [...appSource.matchAll(/path="([^"]+)"/g)].map(match => match[1]);

test('App.jsx declares all expected public, protected, and fallback frontend routes', () => {
    const expectedRoutes = [
        '/login',
        '/profile',
        '/',
        '/warehouses',
        '/warehouses/:id',
        '/products',
        '/stock-movements',
        '/suppliers',
        '/suppliers/:id',
        '/customers',
        '/supplier-products',
        '/purchase-orders',
        '/sales-orders',
        '/stock-counts',
        '/replenishment',
        '/audit-logs',
        '/assistant',
        '/forecasting',
        '/users',
        '*'
    ];

    assert.deepEqual(declaredPaths, expectedRoutes);

    // Every shortcut target must correspond to a declared frontend route
    for (const target of Object.values(navigationShortcuts)) {
        assert.equal(declaredPaths.includes(target), true, `Missing route for shortcut target: ${target}`);
    }
});

test('frontend route permissions enforce role and warehouse boundaries across routes', () => {
    const admin = createWarehousePermissions({ hasGlobalAccess: true, warehouseAssignments: [] });
    const supervisor = createWarehousePermissions({
        hasGlobalAccess: false,
        warehouseAssignments: [{ warehouseId: 'wh-amman', role: 'Supervisor', isActive: true, isWarehouseActive: true }]
    });
    const employee = createWarehousePermissions({
        hasGlobalAccess: false,
        warehouseAssignments: [{ warehouseId: 'wh-amman', role: 'Employee', isActive: true, isWarehouseActive: true }]
    });
    const unassigned = createWarehousePermissions({ hasGlobalAccess: false, warehouseAssignments: [] });
    const signedOut = createWarehousePermissions(null);

    // Signed-out users cannot visit protected routes
    assert.equal(signedOut.canVisit('/'), false);
    assert.equal(signedOut.canVisit('/products'), false);

    // Unassigned authenticated users can visit non-warehouse pages, but not warehouse-scoped pages
    assert.equal(unassigned.canVisit('/'), true);
    assert.equal(unassigned.canVisit('/products'), true);
    assert.equal(unassigned.canVisit('/profile'), true);
    assert.equal(unassigned.canVisit('/warehouses'), false);
    assert.equal(unassigned.canVisit('/purchase-orders'), false);
    assert.equal(unassigned.canVisit('/forecasting'), false);

    // Employee can visit Employee-tier warehouse routes and assigned warehouse detail, but not Supervisor routes
    assert.equal(employee.canVisit('/warehouses'), true);
    assert.equal(employee.canVisit('/warehouses/wh-amman'), true);
    assert.equal(employee.canVisit('/warehouses/wh-other'), false);
    assert.equal(employee.canVisit('/stock-counts'), true);
    assert.equal(employee.canVisit('/replenishment'), true);
    assert.equal(employee.canVisit('/purchase-orders'), true);
    assert.equal(employee.canVisit('/sales-orders'), true);
    assert.equal(employee.canVisit('/forecasting'), true);
    assert.equal(employee.canVisit('/stock-movements'), false);
    assert.equal(employee.canVisit('/audit-logs'), false);

    // Supervisor can visit Supervisor-tier routes on assigned warehouse
    assert.equal(supervisor.canVisit('/stock-movements'), true);
    assert.equal(supervisor.canVisit('/audit-logs'), true);
    assert.equal(supervisor.canVisit('/warehouses/wh-amman'), true);
    assert.equal(supervisor.canVisit('/warehouses/wh-other'), false);

    // Global Admin can visit every route including any warehouse detail route and /users
    for (const route of ['/', '/profile', '/warehouses', '/warehouses/any-id', '/stock-movements', '/audit-logs', '/forecasting', '/users']) {
        assert.equal(admin.canVisit(route), true, `Admin should be able to visit ${route}`);
    }
    assert.equal(employee.canVisit('/users'), false);
    assert.equal(supervisor.canVisit('/users'), false);
});
