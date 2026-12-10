import { useMemo, useState } from 'react';
import { AlertTriangle, Check, Package, Plus, Search, X } from 'lucide-react';
import { formatCurrency } from '../../utils/formatUtils';

/**
 * Interactive product discovery catalog for Purchase & Sales Order creation.
 * Supports search (name, SKU, barcode, brand), category browsing, stock status filtering,
 * and live per-warehouse on-hand stock badges before adding a product to an order.
 */
export default function ProductCatalogPicker({
    mode = 'purchase', // 'purchase' | 'sales'
    products = [],
    warehouseId = '',
    warehouseName = '',
    warehouseStockMap = {},
    warehousePriceMap = {},
    loadingStock = false,
    supplierPricesMap = {}, // { [productId]: { price, isPreferred, leadTimeDays } }
    addedQuantities = {}, // { [productId]: number }
    onAddProduct
}) {
    const [search, setSearch] = useState('');
    const [categoryFilter, setCategoryFilter] = useState('All');
    const [stockFilter, setStockFilter] = useState('all'); // 'all' | 'in_stock' | 'zero_stock'

    const activeProducts = useMemo(
        () => products.filter((p) => p.isActive !== false),
        [products]
    );

    const categories = useMemo(() => {
        const counts = new Map();
        for (const p of activeProducts) {
            const cat = p.categoryName || 'Uncategorized';
            counts.set(cat, (counts.get(cat) || 0) + 1);
        }
        return [
            { name: 'All', count: activeProducts.length },
            ...[...counts.entries()]
                .sort((a, b) => a[0].localeCompare(b[0]))
                .map(([name, count]) => ({ name, count }))
        ];
    }, [activeProducts]);

    const filteredProducts = useMemo(() => {
        const q = search.trim().toLowerCase();
        return activeProducts.filter((p) => {
            const cat = p.categoryName || 'Uncategorized';
            if (categoryFilter !== 'All' && cat !== categoryFilter) return false;

            const stock = warehouseStockMap[p.id] ?? 0;
            if (stockFilter === 'in_stock' && stock <= 0) return false;
            if (stockFilter === 'zero_stock' && stock > 0) return false;

            if (!q) return true;
            return (
                (p.name || '').toLowerCase().includes(q)
                || (p.sku || p.SKU || '').toLowerCase().includes(q)
                || (p.barcode || '').toLowerCase().includes(q)
                || (p.brandName || '').toLowerCase().includes(q)
                || cat.toLowerCase().includes(q)
            );
        });
    }, [activeProducts, categoryFilter, search, stockFilter, warehouseStockMap]);

    const isSales = mode === 'sales';

    return (
        <div className="flex flex-col rounded-xl border border-slate-200 bg-slate-50/60 dark:border-slate-700 dark:bg-slate-900/60">
            {/* Search & Filters Header */}
            <div className="space-y-3 border-b border-slate-200 p-3.5 dark:border-slate-700">
                <div className="flex flex-wrap items-center justify-between gap-2">
                    <h3 className="text-xs font-bold uppercase tracking-wider text-slate-700 dark:text-slate-300">
                        Product Catalog
                    </h3>
                    {warehouseId ? (
                        <span className="text-[11px] font-medium text-slate-500 dark:text-slate-400">
                            {loadingStock ? 'Refreshing warehouse stock…' : `Stock shown for ${warehouseName || 'selected warehouse'}`}
                        </span>
                    ) : (
                        <span className="text-[11px] font-medium text-amber-700 dark:text-amber-300">
                            Select a warehouse to see on-hand stock
                        </span>
                    )}
                </div>

                {/* Search Box */}
                <div className="relative">
                    <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
                    <input
                        type="text"
                        value={search}
                        onChange={(e) => setSearch(e.target.value)}
                        placeholder="Search by product name, SKU, barcode, or brand…"
                        className="w-full min-h-[44px] sm:min-h-0 rounded-lg border border-slate-300 bg-white py-2 pl-9 pr-9 text-base sm:text-xs text-slate-900 placeholder-slate-400 focus:border-blue-500 focus:outline-none dark:border-slate-700 dark:bg-slate-800 dark:text-slate-100"
                    />
                    {search && (
                        <button
                            type="button"
                            aria-label="Clear product search"
                            onClick={() => setSearch('')}
                            className="absolute right-2 top-1/2 -translate-y-1/2 rounded p-1.5 text-slate-400 hover:text-slate-600 dark:hover:text-slate-200"
                        >
                            <X className="h-3.5 w-3.5" />
                        </button>
                    )}
                </div>

                {/* Category Pills */}
                <div className="flex items-center gap-1.5 overflow-x-auto pb-1">
                    {categories.map((cat) => {
                        const active = categoryFilter === cat.name;
                        return (
                            <button
                                key={cat.name}
                                type="button"
                                onClick={() => setCategoryFilter(cat.name)}
                                className={`inline-flex min-h-[36px] sm:min-h-0 shrink-0 items-center gap-1.5 rounded-lg px-2.5 py-1 text-xs font-medium transition touch-manipulation ${
                                    active
                                        ? isSales
                                            ? 'bg-violet-600 text-white'
                                            : 'bg-blue-600 text-white'
                                        : 'border border-slate-200 bg-white text-slate-600 hover:bg-slate-100 dark:border-slate-700 dark:bg-slate-800 dark:text-slate-300 dark:hover:bg-slate-700'
                                }`}
                            >
                                <span>{cat.name}</span>
                                <span className={`rounded-full px-1.5 text-[10px] tabular-nums ${active ? 'bg-white/20 text-white' : 'bg-slate-100 text-slate-500 dark:bg-slate-700 dark:text-slate-400'}`}>
                                    {cat.count}
                                </span>
                            </button>
                        );
                    })}
                </div>

                {/* Stock Availability Filter */}
                <div className="flex items-center gap-1.5 text-[11px] flex-wrap">
                    <span className="font-medium text-slate-500 dark:text-slate-400">Stock:</span>
                    {[
                        { id: 'all', label: 'All' },
                        { id: 'in_stock', label: 'In stock' },
                        { id: 'zero_stock', label: 'Zero stock' }
                    ].map((opt) => (
                        <button
                            key={opt.id}
                            type="button"
                            onClick={() => setStockFilter(opt.id)}
                            className={`min-h-[32px] sm:min-h-0 rounded-md px-2.5 py-1 sm:px-2 sm:py-0.5 font-semibold transition touch-manipulation ${
                                stockFilter === opt.id
                                    ? 'bg-slate-800 text-white dark:bg-slate-200 dark:text-slate-900'
                                    : 'bg-white text-slate-600 hover:bg-slate-100 dark:bg-slate-800 dark:text-slate-300'
                            }`}
                        >
                            {opt.label}
                        </button>
                    ))}
                </div>
            </div>

            {/* Product List */}
            <div className="lg:max-h-[340px] divide-y divide-slate-200/80 lg:overflow-y-auto overscroll-contain dark:divide-slate-800">
                {filteredProducts.length === 0 ? (
                    <div className="p-8 text-center text-xs text-slate-500 dark:text-slate-400">
                        No products match your search or category filter.
                    </div>
                ) : (
                    filteredProducts.map((p) => {
                        const onHand = warehouseStockMap[p.id] ?? 0;
                        const addedQty = addedQuantities[p.id] || 0;
                        const isAdded = addedQty > 0;
                        const supplierMeta = supplierPricesMap[p.id];
                        const defaultSellPrice = p.defaultSellingPrice ?? p.DefaultSellingPrice ?? (p.sellingPrice > 0 ? p.sellingPrice : 0);
                        const displayPrice = isSales
                            ? defaultSellPrice
                            : (supplierMeta?.price ?? defaultSellPrice ?? 0);
                        const isZeroStock = warehouseId && onHand <= 0;
                        const exceedsStock = isSales && warehouseId && addedQty > onHand;

                        return (
                            <div
                                key={p.id}
                                className={`flex items-center justify-between gap-3 p-3 transition ${
                                    isAdded
                                        ? 'bg-blue-50/40 dark:bg-blue-950/20'
                                        : 'bg-white hover:bg-slate-50 dark:bg-slate-900 dark:hover:bg-slate-800/60'
                                }`}
                            >
                                <div className="flex min-w-0 items-start gap-2.5">
                                    <div className="mt-0.5 flex h-8 w-8 shrink-0 items-center justify-center rounded-lg border border-slate-200 bg-slate-100 text-slate-600 dark:border-slate-700 dark:bg-slate-800 dark:text-slate-300">
                                        <Package className="h-4 w-4" />
                                    </div>
                                    <div className="min-w-0">
                                        <div className="flex flex-wrap items-center gap-1.5">
                                            <p className="truncate text-xs font-semibold text-slate-900 dark:text-slate-100">
                                                {p.name}
                                            </p>
                                            {supplierMeta?.isPreferred && !isSales && (
                                                <span className="rounded bg-emerald-50 px-1.5 py-0.5 text-[10px] font-semibold text-emerald-700 dark:bg-emerald-950/50 dark:text-emerald-300">
                                                    Preferred
                                                </span>
                                            )}
                                        </div>
                                        <div className="mt-0.5 flex flex-wrap items-center gap-2 text-[11px] text-slate-500 dark:text-slate-400">
                                            <span className="font-mono font-medium">{p.sku || p.SKU}</span>
                                            <span>·</span>
                                            <span>{p.categoryName || 'Uncategorized'}</span>
                                            {p.brandName && (
                                                <>
                                                    <span>·</span>
                                                    <span>{p.brandName}</span>
                                                </>
                                            )}
                                        </div>
                                        <div className="mt-1.5 flex flex-wrap items-center gap-2">
                                            {warehouseId ? (
                                                <span className={`inline-flex items-center gap-1 rounded-md border px-1.5 py-0.5 font-mono text-[11px] font-semibold tabular-nums ${
                                                    onHand > 0
                                                        ? 'border-emerald-200 bg-emerald-50 text-emerald-700 dark:border-emerald-800/60 dark:bg-emerald-950/40 dark:text-emerald-300'
                                                        : 'border-rose-200 bg-rose-50 text-rose-700 dark:border-rose-800/60 dark:bg-rose-950/40 dark:text-rose-300'
                                                }`}>
                                                    On hand: {onHand} {p.unitOfMeasureName || 'units'}
                                                </span>
                                            ) : (
                                                <span className="text-[11px] text-slate-400">Stock: —</span>
                                            )}
                                            <span className="font-mono text-[11px] font-semibold text-slate-700 dark:text-slate-300 tabular-nums">
                                                {displayPrice > 0
                                                    ? `${isSales ? 'Default selling price: ' : 'Supplier price: '}${formatCurrency(displayPrice)}`
                                                    : (isSales ? 'Default selling price not set' : 'Supplier price not recorded')}
                                            </span>
                                            {exceedsStock && (
                                                <span className="inline-flex items-center gap-1 text-[11px] font-semibold text-amber-700 dark:text-amber-300">
                                                    <AlertTriangle className="h-3 w-3" /> Exceeds on-hand
                                                </span>
                                            )}
                                            {isSales && isZeroStock && !exceedsStock && (
                                                <span className="text-[11px] font-medium text-rose-600 dark:text-rose-400">
                                                    Zero stock
                                                </span>
                                            )}
                                        </div>
                                    </div>
                                </div>

                                <button
                                    type="button"
                                    onClick={() => onAddProduct(p)}
                                    className={`inline-flex min-h-[44px] sm:min-h-0 shrink-0 items-center gap-1 rounded-lg px-3 py-2 sm:px-2.5 sm:py-1.5 text-xs font-semibold transition active:scale-[0.97] touch-manipulation ${
                                        isAdded
                                            ? 'border border-emerald-300 bg-emerald-50 text-emerald-800 hover:bg-emerald-100 dark:border-emerald-700 dark:bg-emerald-950/50 dark:text-emerald-300'
                                            : isSales
                                            ? 'bg-violet-600 text-white hover:bg-violet-700'
                                            : 'bg-blue-600 text-white hover:bg-blue-700'
                                    }`}
                                >
                                    {isAdded ? (
                                        <>
                                            <Check className="h-3.5 w-3.5" />
                                            <span>Added ({addedQty})</span>
                                        </>
                                    ) : (
                                        <>
                                            <Plus className="h-3.5 w-3.5" />
                                            <span>Add</span>
                                        </>
                                    )}
                                </button>
                            </div>
                        );
                    })
                )}
            </div>
        </div>
    );
}
