import { useState, useEffect, useMemo } from 'react';
import PermissionLink from '../components/common/PermissionLink';
import { useAuth } from '../context/AuthContext';
import warehouseService from '../services/warehouseService';
import productService from '../services/productService';
import purchaseOrderService from '../services/purchaseOrderService';
import salesOrderService from '../services/salesOrderService';
import replenishmentService from '../services/replenishmentService';
import { formatMoneyK, formatCurrency } from '../utils/formatUtils';
import { formatDateOnly } from '../utils/dateUtils';
import {
    Warehouse,
    Package,
    ArrowLeftRight,
    AlertCircle,
    RefreshCw,
    Truck,
    ChevronRight,
    ClipboardCheck,
    ShoppingBag,
    ShoppingCart,
    ShieldCheck,
    Command,
    AlertTriangle,
    Clock,
    DollarSign,
    Compass
} from 'lucide-react';

export const DashboardPage = () => {
    const { user, permissions } = useAuth();

    const [warehouseRows, setWarehouses] = useState([]);
    const warehouses = permissions.filterWarehouses(warehouseRows);
    const [warehouseChoice, setSelectedWarehouseId] = useState('');
    const selectedWarehouseId = permissions.canWarehouse(warehouseChoice) ? warehouseChoice : (warehouses[0]?.id ?? '');
    const [products, setProducts] = useState([]);
    const [purchaseOrderRows, setPurchaseOrders] = useState([]);
    const purchaseOrders = purchaseOrderRows.filter(order => permissions.canWarehouse(order.warehouseId));
    const [salesOrderRows, setSalesOrders] = useState([]);
    const salesOrders = salesOrderRows.filter(order => permissions.canWarehouse(order.warehouseId));
    const [replenishmentSuggestions, setReplenishmentSuggestions] = useState([]);
    const [loading, setLoading] = useState(true);
    const [loadingReplenishment, setLoadingReplenishment] = useState(false);
    const [error, setError] = useState('');
    const [mobileQueueTab, setMobileQueueTab] = useState('inbound');

    const fetchCoreData = async () => {
        setLoading(true);
        setError('');
        try {
            const [whData, prodData, poData, soData] = await Promise.all([
                warehouseService.getAll().catch(() => []),
                productService.getAll().catch(() => []),
                purchaseOrderService.getAll().catch(() => []),
                salesOrderService.getAll().catch(() => [])
            ]);

            setWarehouses(whData || []);
            setProducts(prodData || []);
            setPurchaseOrders(poData || []);
            setSalesOrders(soData || []);

            if (whData && whData.length > 0 && !selectedWarehouseId) {
                setSelectedWarehouseId(whData[0].id);
            }
        } catch (err) {
            console.error('Error fetching dashboard core data:', err);
            setError('Could not load some dashboard metrics from API. Please verify backend connection.');
        } finally {
            setLoading(false);
        }
    };

    useEffect(() => {
        let active = true;
        (async () => {
            try {
                const [whData, prodData, poData, soData] = await Promise.all([
                    warehouseService.getAll().catch(() => []),
                    productService.getAll().catch(() => []),
                    purchaseOrderService.getAll().catch(() => []),
                    salesOrderService.getAll().catch(() => [])
                ]);
                if (!active) return;
                setWarehouses(whData || []);
                setProducts(prodData || []);
                setPurchaseOrders(poData || []);
                setSalesOrders(soData || []);
                if (whData && whData.length > 0) {
                    setSelectedWarehouseId((prev) => prev || whData[0].id);
                }
            } catch (err) {
                if (!active) return;
                console.error('Error fetching dashboard core data:', err);
                setError('Could not load some dashboard metrics from API. Please verify backend connection.');
            } finally {
                if (active) setLoading(false);
            }
        })();
        return () => {
            active = false;
        };
    }, []);

    useEffect(() => {
        if (!selectedWarehouseId) return undefined;
        let active = true;
        (async () => {
            try {
                const data = await replenishmentService.getSuggestions(selectedWarehouseId, true);
                if (active) setReplenishmentSuggestions(data || []);
            } catch (err) {
                console.error('Failed to load replenishment for warehouse:', err);
                if (active) setReplenishmentSuggestions([]);
            } finally {
                if (active) setLoadingReplenishment(false);
            }
        })();
        return () => {
            active = false;
        };
    }, [selectedWarehouseId]);

    const activeWarehouses = useMemo(() => warehouses.filter((w) => w.isActive), [warehouses]);
    const activeProducts = useMemo(() => products.filter((p) => p.isActive), [products]);

    // Active pending procurement & sales
    const pendingPOs = useMemo(() => {
        return purchaseOrders.filter((po) => po.status === 'Ordered' || po.status === 'PartiallyReceived');
    }, [purchaseOrders]);

    const pendingSOs = useMemo(() => {
        return salesOrders.filter((so) => so.status === 'Confirmed' || so.status === 'PartiallyFulfilled');
    }, [salesOrders]);

    const totalPOSpend = useMemo(() => {
        return purchaseOrders
            .filter((po) => po.status !== 'Cancelled')
            .reduce((sum, po) => sum + (po.totalAmount || 0), 0);
    }, [purchaseOrders]);

    const totalSORep = useMemo(() => {
        return salesOrders
            .filter((so) => so.status !== 'Cancelled')
            .reduce((sum, so) => sum + (so.totalAmount || 0), 0);
    }, [salesOrders]);

    const currentWarehouse = useMemo(() => {
        return warehouses.find((w) => w.id === selectedWarehouseId) || warehouses[0] || null;
    }, [warehouses, selectedWarehouseId]);

    const triggerCommandPalette = () => {
        window.dispatchEvent(new CustomEvent('toggle-command-palette'));
    };

    return (
        <div className="space-y-6 sm:space-y-8 pb-8 sm:pb-10">
            {/* HERO EXECUTIVE WELCOME & COMMAND BAR */}
            <div className="relative overflow-hidden rounded-2xl sm:rounded-3xl bg-gradient-to-r from-slate-900 via-indigo-950 to-slate-900 p-4 sm:p-8 text-white shadow-xl shadow-slate-900/10 border border-slate-800">
                <div className="absolute -right-10 -bottom-10 h-64 w-64 rounded-full bg-blue-500/10 blur-3xl pointer-events-none" />
                <div className="absolute -left-10 -top-10 h-64 w-64 rounded-full bg-indigo-500/10 blur-3xl pointer-events-none" />

                <div className="relative z-10 flex flex-col lg:flex-row lg:items-center lg:justify-between gap-6">
                    <div className="space-y-2">
                        <h1 className="text-2xl sm:text-3xl font-black tracking-tight text-white">
                            Welcome back, {user?.fullName || 'Operator'}
                        </h1>
                        <p className="text-xs sm:text-sm text-slate-300 max-w-2xl leading-relaxed">
                            Complete command & control hub for physical warehouse inventory, replenishment queues, procurement vouchers, and commercial shipments.
                        </p>
                    </div>

                    {/* Facility Switcher & Quick Command Triggers */}
                    <div className="flex flex-col sm:flex-row sm:items-center gap-3 shrink-0">
                        {warehouses.length > 0 && (
                            <div className="flex items-center gap-2 rounded-2xl bg-white/10 px-3 sm:px-3.5 py-2 backdrop-blur-md border border-white/10 min-w-0 flex-1 sm:flex-initial">
                                <Warehouse className="h-4 w-4 text-blue-300 shrink-0" />
                                <div className="text-left min-w-0 flex-1">
                                    <span className="text-[10px] uppercase font-bold text-slate-300 block leading-none">
                                        Active Facility
                                    </span>
                                    <select
                                        value={selectedWarehouseId}
                                        onChange={(e) => {
                                            setLoadingReplenishment(true);
                                            setSelectedWarehouseId(e.target.value);
                                        }}
                                        className="w-full max-w-full min-w-0 bg-transparent text-xs font-bold text-white outline-none cursor-pointer pr-2 pt-0.5 truncate"
                                    >
                                        {warehouses.map((w) => (
                                            <option key={w.id} value={w.id} className="text-slate-900 bg-white">
                                                {w.name} ({w.code})
                                            </option>
                                        ))}
                                    </select>
                                </div>
                            </div>
                        )}

                        <div className="flex items-center gap-2">
                            <button
                                onClick={triggerCommandPalette}
                                className="inline-flex min-h-[44px] flex-1 sm:flex-initial items-center justify-center gap-2 rounded-2xl bg-white/15 hover:bg-white/25 px-4 py-2.5 text-xs font-bold text-white transition backdrop-blur-md border border-white/15 cursor-pointer shadow-sm touch-manipulation active:scale-[0.98]"
                                title="Quick search"
                            >
                                <Command className="h-4 w-4 text-blue-300 shrink-0" />
                                <span>Quick Search</span>
                            </button>

                            <button
                                onClick={fetchCoreData}
                                disabled={loading}
                                aria-label="Reload latest metrics"
                                className="inline-flex min-h-[44px] min-w-[44px] items-center justify-center rounded-2xl bg-white/10 hover:bg-white/20 p-2.5 text-slate-200 transition backdrop-blur-md border border-white/10 cursor-pointer disabled:opacity-50 touch-manipulation active:scale-[0.98]"
                                title="Reload latest metrics"
                            >
                                <RefreshCw className={`h-4 w-4 ${loading ? 'animate-spin text-blue-300' : ''}`} />
                            </button>
                        </div>
                    </div>
                </div>
            </div>

            {/* Error Banner */}
            {error && (
                <div className="flex items-center gap-3 rounded-2xl border border-amber-500/30 bg-amber-50 p-4 text-xs font-semibold text-amber-800">
                    <AlertCircle className="h-5 w-5 shrink-0 text-amber-600" />
                    <span>{error}</span>
                </div>
            )}

            {/* SECTION 1: PRIMARY OPERATIONAL SHORTCUTS (The Core Requested Feature) */}
            <div>
                <div className="flex items-center justify-between mb-4">
                    <div className="flex items-center gap-2">
                        <Compass className="h-5 w-5 text-indigo-600" />
                        <h2 className="text-base font-black tracking-tight text-slate-900">
                            Quick Operational Launchers
                        </h2>
                    </div>
                </div>

                {/* Mobile Compact 2x3 Quick Launchers (Desktop sm:grid below unchanged) */}
                <div className="grid grid-cols-2 gap-2.5 sm:hidden">
                    <PermissionLink
                        to="/stock-counts"
                        className="flex flex-col justify-between min-h-[88px] rounded-2xl border border-slate-200 bg-white p-3.5 shadow-sm active:scale-[0.98] transition touch-manipulation"
                    >
                        <div className="flex items-center justify-between gap-1">
                            <div className="flex h-9 w-9 items-center justify-center rounded-xl bg-gradient-to-br from-blue-500 to-indigo-600 text-white shadow-xs">
                                <ClipboardCheck className="h-4 w-4" />
                            </div>
                        </div>
                        <span className="mt-2.5 text-xs font-bold text-slate-900 leading-tight">
                            Stock Counting
                        </span>
                    </PermissionLink>

                    <PermissionLink
                        to="/replenishment"
                        className="flex flex-col justify-between min-h-[88px] rounded-2xl border border-slate-200 bg-white p-3.5 shadow-sm active:scale-[0.98] transition touch-manipulation"
                    >
                        <div className="flex items-center justify-between gap-1">
                            <div className="flex h-9 w-9 items-center justify-center rounded-xl bg-gradient-to-br from-amber-500 to-orange-600 text-white shadow-xs">
                                <ShoppingBag className="h-4 w-4" />
                            </div>
                            {replenishmentSuggestions.length > 0 && (
                                <span className="rounded-full bg-rose-100 px-1.5 py-0.5 text-[10px] font-black text-rose-700">
                                    {replenishmentSuggestions.length}
                                </span>
                            )}
                        </div>
                        <span className="mt-2.5 text-xs font-bold text-slate-900 leading-tight">
                            Replenishment
                        </span>
                    </PermissionLink>

                    <PermissionLink
                        to="/purchase-orders"
                        className="flex flex-col justify-between min-h-[88px] rounded-2xl border border-slate-200 bg-white p-3.5 shadow-sm active:scale-[0.98] transition touch-manipulation"
                    >
                        <div className="flex items-center justify-between gap-1">
                            <div className="flex h-9 w-9 items-center justify-center rounded-xl bg-gradient-to-br from-emerald-500 to-teal-600 text-white shadow-xs">
                                <Truck className="h-4 w-4" />
                            </div>
                            {pendingPOs.length > 0 && (
                                <span className="rounded-full bg-emerald-100 px-1.5 py-0.5 text-[10px] font-black text-emerald-800">
                                    {pendingPOs.length}
                                </span>
                            )}
                        </div>
                        <span className="mt-2.5 text-xs font-bold text-slate-900 leading-tight">
                            Purchase Orders
                        </span>
                    </PermissionLink>

                    <PermissionLink
                        to="/sales-orders"
                        className="flex flex-col justify-between min-h-[88px] rounded-2xl border border-slate-200 bg-white p-3.5 shadow-sm active:scale-[0.98] transition touch-manipulation"
                    >
                        <div className="flex items-center justify-between gap-1">
                            <div className="flex h-9 w-9 items-center justify-center rounded-xl bg-gradient-to-br from-violet-500 to-purple-600 text-white shadow-xs">
                                <ShoppingCart className="h-4 w-4" />
                            </div>
                            {pendingSOs.length > 0 && (
                                <span className="rounded-full bg-violet-100 px-1.5 py-0.5 text-[10px] font-black text-violet-800">
                                    {pendingSOs.length}
                                </span>
                            )}
                        </div>
                        <span className="mt-2.5 text-xs font-bold text-slate-900 leading-tight">
                            Sales Orders
                        </span>
                    </PermissionLink>

                    <PermissionLink
                        to="/stock-movements"
                        className="flex flex-col justify-between min-h-[88px] rounded-2xl border border-slate-200 bg-white p-3.5 shadow-sm active:scale-[0.98] transition touch-manipulation"
                    >
                        <div className="flex items-center justify-between gap-1">
                            <div className="flex h-9 w-9 items-center justify-center rounded-xl bg-gradient-to-br from-cyan-500 to-blue-600 text-white shadow-xs">
                                <ArrowLeftRight className="h-4 w-4" />
                            </div>
                        </div>
                        <span className="mt-2.5 text-xs font-bold text-slate-900 leading-tight">
                            Stock Transfers
                        </span>
                    </PermissionLink>

                    <PermissionLink
                        to="/audit-logs"
                        className="flex flex-col justify-between min-h-[88px] rounded-2xl border border-slate-200 bg-white p-3.5 shadow-sm active:scale-[0.98] transition touch-manipulation"
                    >
                        <div className="flex items-center justify-between gap-1">
                            <div className="flex h-9 w-9 items-center justify-center rounded-xl bg-gradient-to-br from-slate-700 to-indigo-900 text-white shadow-xs">
                                <ShieldCheck className="h-4 w-4" />
                            </div>
                        </div>
                        <span className="mt-2.5 text-xs font-bold text-slate-900 leading-tight">
                            Audit Trail
                        </span>
                    </PermissionLink>
                </div>

                {/* Desktop & Tablet Full Launcher Cards */}
                <div className="hidden sm:grid sm:grid-cols-2 lg:grid-cols-3 gap-4">
                    {/* Stock Counting */}
                    <PermissionLink
                        to="/stock-counts"
                        className="group relative overflow-hidden rounded-2xl border border-slate-200 bg-white p-5 shadow-sm hover:shadow-lg hover:border-blue-400 transition-all duration-200 flex flex-col justify-between"
                    >
                        <div className="flex items-start justify-between">
                            <div className="flex h-12 w-12 items-center justify-center rounded-2xl bg-gradient-to-br from-blue-500 to-indigo-600 text-white shadow-md shadow-blue-500/20 group-hover:scale-105 transition">
                                <ClipboardCheck className="h-6 w-6" />
                            </div>
                        </div>
                        <div className="mt-4">
                            <h3 className="text-sm font-black text-slate-900 group-hover:text-blue-600 transition">
                                Physical Stock Counting
                            </h3>
                            <p className="text-xs text-slate-500 mt-1 line-clamp-2">
                                Start full or selective cycle count sessions, record physical inventory, and reconcile ledger variances.
                            </p>
                        </div>
                        <div className="mt-4 flex items-center text-xs font-bold text-blue-600 group-hover:translate-x-1 transition">
                            <span>Open Count Workspace &rarr;</span>
                        </div>
                    </PermissionLink>

                    {/* Shortcut 2: Replenishment Queue */}
                    <PermissionLink
                        to="/replenishment"
                        className="group relative overflow-hidden rounded-2xl border border-slate-200 bg-white p-5 shadow-sm hover:shadow-lg hover:border-amber-400 transition-all duration-200 flex flex-col justify-between"
                    >
                        <div className="flex items-start justify-between">
                            <div className="flex h-12 w-12 items-center justify-center rounded-2xl bg-gradient-to-br from-amber-500 to-orange-600 text-white shadow-md shadow-amber-500/20 group-hover:scale-105 transition">
                                <ShoppingBag className="h-6 w-6" />
                            </div>
                            <div className="flex items-center gap-2">
                                {replenishmentSuggestions.length > 0 && (
                                    <span className="rounded-full bg-rose-100 px-2 py-0.5 text-[10px] font-black text-rose-700 border border-rose-200 animate-pulse">
                                        {replenishmentSuggestions.length} Needs Reorder
                                    </span>
                                )}
                            </div>
                        </div>
                        <div className="mt-4">
                            <h3 className="text-sm font-black text-slate-900 group-hover:text-amber-600 transition">
                                Replenishment & Reorder Points
                            </h3>
                            <p className="text-xs text-slate-500 mt-1 line-clamp-2">
                                Evaluate stock against min/max thresholds and generate 1-click purchase order requisition drafts.
                            </p>
                        </div>
                        <div className="mt-4 flex items-center text-xs font-bold text-amber-600 group-hover:translate-x-1 transition">
                            <span>Review Reorder Queue &rarr;</span>
                        </div>
                    </PermissionLink>

                    {/* Shortcut 3: Purchase Orders */}
                    <PermissionLink
                        to="/purchase-orders"
                        className="group relative overflow-hidden rounded-2xl border border-slate-200 bg-white p-5 shadow-sm hover:shadow-lg hover:border-emerald-400 transition-all duration-200 flex flex-col justify-between"
                    >
                        <div className="flex items-start justify-between">
                            <div className="flex h-12 w-12 items-center justify-center rounded-2xl bg-gradient-to-br from-emerald-500 to-teal-600 text-white shadow-md shadow-emerald-500/20 group-hover:scale-105 transition">
                                <Truck className="h-6 w-6" />
                            </div>
                            <div className="flex items-center gap-2">
                                {pendingPOs.length > 0 && (
                                    <span className="rounded-full bg-emerald-100 px-2 py-0.5 text-[10px] font-black text-emerald-800 border border-emerald-200">
                                        {pendingPOs.length} Inbound
                                    </span>
                                )}
                            </div>
                        </div>
                        <div className="mt-4">
                            <h3 className="text-sm font-black text-slate-900 group-hover:text-emerald-600 transition">
                                Procurement & Inbound POs
                            </h3>
                            <p className="text-xs text-slate-500 mt-1 line-clamp-2">
                                Manage vendor procurement vouchers, track inbound shipments, and receive goods into warehouse stock.
                            </p>
                        </div>
                        <div className="mt-4 flex items-center text-xs font-bold text-emerald-600 group-hover:translate-x-1 transition">
                            <span>Manage Purchase Orders &rarr;</span>
                        </div>
                    </PermissionLink>

                    {/* Shortcut 4: Sales Orders */}
                    <PermissionLink
                        to="/sales-orders"
                        className="group relative overflow-hidden rounded-2xl border border-slate-200 bg-white p-5 shadow-sm hover:shadow-lg hover:border-violet-400 transition-all duration-200 flex flex-col justify-between"
                    >
                        <div className="flex items-start justify-between">
                            <div className="flex h-12 w-12 items-center justify-center rounded-2xl bg-gradient-to-br from-violet-500 to-purple-600 text-white shadow-md shadow-violet-500/20 group-hover:scale-105 transition">
                                <ShoppingCart className="h-6 w-6" />
                            </div>
                            <div className="flex items-center gap-2">
                                {pendingSOs.length > 0 && (
                                    <span className="rounded-full bg-violet-100 px-2 py-0.5 text-[10px] font-black text-violet-800 border border-violet-200">
                                        {pendingSOs.length} Ready
                                    </span>
                                )}
                            </div>
                        </div>
                        <div className="mt-4">
                            <h3 className="text-sm font-black text-slate-900 group-hover:text-violet-600 transition">
                                Sales Orders & Outbound Dispatch
                            </h3>
                            <p className="text-xs text-slate-500 mt-1 line-clamp-2">
                                Process customer orders, inspect stock availability, and dispatch outbound packing slips.
                            </p>
                        </div>
                        <div className="mt-4 flex items-center text-xs font-bold text-violet-600 group-hover:translate-x-1 transition">
                            <span>Manage Sales Orders &rarr;</span>
                        </div>
                    </PermissionLink>

                    {/* Shortcut 5: Stock Movements & Transfers */}
                    <PermissionLink
                        to="/stock-movements"
                        className="group relative overflow-hidden rounded-2xl border border-slate-200 bg-white p-5 shadow-sm hover:shadow-lg hover:border-cyan-400 transition-all duration-200 flex flex-col justify-between"
                    >
                        <div className="flex items-start justify-between">
                            <div className="flex h-12 w-12 items-center justify-center rounded-2xl bg-gradient-to-br from-cyan-500 to-blue-600 text-white shadow-md shadow-cyan-500/20 group-hover:scale-105 transition">
                                <ArrowLeftRight className="h-6 w-6" />
                            </div>
                        </div>
                        <div className="mt-4">
                            <h3 className="text-sm font-black text-slate-900 group-hover:text-cyan-600 transition">
                                Stock Movements & Transfers
                            </h3>
                            <p className="text-xs text-slate-500 mt-1 line-clamp-2">
                                Execute inter-warehouse transfers, log manual stock adjustments, and inspect immutable movement ledger.
                            </p>
                        </div>
                        <div className="mt-4 flex items-center text-xs font-bold text-cyan-600 group-hover:translate-x-1 transition">
                            <span>Execute Movements &rarr;</span>
                        </div>
                    </PermissionLink>

                    {/* Shortcut 6: Audit Trail */}
                    <PermissionLink
                        to="/audit-logs"
                        className="group relative overflow-hidden rounded-2xl border border-slate-200 bg-white p-5 shadow-sm hover:shadow-lg hover:border-indigo-400 transition-all duration-200 flex flex-col justify-between"
                    >
                        <div className="flex items-start justify-between">
                            <div className="flex h-12 w-12 items-center justify-center rounded-2xl bg-gradient-to-br from-slate-700 to-indigo-900 text-white shadow-md shadow-indigo-950/20 group-hover:scale-105 transition">
                                <ShieldCheck className="h-6 w-6" />
                            </div>
                        </div>
                        <div className="mt-4">
                            <h3 className="text-sm font-black text-slate-900 group-hover:text-indigo-600 transition">
                                Governance Audit Trail
                            </h3>
                            <p className="text-xs text-slate-500 mt-1 line-clamp-2">
                                Inspect full chronological audit records: actor identity, timestamps, state diffs, and compliance logs.
                            </p>
                        </div>
                        <div className="mt-4 flex items-center text-xs font-bold text-indigo-600 group-hover:translate-x-1 transition">
                            <span>Inspect Audit Trail &rarr;</span>
                        </div>
                    </PermissionLink>
                </div>
            </div>

            {/* SECTION 2: EXECUTIVE KPI METRIC CARDS */}
            <div className="grid grid-cols-2 lg:grid-cols-5 gap-3 sm:gap-4">
                {/* Warehouses Card */}
                <div className="rounded-2xl border border-slate-200 bg-white p-3.5 sm:p-5 shadow-sm transition hover:shadow-md hover:border-blue-200">
                    <div className="flex items-center justify-between gap-2">
                        <span className="text-[11px] sm:text-xs font-bold uppercase tracking-wider text-slate-500 truncate">
                            Warehouses
                        </span>
                        <div className="flex h-8 w-8 sm:h-9 sm:w-9 shrink-0 items-center justify-center rounded-xl bg-blue-50 text-blue-600">
                            <Warehouse className="h-4 w-4 sm:h-5 sm:w-5" />
                        </div>
                    </div>
                    <div className="mt-3 sm:mt-4 flex items-baseline gap-1.5 sm:gap-2 flex-wrap">
                        <span className="text-2xl sm:text-3xl font-black tracking-tight text-slate-900 font-mono tabular-nums">
                            {loading ? '-' : warehouses.length}
                        </span>
                        <span className="text-[11px] sm:text-xs font-bold text-emerald-700 bg-emerald-50 px-2 py-0.5 rounded-full border border-emerald-100">
                            {activeWarehouses.length} Active
                        </span>
                    </div>
                    <div className="mt-3 sm:mt-4 flex items-center justify-between text-xs text-slate-500 border-t border-slate-100 pt-2.5 sm:pt-3">
                        <span className="truncate">Sites</span>
                        <PermissionLink to="/warehouses" className="font-bold text-blue-600 hover:text-blue-800 inline-flex min-h-[32px] items-center gap-1 shrink-0 touch-manipulation">
                            <span>Manage</span>
                            <ChevronRight className="h-3 w-3" />
                        </PermissionLink>
                    </div>
                </div>

                {/* Catalog Products */}
                <div className="rounded-2xl border border-slate-200 bg-white p-3.5 sm:p-5 shadow-sm transition hover:shadow-md hover:border-emerald-200">
                    <div className="flex items-center justify-between gap-2">
                        <span className="text-[11px] sm:text-xs font-bold uppercase tracking-wider text-slate-500 truncate">
                            Catalog SKUs
                        </span>
                        <div className="flex h-8 w-8 sm:h-9 sm:w-9 shrink-0 items-center justify-center rounded-xl bg-emerald-50 text-emerald-600">
                            <Package className="h-4 w-4 sm:h-5 sm:w-5" />
                        </div>
                    </div>
                    <div className="mt-3 sm:mt-4 flex items-baseline gap-1.5 sm:gap-2 flex-wrap">
                        <span className="text-2xl sm:text-3xl font-black tracking-tight text-slate-900 font-mono tabular-nums">
                            {loading ? '-' : products.length}
                        </span>
                        <span className="text-[11px] sm:text-xs font-bold text-emerald-700 bg-emerald-50 px-2 py-0.5 rounded-full border border-emerald-100">
                            {activeProducts.length} Active
                        </span>
                    </div>
                    <div className="mt-3 sm:mt-4 flex items-center justify-between text-xs text-slate-500 border-t border-slate-100 pt-2.5 sm:pt-3">
                        <span className="truncate">Products</span>
                        <PermissionLink to="/products" className="font-bold text-emerald-600 hover:text-emerald-800 inline-flex min-h-[32px] items-center gap-1 shrink-0 touch-manipulation">
                            <span>Catalog</span>
                            <ChevronRight className="h-3 w-3" />
                        </PermissionLink>
                    </div>
                </div>

                {/* Stockout & Reorder Alert */}
                <div className={`rounded-2xl border p-3.5 sm:p-5 shadow-sm transition hover:shadow-md ${
                    replenishmentSuggestions.length > 0
                        ? 'border-rose-300 dark:border-rose-500/40 bg-gradient-to-br from-white to-rose-50/40 dark:from-slate-900 dark:to-rose-950/40 ring-2 ring-rose-500/10'
                        : 'border-slate-200 bg-white'
                }`}>
                    <div className="flex items-center justify-between gap-2">
                        <span className="text-[11px] sm:text-xs font-bold uppercase tracking-wider text-slate-500 truncate">
                            Reorder Alerts
                        </span>
                        <div className={`flex h-8 w-8 sm:h-9 sm:w-9 shrink-0 items-center justify-center rounded-xl ${
                            replenishmentSuggestions.length > 0 ? 'bg-rose-100 text-rose-700' : 'bg-slate-100 text-slate-600'
                        }`}>
                            <AlertTriangle className="h-4 w-4 sm:h-5 sm:w-5" />
                        </div>
                    </div>
                    <div className="mt-3 sm:mt-4 flex items-baseline gap-1.5 sm:gap-2 flex-wrap">
                        <span className={`text-2xl sm:text-3xl font-black tracking-tight font-mono tabular-nums ${
                            replenishmentSuggestions.length > 0 ? 'text-rose-600' : 'text-slate-900'
                        }`}>
                            {loadingReplenishment ? '-' : replenishmentSuggestions.length}
                        </span>
                        <span className={`text-[11px] sm:text-xs font-bold px-2 py-0.5 rounded-full border ${
                            replenishmentSuggestions.length > 0
                                ? 'bg-rose-100 text-rose-800 border-rose-200'
                                : 'bg-emerald-50 text-emerald-700 border-emerald-200'
                        }`}>
                            {replenishmentSuggestions.length > 0 ? 'Action' : 'Optimal'}
                        </span>
                    </div>
                    <div className="mt-3 sm:mt-4 flex items-center justify-between gap-1 text-xs text-slate-500 border-t border-slate-100 pt-2.5 sm:pt-3">
                        <span className="truncate">{currentWarehouse ? currentWarehouse.name : 'Facility'}</span>
                        <PermissionLink to="/replenishment" className="font-bold text-rose-600 hover:text-rose-800 inline-flex min-h-[32px] items-center gap-1 shrink-0 touch-manipulation">
                            <span>Reorder</span>
                            <ChevronRight className="h-3 w-3" />
                        </PermissionLink>
                    </div>
                </div>

                {/* Inbound PO Spend */}
                <div className="rounded-2xl border border-slate-200 bg-white p-3.5 sm:p-5 shadow-sm transition hover:shadow-md hover:border-indigo-200">
                    <div className="flex items-center justify-between gap-2">
                        <span className="text-[11px] sm:text-xs font-bold uppercase tracking-wider text-slate-500 truncate">
                            Inbound POs
                        </span>
                        <div className="flex h-8 w-8 sm:h-9 sm:w-9 shrink-0 items-center justify-center rounded-xl bg-indigo-50 text-indigo-600">
                            <Clock className="h-4 w-4 sm:h-5 sm:w-5" />
                        </div>
                    </div>
                    <div className="mt-3 sm:mt-4 flex items-baseline gap-1.5 sm:gap-2 flex-wrap">
                        <span className="text-2xl sm:text-3xl font-black tracking-tight text-slate-900 font-mono tabular-nums">
                            {loading ? '-' : pendingPOs.length}
                        </span>
                        <span className="text-[11px] sm:text-xs font-bold text-indigo-700 bg-indigo-50 px-2 py-0.5 rounded-full border border-indigo-100">
                            Awaiting
                        </span>
                    </div>
                    <div className="mt-3 sm:mt-4 flex items-center justify-between gap-1 text-xs text-slate-500 border-t border-slate-100 pt-2.5 sm:pt-3">
                        <span className="font-mono tabular-nums font-bold text-slate-700 truncate">{formatMoneyK(totalPOSpend)}</span>
                        <PermissionLink to="/purchase-orders" className="font-bold text-indigo-600 hover:text-indigo-800 inline-flex min-h-[32px] items-center gap-1 shrink-0 touch-manipulation">
                            <span>Orders</span>
                            <ChevronRight className="h-3 w-3" />
                        </PermissionLink>
                    </div>
                </div>

                {/* Outbound SO Revenue */}
                <div className="col-span-2 lg:col-span-1 rounded-2xl border border-slate-200 bg-white p-3.5 sm:p-5 shadow-sm transition hover:shadow-md hover:border-purple-200">
                    <div className="flex items-center justify-between gap-2">
                        <span className="text-[11px] sm:text-xs font-bold uppercase tracking-wider text-slate-500 truncate">
                            Outbound SOs
                        </span>
                        <div className="flex h-8 w-8 sm:h-9 sm:w-9 shrink-0 items-center justify-center rounded-xl bg-purple-50 text-purple-600">
                            <DollarSign className="h-4 w-4 sm:h-5 sm:w-5" />
                        </div>
                    </div>
                    <div className="mt-3 sm:mt-4 flex items-baseline gap-1.5 sm:gap-2 flex-wrap">
                        <span className="text-2xl sm:text-3xl font-black tracking-tight text-slate-900 font-mono tabular-nums">
                            {loading ? '-' : pendingSOs.length}
                        </span>
                        <span className="text-[11px] sm:text-xs font-bold text-purple-700 bg-purple-50 px-2 py-0.5 rounded-full border border-purple-100">
                            To Fulfill
                        </span>
                    </div>
                    <div className="mt-3 sm:mt-4 flex items-center justify-between gap-1 text-xs text-slate-500 border-t border-slate-100 pt-2.5 sm:pt-3">
                        <span className="font-mono tabular-nums font-bold text-slate-700 truncate">{formatMoneyK(totalSORep)}</span>
                        <PermissionLink to="/sales-orders" className="font-bold text-purple-600 hover:text-purple-800 inline-flex min-h-[32px] items-center gap-1 shrink-0 touch-manipulation">
                            <span>Dispatch</span>
                            <ChevronRight className="h-3 w-3" />
                        </PermissionLink>
                    </div>
                </div>
            </div>

            {/* SECTION 3: URGENT REORDER ATTENTION SPOTLIGHT */}
            {replenishmentSuggestions.length > 0 && (
                <div className="rounded-2xl sm:rounded-3xl border border-amber-200 dark:border-amber-500/40 bg-gradient-to-r from-amber-50/50 via-white to-orange-50/40 dark:from-amber-950/40 dark:via-slate-900 dark:to-orange-950/30 p-4 sm:p-6 shadow-sm space-y-4">
                    <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3 border-b border-amber-200/60 dark:border-amber-500/30 pb-3">
                        <div className="flex items-start sm:items-center gap-2.5 min-w-0">
                            <div className="p-2 rounded-xl bg-amber-500 text-white shadow-sm shrink-0">
                                <AlertTriangle className="h-4 w-4" />
                            </div>
                            <div className="min-w-0">
                                <h3 className="text-sm font-black text-slate-900 truncate">
                                    Urgent Stock Replenishment Required — {currentWarehouse?.name}
                                </h3>
                                <p className="text-xs text-slate-500">
                                    The following items are at zero or have fallen below the configured safety threshold.
                                </p>
                            </div>
                        </div>
                        <PermissionLink
                            to="/replenishment"
                            className="inline-flex min-h-[44px] sm:min-h-0 items-center justify-center gap-1.5 rounded-xl bg-amber-600 px-3.5 py-2 sm:py-1.5 text-xs font-bold text-white shadow-xs hover:bg-amber-700 transition shrink-0 touch-manipulation active:scale-[0.98]"
                        >
                            <span>Open Replenishment Queue ({replenishmentSuggestions.length})</span>
                            <ChevronRight className="h-3.5 w-3.5" />
                        </PermissionLink>
                    </div>

                    <div className="grid grid-cols-1 md:grid-cols-3 gap-3 sm:gap-4 pt-1">
                        {replenishmentSuggestions.slice(0, 3).map((item) => (
                            <div
                                key={item.productId}
                                className="rounded-2xl border border-slate-200 bg-white p-4 shadow-2xs hover:shadow-md transition space-y-3"
                            >
                                <div className="flex items-start justify-between gap-2">
                                    <div className="min-w-0 flex-1">
                                        <span className="font-mono text-xs font-black text-slate-900 block truncate">
                                            {item.productSku}
                                        </span>
                                        <h4 className="text-xs font-bold text-slate-800 line-clamp-1" title={item.productName}>
                                            {item.productName}
                                        </h4>
                                    </div>
                                    <span className={`inline-flex items-center rounded-full px-2 py-0.5 text-[10px] font-black uppercase shrink-0 ${
                                        item.isCriticallyLow ? 'bg-rose-100 text-rose-800' : 'bg-amber-100 text-amber-800'
                                    }`}>
                                        {item.isCriticallyLow ? 'Stockout' : 'Low Stock'}
                                    </span>
                                </div>

                                <div className="rounded-xl bg-slate-50 p-2.5 border border-slate-100 flex items-center justify-between text-xs">
                                    <div>
                                        <span className="text-[10px] text-slate-400 font-bold block uppercase">What I Have</span>
                                        <span className={`font-mono tabular-nums text-lg font-black ${item.currentStock <= 0 ? 'text-rose-600' : 'text-slate-900'}`}>
                                            {item.currentStock}
                                        </span>
                                    </div>
                                    <div className="text-right">
                                        <span className="text-[10px] text-slate-400 font-bold block uppercase">Threshold</span>
                                        <span className="font-mono tabular-nums text-base font-black text-amber-700">
                                            {item.reorderPoint}
                                        </span>
                                    </div>
                                </div>

                                <div className="flex items-center justify-between gap-2 text-xs pt-1">
                                    <span className="text-[11px] text-slate-500 font-semibold truncate min-w-0 flex-1" title={item.preferredSupplierName}>
                                        {item.preferredSupplierName || 'Preferred Supplier N/A'}
                                    </span>
                                    <PermissionLink
                                        to="/replenishment"
                                        className="inline-flex min-h-[36px] items-center gap-1 text-xs font-bold text-indigo-600 hover:text-indigo-800 shrink-0 touch-manipulation"
                                    >
                                        <span>Order {item.suggestedQuantity} &rarr;</span>
                                    </PermissionLink>
                                </div>
                            </div>
                        ))}
                    </div>
                </div>
            )}

            {/* SECTION 4: ACTIVE OPERATIONS DUAL COLUMN (TABBED ON MOBILE, DUAL COLUMN ON DESKTOP) */}
            <div>
                <div
                    role="tablist"
                    aria-label="Active operations queues"
                    className="grid grid-cols-2 gap-1.5 rounded-2xl border border-slate-200 dark:border-[#334155] bg-slate-100 dark:bg-[#111827] p-1 mb-3 lg:hidden"
                >
                    <button
                        type="button"
                        role="tab"
                        aria-selected={mobileQueueTab === 'inbound'}
                        onClick={() => setMobileQueueTab('inbound')}
                        className={`min-h-[44px] rounded-xl px-3 py-2 text-xs font-bold transition touch-manipulation cursor-pointer ${
                            mobileQueueTab === 'inbound'
                                ? 'bg-white dark:bg-[#1E293B] text-slate-900 dark:text-white shadow-xs'
                                : 'text-slate-600 dark:text-slate-400'
                        }`}
                    >
                        Inbound POs ({pendingPOs.length})
                    </button>
                    <button
                        type="button"
                        role="tab"
                        aria-selected={mobileQueueTab === 'outbound'}
                        onClick={() => setMobileQueueTab('outbound')}
                        className={`min-h-[44px] rounded-xl px-3 py-2 text-xs font-bold transition touch-manipulation cursor-pointer ${
                            mobileQueueTab === 'outbound'
                                ? 'bg-white dark:bg-[#1E293B] text-slate-900 dark:text-white shadow-xs'
                                : 'text-slate-600 dark:text-slate-400'
                        }`}
                    >
                        Outbound SOs ({pendingSOs.length})
                    </button>
                </div>

                <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
                    {/* Inbound Purchase Orders Track */}
                    <div className={`${mobileQueueTab === 'inbound' ? 'flex' : 'hidden'} lg:flex rounded-2xl sm:rounded-3xl border border-slate-200 bg-white shadow-sm overflow-hidden flex-col`}>
                        <div className="flex items-center justify-between gap-2 border-b border-slate-100 px-4 sm:px-6 py-4">
                            <div className="flex items-center gap-2.5 min-w-0">
                                <div className="p-2 rounded-xl bg-blue-50 text-blue-600 shrink-0">
                                    <Truck className="h-4 w-4" />
                                </div>
                                <div className="min-w-0">
                                    <h3 className="text-sm font-bold text-slate-900 truncate">Inbound Procurement Track</h3>
                                    <p className="text-[11px] text-slate-400 truncate">Active purchase orders awaiting warehouse dock receipt</p>
                                </div>
                            </div>
                            <PermissionLink to="/purchase-orders" className="text-xs font-bold text-blue-600 hover:text-blue-800 shrink-0 inline-flex min-h-[36px] items-center touch-manipulation">
                                All Orders ({purchaseOrders.length}) &rarr;
                            </PermissionLink>
                        </div>

                        <div className="divide-y divide-slate-100 flex-1">
                            {pendingPOs.length === 0 ? (
                                <div className="p-8 text-center text-xs text-slate-400">
                                    {loading ? 'Loading procurement...' : 'No purchase orders awaiting delivery.'}
                                </div>
                            ) : (
                                pendingPOs.slice(0, 4).map((po) => (
                                    <PermissionLink
                                        key={po.id}
                                        to="/purchase-orders"
                                        className="flex min-h-[60px] items-center justify-between gap-3 px-4 sm:px-6 py-3.5 hover:bg-slate-50/80 transition group touch-manipulation"
                                    >
                                        <div className="space-y-1 min-w-0 flex-1">
                                            <div className="flex items-center gap-2 min-w-0">
                                                <span className="font-mono text-xs font-bold text-blue-600 group-hover:text-blue-700 shrink-0">
                                                    {po.purchaseOrderNumber}
                                                </span>
                                                <span className="text-xs font-bold text-slate-800 truncate">
                                                    {po.supplierName}
                                                </span>
                                            </div>
                                            <p className="text-[11px] text-slate-400 truncate">
                                                To: {po.warehouseName} • Expected: {formatDateOnly(po.expectedDeliveryDate) || 'Standard'}
                                            </p>
                                        </div>
                                        <div className="flex items-center gap-2.5 sm:gap-3 shrink-0">
                                            <div className="text-right">
                                                <span className="font-mono tabular-nums text-xs font-bold text-slate-900 block" title={formatCurrency(po.totalAmount)}>
                                                    {formatMoneyK(po.totalAmount)}
                                                </span>
                                                <span className="text-[10px] text-emerald-600 font-semibold">
                                                    {po.status === 'PartiallyReceived' ? 'Partial Receipt' : 'In Transit'}
                                                </span>
                                            </div>
                                            <ChevronRight className="h-4 w-4 text-slate-300 group-hover:text-blue-600 transition" />
                                        </div>
                                    </PermissionLink>
                                ))
                            )}
                        </div>
                    </div>

                    {/* Outbound Sales Orders Track */}
                    <div className={`${mobileQueueTab === 'outbound' ? 'flex' : 'hidden'} lg:flex rounded-2xl sm:rounded-3xl border border-slate-200 bg-white shadow-sm overflow-hidden flex-col`}>
                        <div className="flex items-center justify-between gap-2 border-b border-slate-100 px-4 sm:px-6 py-4">
                            <div className="flex items-center gap-2.5 min-w-0">
                                <div className="p-2 rounded-xl bg-violet-50 text-violet-600 shrink-0">
                                    <ShoppingCart className="h-4 w-4" />
                                </div>
                                <div className="min-w-0">
                                    <h3 className="text-sm font-bold text-slate-900 truncate">Commercial Outbound Track</h3>
                                    <p className="text-[11px] text-slate-400 truncate">Confirmed orders ready for warehouse picking & packing</p>
                                </div>
                            </div>
                            <PermissionLink to="/sales-orders" className="text-xs font-bold text-violet-600 hover:text-violet-800 shrink-0 inline-flex min-h-[36px] items-center touch-manipulation">
                                All Orders ({salesOrders.length}) &rarr;
                            </PermissionLink>
                        </div>

                        <div className="divide-y divide-slate-100 flex-1">
                            {pendingSOs.length === 0 ? (
                                <div className="p-8 text-center text-xs text-slate-400">
                                    {loading ? 'Loading sales orders...' : 'No orders awaiting warehouse fulfillment.'}
                                </div>
                            ) : (
                                pendingSOs.slice(0, 4).map((so) => (
                                    <PermissionLink
                                        key={so.id}
                                        to="/sales-orders"
                                        className="flex min-h-[60px] items-center justify-between gap-3 px-4 sm:px-6 py-3.5 hover:bg-slate-50/80 transition group touch-manipulation"
                                    >
                                        <div className="space-y-1 min-w-0 flex-1">
                                            <div className="flex items-center gap-2 min-w-0">
                                                <span className="font-mono text-xs font-bold text-violet-600 group-hover:text-violet-700 shrink-0">
                                                    {so.salesOrderNumber}
                                                </span>
                                                <span className="text-xs font-bold text-slate-800 truncate">
                                                    {so.customerName}
                                                </span>
                                            </div>
                                            <p className="text-[11px] text-slate-400 truncate">
                                                From: {so.warehouseName} • Ordered: {formatDateOnly(so.orderDate)}
                                            </p>
                                        </div>
                                        <div className="flex items-center gap-2.5 sm:gap-3 shrink-0">
                                            <div className="text-right">
                                                <span className="font-mono tabular-nums text-xs font-bold text-slate-900 block" title={formatCurrency(so.totalAmount)}>
                                                    {formatMoneyK(so.totalAmount)}
                                                </span>
                                                <span className="text-[10px] text-amber-600 font-semibold">
                                                    {so.status === 'PartiallyFulfilled' ? 'Partial Dispatch' : 'Ready to Fulfill'}
                                                </span>
                                            </div>
                                            <ChevronRight className="h-4 w-4 text-slate-300 group-hover:text-violet-600 transition" />
                                        </div>
                                    </PermissionLink>
                                ))
                            )}
                        </div>
                    </div>
                </div>
            </div>
        </div>
    );
};

export default DashboardPage;
