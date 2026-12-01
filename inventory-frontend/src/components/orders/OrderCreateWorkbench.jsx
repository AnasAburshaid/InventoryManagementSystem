import { useEffect, useMemo, useState } from 'react';
import {
    AlertTriangle,
    Calendar,
    FileText,
    Minus,
    PackageCheck,
    Plus,
    ShoppingBag,
    ShoppingCart,
    Trash2,
    Warehouse,
    X
} from 'lucide-react';
import PartnerSelector from './PartnerSelector';
import ProductCatalogPicker from './ProductCatalogPicker';
import { analyticsService } from '../../services/analyticsService';
import { warehouseService } from '../../services/warehouseService';
import { supplierProductService } from '../../services/supplierProductService';
import { formatCurrency } from '../../utils/formatUtils';

/**
 * Split-pane Purchase Order & Sales Order Creation Workbench.
 * Replaces basic <select> dropdowns with searchable partner selection,
 * warehouse-aware product discovery with live on-hand stock visibility,
 * and an interactive order lines review cart.
 */
export default function OrderCreateWorkbench({
    mode = 'purchase', // 'purchase' | 'sales'
    isOpen,
    onClose,
    partners = [],
    partnerId = '',
    onPartnerChange,
    warehouses = [],
    warehouseId = '',
    onWarehouseChange,
    orderDate = '',
    onOrderDateChange,
    expectedDate = '',
    onExpectedDateChange,
    notes = '',
    onNotesChange,
    products = [],
    lines = [],
    onLinesChange,
    onSubmit,
    submitting = false,
    error = '',
    success = ''
}) {
    const isPurchase = mode === 'purchase';
    const priceField = isPurchase ? 'unitCost' : 'unitPrice';
    const accent = isPurchase ? 'blue' : 'violet';

    const [stockState, setStockState] = useState({ warehouseId: '', map: {}, eligible: null, done: false });
    const [supplierPriceState, setSupplierPriceState] = useState({ supplierId: '', map: {} });

    // Fetch per-warehouse on-hand inventory and eligible products whenever warehouseId changes
    useEffect(() => {
        if (!isOpen || !warehouseId) return;

        let cancelled = false;

        Promise.allSettled([
            analyticsService.getWarehouseInventory(warehouseId, { pageIndex: 1, pageSize: 500 }),
            warehouseService.getEligibleProducts(warehouseId)
        ]).then(([invResult, eligResult]) => {
            if (cancelled) return;

            let map = {};
            if (invResult.status === 'fulfilled') {
                const items = Array.isArray(invResult.value?.items)
                    ? invResult.value.items
                    : Array.isArray(invResult.value)
                        ? invResult.value
                        : [];
                for (const item of items) {
                    const pid = item.productId || item.id;
                    if (pid) {
                        map[pid] = Number(item.currentStock ?? item.quantityOnHand ?? 0);
                    }
                }
            }

            const eligible = eligResult.status === 'fulfilled' && Array.isArray(eligResult.value)
                ? eligResult.value
                : null;

            setStockState({ warehouseId, map, eligible, done: true });
        });

        return () => {
            cancelled = true;
        };
    }, [isOpen, warehouseId]);

    // Fetch supplier-specific pricing when creating a PO and a supplier is selected
    useEffect(() => {
        if (!isOpen || !isPurchase || !partnerId) return;

        let cancelled = false;
        supplierProductService
            .getBySupplier(partnerId)
            .then((data) => {
                if (cancelled) return;
                const list = Array.isArray(data) ? data : data?.items || [];
                const map = {};
                for (const sp of list) {
                    if (sp.productId) {
                        map[sp.productId] = {
                            price: Number(sp.lastPurchasePrice ?? sp.unitPrice ?? 0),
                            isPreferred: Boolean(sp.isPreferred),
                            leadTimeDays: sp.leadTimeDays
                        };
                    }
                }
                setSupplierPriceState({ supplierId: partnerId, map });
            })
            .catch(() => {
                if (!cancelled) setSupplierPriceState({ supplierId: partnerId, map: {} });
            });

        return () => {
            cancelled = true;
        };
    }, [isOpen, isPurchase, partnerId]);

    const warehouseStockMap = useMemo(
        () => (isOpen && warehouseId && stockState.warehouseId === warehouseId ? stockState.map : {}),
        [isOpen, warehouseId, stockState]
    );
    const eligibleProducts = useMemo(
        () => (isOpen && warehouseId && stockState.warehouseId === warehouseId ? stockState.eligible : null),
        [isOpen, warehouseId, stockState]
    );
    const loadingStock = Boolean(
        isOpen && warehouseId && (stockState.warehouseId !== warehouseId || !stockState.done)
    );
    const supplierPricesMap = useMemo(
        () => (isOpen && isPurchase && partnerId && supplierPriceState.supplierId === partnerId ? supplierPriceState.map : {}),
        [isOpen, isPurchase, partnerId, supplierPriceState]
    );

    const catalogProducts = useMemo(() => {
        if (Array.isArray(eligibleProducts) && eligibleProducts.length > 0) {
            return eligibleProducts;
        }
        return products;
    }, [eligibleProducts, products]);

    const productLookup = useMemo(() => {
        const map = new Map();
        for (const p of products) map.set(p.id, p);
        for (const p of catalogProducts) map.set(p.id, p);
        return map;
    }, [products, catalogProducts]);

    // Filter out empty placeholder rows used by legacy state initialization
    const activeLines = useMemo(
        () => lines.filter((l) => l.productId),
        [lines]
    );

    const addedQuantities = useMemo(() => {
        const map = {};
        for (const l of activeLines) {
            map[l.productId] = (map[l.productId] || 0) + (Number(l.quantityOrdered) || 0);
        }
        return map;
    }, [activeLines]);

    const selectedWarehouse = useMemo(
        () => warehouses.find((w) => w.id === warehouseId) || null,
        [warehouses, warehouseId]
    );

    const totalUnits = useMemo(
        () => activeLines.reduce((sum, l) => sum + (parseInt(l.quantityOrdered, 10) || 0), 0),
        [activeLines]
    );

    const grandTotal = useMemo(
        () =>
            activeLines.reduce(
                (sum, l) => sum + (parseFloat(l.quantityOrdered) || 0) * (parseFloat(l[priceField]) || 0),
                0
            ),
        [activeLines, priceField]
    );

    const stockShortageCount = useMemo(() => {
        if (isPurchase || !warehouseId) return 0;
        return activeLines.filter((l) => {
            const qty = parseInt(l.quantityOrdered, 10) || 0;
            const onHand = warehouseStockMap[l.productId] ?? 0;
            return qty > onHand;
        }).length;
    }, [activeLines, isPurchase, warehouseId, warehouseStockMap]);

    if (!isOpen) return null;

    const handleAddProduct = (product) => {
        const existingIdx = activeLines.findIndex((l) => l.productId === product.id);
        if (existingIdx >= 0) {
            const updated = activeLines.map((l, idx) =>
                idx === existingIdx
                    ? { ...l, quantityOrdered: (parseInt(l.quantityOrdered, 10) || 0) + 1 }
                    : l
            );
            onLinesChange(updated);
            return;
        }

        const defaultPrice = isPurchase
            ? supplierPricesMap[product.id]?.price ?? product.costPrice ?? product.CostPrice ?? 0
            : product.sellingPrice ?? product.SellingPrice ?? 0;

        onLinesChange([
            ...activeLines,
            {
                productId: product.id,
                quantityOrdered: 1,
                [priceField]: defaultPrice !== '' && defaultPrice !== null && defaultPrice !== undefined
                    ? Number(defaultPrice).toFixed(2)
                    : '0.00'
            }
        ]);
    };

    const handleUpdateLine = (index, field, value) => {
        const updated = activeLines.map((l, idx) =>
            idx === index ? { ...l, [field]: value } : l
        );
        onLinesChange(updated);
    };

    const handleRemoveLine = (index) => {
        const updated = activeLines.filter((_, idx) => idx !== index);
        onLinesChange(updated);
    };

    const handleFormSubmit = (e) => {
        e.preventDefault();
        onSubmit(e);
    };

    const HeaderIcon = isPurchase ? ShoppingBag : ShoppingCart;
    const submitLabel = isPurchase
        ? (submitting ? 'Creating Purchase Order...' : 'Create Draft Purchase Order')
        : (submitting ? 'Creating Sales Order...' : 'Create Draft Sales Order');

    return (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/65 p-2 sm:p-4 backdrop-blur-sm">
            <form
                onSubmit={handleFormSubmit}
                className="relative flex h-[92vh] max-h-[860px] w-full max-w-7xl flex-col overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-2xl dark:border-slate-800 dark:bg-slate-950"
            >
                {/* Top Header */}
                <div className="flex items-center justify-between gap-4 border-b border-slate-200 bg-slate-50/80 px-5 py-3.5 dark:border-slate-800 dark:bg-slate-900/80">
                    <div className="flex items-center gap-3">
                        <div
                            className={`flex h-10 w-10 items-center justify-center rounded-xl text-white shadow-sm ${
                                isPurchase ? 'bg-blue-600' : 'bg-violet-600'
                            }`}
                        >
                            <HeaderIcon className="h-5 w-5" />
                        </div>
                        <div>
                            <h2 className="text-base font-bold text-slate-900 dark:text-white sm:text-lg">
                                {isPurchase ? 'Create Purchase Order' : 'Create Sales Order'}
                            </h2>
                            <p className="text-xs text-slate-500 dark:text-slate-400">
                                {isPurchase
                                    ? 'Saves as Draft — warehouse stock remains unchanged until confirmed and received.'
                                    : 'Saves as Draft — warehouse stock remains unchanged until confirmed and dispatched.'}
                            </p>
                        </div>
                    </div>
                    <button
                        type="button"
                        onClick={onClose}
                        aria-label="Close"
                        className="rounded-xl border border-slate-200 bg-white p-2 text-slate-500 transition hover:bg-slate-100 hover:text-slate-800 active:scale-[0.97] dark:border-slate-700 dark:bg-slate-800 dark:text-slate-400 dark:hover:bg-slate-700 dark:hover:text-white"
                    >
                        <X className="h-4 w-4" />
                    </button>
                </div>

                {/* Order Metadata Strip */}
                <div className="grid grid-cols-1 gap-3 border-b border-slate-200 bg-white px-5 py-3.5 sm:grid-cols-2 lg:grid-cols-12 dark:border-slate-800 dark:bg-slate-950">
                    <div className={isPurchase ? 'lg:col-span-4' : 'lg:col-span-4'}>
                        <PartnerSelector
                            mode={isPurchase ? 'supplier' : 'customer'}
                            items={partners}
                            value={partnerId}
                            onChange={onPartnerChange}
                            accent={accent}
                        />
                    </div>

                    <div className="lg:col-span-3">
                        <label className="mb-1 block text-xs font-semibold text-slate-700 dark:text-slate-300">
                            Warehouse *
                        </label>
                        <div className="relative">
                            <Warehouse className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
                            <select
                                required
                                value={warehouseId}
                                onChange={(e) => onWarehouseChange(e.target.value)}
                                aria-label="Warehouse"
                                className="w-full rounded-xl border border-slate-300 bg-white py-2.5 pl-9 pr-3 text-xs font-medium text-slate-900 focus:border-blue-500 focus:outline-none dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100"
                            >
                                <option value="">Select Warehouse</option>
                                {warehouses.map((w) => (
                                    <option key={w.id} value={w.id}>
                                        {w.name}{w.city ? ` (${w.city})` : ''}
                                    </option>
                                ))}
                            </select>
                        </div>
                    </div>

                    <div className={isPurchase ? 'lg:col-span-2' : 'lg:col-span-2'}>
                        <label className="mb-1 block text-xs font-semibold text-slate-700 dark:text-slate-300">
                            Order Date *
                        </label>
                        <div className="relative">
                            <Calendar className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
                            <input
                                type="date"
                                required
                                value={orderDate}
                                onChange={(e) => onOrderDateChange(e.target.value)}
                                className="w-full rounded-xl border border-slate-300 bg-white py-2.5 pl-9 pr-2.5 text-xs text-slate-900 focus:border-blue-500 focus:outline-none dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100"
                            />
                        </div>
                    </div>

                    {isPurchase && (
                        <div className="lg:col-span-3">
                            <label className="mb-1 block text-xs font-semibold text-slate-700 dark:text-slate-300">
                                Expected Delivery
                            </label>
                            <input
                                type="date"
                                value={expectedDate}
                                onChange={(e) => onExpectedDateChange(e.target.value)}
                                className="w-full rounded-xl border border-slate-300 bg-white px-3 py-2.5 text-xs text-slate-900 focus:border-blue-500 focus:outline-none dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100"
                            />
                        </div>
                    )}

                    {!isPurchase && (
                        <div className="lg:col-span-3">
                            <label className="mb-1 block text-xs font-semibold text-slate-700 dark:text-slate-300">
                                Order Notes
                            </label>
                            <div className="relative">
                                <FileText className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
                                <input
                                    type="text"
                                    value={notes}
                                    onChange={(e) => onNotesChange(e.target.value)}
                                    placeholder="Customer PO, delivery instructions..."
                                    className="w-full rounded-xl border border-slate-300 bg-white py-2.5 pl-9 pr-3 text-xs text-slate-900 focus:border-violet-500 focus:outline-none dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100"
                                />
                            </div>
                        </div>
                    )}
                </div>

                {/* Split-Pane Main Workspace */}
                <div className="grid min-h-0 flex-1 grid-cols-1 overflow-hidden lg:grid-cols-12">
                    {/* Left: Product Discovery Catalog */}
                    <div className="flex min-h-0 flex-col border-b border-slate-200 p-4 lg:col-span-7 lg:border-b-0 lg:border-r dark:border-slate-800">
                        <ProductCatalogPicker
                            mode={mode}
                            products={catalogProducts}
                            warehouseId={warehouseId}
                            warehouseName={selectedWarehouse?.name || ''}
                            warehouseStockMap={warehouseStockMap}
                            loadingStock={loadingStock}
                            supplierPricesMap={supplierPricesMap}
                            addedQuantities={addedQuantities}
                            onAddProduct={handleAddProduct}
                        />
                    </div>

                    {/* Right: Order Lines & Review */}
                    <div className="flex min-h-0 flex-col bg-slate-50/70 lg:col-span-5 dark:bg-slate-900/40">
                        <div className="flex items-center justify-between border-b border-slate-200 px-4 py-3 dark:border-slate-800">
                            <div className="flex items-center gap-2">
                                <PackageCheck className="h-4 w-4 text-slate-600 dark:text-slate-300" />
                                <h3 className="text-xs font-bold uppercase tracking-wider text-slate-700 dark:text-slate-200">
                                    Order Lines
                                </h3>
                                <span className="rounded-full bg-slate-200 px-2 py-0.5 text-[11px] font-bold tabular-nums text-slate-700 dark:bg-slate-800 dark:text-slate-300">
                                    {activeLines.length} {activeLines.length === 1 ? 'item' : 'items'}
                                </span>
                            </div>
                            {activeLines.length > 0 && (
                                <button
                                    type="button"
                                    onClick={() => onLinesChange([])}
                                    className="text-xs font-semibold text-slate-500 transition hover:text-red-600 dark:text-slate-400 dark:hover:text-red-400"
                                >
                                    Clear all
                                </button>
                            )}
                        </div>

                        {/* Notes field for PO (since Expected Delivery took the metadata slot) */}
                        {isPurchase && (
                            <div className="border-b border-slate-200 bg-white/70 px-4 py-2.5 dark:border-slate-800 dark:bg-slate-900/70">
                                <input
                                    type="text"
                                    value={notes}
                                    onChange={(e) => onNotesChange(e.target.value)}
                                    placeholder="Optional notes or supplier reference..."
                                    className="w-full rounded-lg border border-slate-200 bg-white px-3 py-1.5 text-xs text-slate-900 placeholder:text-slate-400 focus:border-blue-500 focus:outline-none dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100"
                                />
                            </div>
                        )}

                        {stockShortageCount > 0 && (
                            <div className="mx-4 mt-3 flex items-start gap-2 rounded-xl border border-amber-300 bg-amber-50 px-3 py-2 text-xs text-amber-900 dark:border-amber-800/60 dark:bg-amber-950/40 dark:text-amber-200">
                                <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-amber-600 dark:text-amber-400" />
                                <span>
                                    {stockShortageCount} {stockShortageCount === 1 ? 'line exceeds' : 'lines exceed'} current on-hand stock in{' '}
                                    <strong>{selectedWarehouse?.name || 'selected warehouse'}</strong>. You can still save as Draft, but dispatch will require stock.
                                </span>
                            </div>
                        )}

                        {/* Cart Items */}
                        <div className="flex-1 space-y-2.5 overflow-y-auto p-4">
                            {activeLines.length === 0 ? (
                                <div className="flex h-full min-h-[180px] flex-col items-center justify-center rounded-2xl border border-dashed border-slate-300 bg-white/60 p-6 text-center dark:border-slate-700 dark:bg-slate-900/40">
                                    <ShoppingCart className="mb-2 h-8 w-8 text-slate-300 dark:text-slate-600" />
                                    <p className="text-sm font-semibold text-slate-700 dark:text-slate-300">
                                        No products added yet
                                    </p>
                                    <p className="mt-1 max-w-xs text-xs text-slate-500 dark:text-slate-400">
                                        Search by name, SKU, or barcode on the left and click <strong>Add</strong> to build your order.
                                    </p>
                                </div>
                            ) : (
                                activeLines.map((line, index) => {
                                    const product = productLookup.get(line.productId);
                                    const qty = parseInt(line.quantityOrdered, 10) || 0;
                                    const unit = parseFloat(line[priceField]) || 0;
                                    const lineTotal = qty * unit;
                                    const onHand = warehouseId ? (warehouseStockMap[line.productId] ?? 0) : null;
                                    const exceedsStock = !isPurchase && onHand !== null && qty > onHand;

                                    return (
                                        <div
                                            key={line.productId}
                                            className={`rounded-xl border bg-white p-3 shadow-xs transition dark:bg-slate-900 ${
                                                exceedsStock
                                                    ? 'border-amber-300 dark:border-amber-700/70'
                                                    : 'border-slate-200 dark:border-slate-800'
                                            }`}
                                        >
                                            <div className="flex items-start justify-between gap-2">
                                                <div className="min-w-0">
                                                    <div className="flex items-center gap-1.5">
                                                        <span className="text-[11px] font-bold text-slate-400">
                                                            #{index + 1}
                                                        </span>
                                                        <span className="truncate text-xs font-bold text-slate-900 dark:text-white">
                                                            {product?.name || 'Selected Product'}
                                                        </span>
                                                    </div>
                                                    <div className="mt-0.5 flex flex-wrap items-center gap-2 text-[11px] text-slate-500 dark:text-slate-400">
                                                        <span className="font-mono">{product?.sku || product?.SKU || '—'}</span>
                                                        {onHand !== null && (
                                                            <span
                                                                className={`rounded-md px-1.5 py-0.5 font-semibold tabular-nums ${
                                                                    onHand === 0
                                                                        ? 'bg-red-50 text-red-700 dark:bg-red-950/50 dark:text-red-300'
                                                                        : 'bg-emerald-50 text-emerald-700 dark:bg-emerald-950/50 dark:text-emerald-300'
                                                                }`}
                                                            >
                                                                On hand: {onHand}
                                                            </span>
                                                        )}
                                                    </div>
                                                </div>
                                                <button
                                                    type="button"
                                                    onClick={() => handleRemoveLine(index)}
                                                    aria-label={`Remove ${product?.name || 'line'}`}
                                                    className="rounded-lg p-1 text-slate-400 transition hover:bg-red-50 hover:text-red-600 dark:hover:bg-red-950/40 dark:hover:text-red-400"
                                                >
                                                    <Trash2 className="h-4 w-4" />
                                                </button>
                                            </div>

                                            <div className="mt-2.5 flex items-center justify-between gap-2">
                                                {/* Quantity Stepper */}
                                                <div className="flex items-center rounded-lg border border-slate-200 bg-slate-50 dark:border-slate-700 dark:bg-slate-800">
                                                    <button
                                                        type="button"
                                                        onClick={() => handleUpdateLine(index, 'quantityOrdered', Math.max(1, qty - 1))}
                                                        aria-label="Decrease quantity"
                                                        className="px-2 py-1.5 text-slate-600 transition hover:text-slate-900 active:scale-[0.95] dark:text-slate-300 dark:hover:text-white"
                                                    >
                                                        <Minus className="h-3.5 w-3.5" />
                                                    </button>
                                                    <input
                                                        type="number"
                                                        min="1"
                                                        step="1"
                                                        required
                                                        aria-label="Quantity"
                                                        value={line.quantityOrdered}
                                                        onChange={(e) => {
                                                            const val = e.target.value;
                                                            if (val === '') {
                                                                handleUpdateLine(index, 'quantityOrdered', '');
                                                            } else {
                                                                const parsed = parseInt(val, 10);
                                                                handleUpdateLine(
                                                                    index,
                                                                    'quantityOrdered',
                                                                    Number.isNaN(parsed) ? '' : Math.max(1, parsed)
                                                                );
                                                            }
                                                        }}
                                                        className="w-12 bg-transparent text-center font-mono text-xs font-bold tabular-nums text-slate-900 focus:outline-none dark:text-white"
                                                    />
                                                    <button
                                                        type="button"
                                                        onClick={() => handleUpdateLine(index, 'quantityOrdered', qty + 1)}
                                                        aria-label="Increase quantity"
                                                        className="px-2 py-1.5 text-slate-600 transition hover:text-slate-900 active:scale-[0.95] dark:text-slate-300 dark:hover:text-white"
                                                    >
                                                        <Plus className="h-3.5 w-3.5" />
                                                    </button>
                                                </div>

                                                {/* Unit Cost / Price */}
                                                <div className="flex items-center gap-1">
                                                    <span className="text-[11px] font-medium text-slate-400">
                                                        {isPurchase ? 'Cost' : 'Price'}
                                                    </span>
                                                    <div className="relative w-24">
                                                        <span className="pointer-events-none absolute left-2 top-1/2 -translate-y-1/2 text-xs text-slate-400">
                                                            $
                                                        </span>
                                                        <input
                                                            type="number"
                                                            min="0"
                                                            step="0.01"
                                                            required
                                                            aria-label={isPurchase ? 'Unit Cost' : 'Unit Price'}
                                                            value={line[priceField]}
                                                            onChange={(e) => handleUpdateLine(index, priceField, e.target.value)}
                                                            className="w-full rounded-lg border border-slate-200 bg-white py-1.5 pl-5 pr-2 text-right font-mono text-xs font-semibold tabular-nums text-slate-900 focus:border-blue-500 focus:outline-none dark:border-slate-700 dark:bg-slate-950 dark:text-white"
                                                        />
                                                    </div>
                                                </div>

                                                {/* Line Total */}
                                                <div className="min-w-[74px] text-right font-mono text-xs font-bold tabular-nums text-slate-900 dark:text-white">
                                                    {formatCurrency(lineTotal)}
                                                </div>
                                            </div>

                                            {exceedsStock && (
                                                <p className="mt-1.5 text-[11px] font-medium text-amber-700 dark:text-amber-300">
                                                    Exceeds warehouse stock by {qty - onHand} unit{qty - onHand === 1 ? '' : 's'}
                                                </p>
                                            )}
                                        </div>
                                    );
                                })
                            )}
                        </div>

                        {/* Validation / Status Feedback + Sticky Footer */}
                        <div className="border-t border-slate-200 bg-white p-4 dark:border-slate-800 dark:bg-slate-950">
                            {error && (
                                <div className="mb-3 rounded-xl border border-red-200 bg-red-50 px-3 py-2 text-xs font-medium text-red-700 dark:border-red-900/60 dark:bg-red-950/40 dark:text-red-300">
                                    {error}
                                </div>
                            )}
                            {success && (
                                <div className="mb-3 rounded-xl border border-emerald-200 bg-emerald-50 px-3 py-2 text-xs font-medium text-emerald-700 dark:border-emerald-900/60 dark:bg-emerald-950/40 dark:text-emerald-300">
                                    {success}
                                </div>
                            )}

                            <div className="mb-3 flex items-baseline justify-between">
                                <span className="text-xs font-medium text-slate-500 dark:text-slate-400">
                                    Total ({totalUnits} {totalUnits === 1 ? 'unit' : 'units'})
                                </span>
                                <span
                                    className={`font-mono text-lg font-extrabold tabular-nums ${
                                        isPurchase
                                            ? 'text-blue-600 dark:text-blue-400'
                                            : 'text-violet-600 dark:text-violet-400'
                                    }`}
                                >
                                    {formatCurrency(grandTotal)}
                                </span>
                            </div>

                            <div className="flex items-center justify-end gap-2.5">
                                <button
                                    type="button"
                                    onClick={onClose}
                                    className="rounded-xl border border-slate-300 bg-white px-4 py-2.5 text-xs font-semibold text-slate-700 transition hover:bg-slate-50 active:scale-[0.97] dark:border-slate-700 dark:bg-slate-900 dark:text-slate-300 dark:hover:bg-slate-800"
                                >
                                    Cancel
                                </button>
                                <button
                                    type="submit"
                                    disabled={submitting || activeLines.length === 0 || !partnerId || !warehouseId}
                                    className={`inline-flex items-center gap-2 rounded-xl px-5 py-2.5 text-xs font-bold text-white shadow-sm transition active:scale-[0.97] disabled:cursor-not-allowed disabled:opacity-50 ${
                                        isPurchase
                                            ? 'bg-blue-600 hover:bg-blue-700'
                                            : 'bg-violet-600 hover:bg-violet-700'
                                    }`}
                                >
                                    {submitLabel}
                                </button>
                            </div>
                        </div>
                    </div>
                </div>
            </form>
        </div>
    );
}
