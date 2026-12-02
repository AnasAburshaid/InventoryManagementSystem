const roleLevel = { Employee: 1, Supervisor: 2, Manager: 3 };

const warehousePages = {
    warehouses: 'Employee',
    'stock-counts': 'Employee',
    replenishment: 'Employee',
    'purchase-orders': 'Employee',
    'sales-orders': 'Employee',
    forecasting: 'Employee',
    'stock-movements': 'Supervisor',
    'audit-logs': 'Supervisor'
};

export const navigationShortcuts = {
    c: '/stock-counts', r: '/replenishment', f: '/forecasting', a: '/audit-logs',
    w: '/warehouses', p: '/products', m: '/stock-movements', o: '/purchase-orders',
    s: '/sales-orders', d: '/'
};

export function createWarehousePermissions(profile) {
    const isAdmin = profile?.hasGlobalAccess === true;
    const active = (profile?.warehouseAssignments ?? []).filter(row => row.isActive && row.isWarehouseActive);
    const roles = new Map(active.map(row => [row.warehouseId.toLowerCase(), row.role]));
    const meets = (role, minimum) => (roleLevel[role] ?? 0) >= roleLevel[minimum];
    const canWarehouse = (id, minimum = 'Employee') =>
        Boolean(id) && (isAdmin || meets(roles.get(id.toLowerCase()), minimum));
    const hasWarehouseRole = (minimum = 'Employee') =>
        isAdmin || active.some(row => meets(row.role, minimum));
    const filterWarehouses = (warehouses, minimum = 'Employee') =>
        warehouses.filter(warehouse => canWarehouse(warehouse.id, minimum));
    const canVisit = (path) => {
        if (!profile) return false;
        const [section, warehouseId] = path.split(/[?#]/)[0].toLowerCase().split('/').slice(1);
        if (section === 'users') return isAdmin;
        const minimum = warehousePages[section];
        if (section === 'warehouses' && warehouseId) return canWarehouse(warehouseId);
        return !minimum || hasWarehouseRole(minimum);
    };
    const requiredRole = (path) => warehousePages[path.split(/[/?#]/)[1]?.toLowerCase()];

    return { isAdmin, canWarehouse, hasWarehouseRole, filterWarehouses, canVisit, requiredRole };
}
