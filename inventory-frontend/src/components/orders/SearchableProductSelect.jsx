import { useEffect, useMemo, useRef, useState } from 'react';
import { Check, ChevronDown, Package, Search, X } from 'lucide-react';
import { formatCurrency } from '../../utils/formatUtils';

/**
 * Compact searchable product combobox for Draft order "Add Product Line" forms.
 */
export default function SearchableProductSelect({
    products = [],
    value = '',
    onChange,
    warehouseStockMap = null,
    priceField = 'sellingPrice', // 'costPrice' | 'sellingPrice'
    accent = 'blue' // 'blue' | 'violet'
}) {
    const [open, setOpen] = useState(false);
    const [query, setQuery] = useState('');
    const containerRef = useRef(null);
    const inputRef = useRef(null);

    const activeProducts = useMemo(
        () => products.filter((p) => p.isActive !== false),
        [products]
    );

    const selected = useMemo(
        () => activeProducts.find((p) => p.id === value) || products.find((p) => p.id === value) || null,
        [activeProducts, products, value]
    );

    const filtered = useMemo(() => {
        const q = query.trim().toLowerCase();
        if (!q) return activeProducts;
        return activeProducts.filter((p) =>
            (p.name || '').toLowerCase().includes(q)
            || (p.sku || p.SKU || '').toLowerCase().includes(q)
            || (p.barcode || '').toLowerCase().includes(q)
            || (p.categoryName || '').toLowerCase().includes(q)
        );
    }, [activeProducts, query]);

    useEffect(() => {
        if (!open) return;
        const timer = setTimeout(() => inputRef.current?.focus(), 30);
        const onOutside = (e) => {
            if (containerRef.current && !containerRef.current.contains(e.target)) setOpen(false);
        };
        const onKey = (e) => {
            if (e.key === 'Escape') setOpen(false);
        };
        document.addEventListener('mousedown', onOutside);
        document.addEventListener('keydown', onKey);
        return () => {
            clearTimeout(timer);
            document.removeEventListener('mousedown', onOutside);
            document.removeEventListener('keydown', onKey);
        };
    }, [open]);

    const focusClass = accent === 'violet'
        ? 'focus:border-violet-500 focus:ring-2 focus:ring-violet-500/20'
        : 'focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20';

    return (
        <div ref={containerRef} className="relative">
            <button
                type="button"
                onClick={() => setOpen((prev) => !prev)}
                className={`flex min-h-[44px] sm:min-h-0 w-full items-center justify-between gap-2 rounded-xl border border-slate-300 bg-white px-3 py-2 text-left text-sm sm:text-xs transition touch-manipulation dark:border-slate-700 dark:bg-slate-900 ${focusClass}`}
            >
                <div className="flex min-w-0 items-center gap-2">
                    <Package className="h-3.5 w-3.5 shrink-0 text-slate-400" />
                    {selected ? (
                        <span className="font-semibold text-slate-900 dark:text-white break-words whitespace-normal leading-snug">
                            {selected.name} ({selected.sku || selected.SKU})
                        </span>
                    ) : (
                        <span className="text-slate-400">Search product by name, SKU, or barcode...</span>
                    )}
                </div>
                <div className="flex shrink-0 items-center gap-1">
                    {selected && (
                        <span
                            role="button"
                            tabIndex={0}
                            aria-label="Clear product"
                            onClick={(e) => {
                                e.stopPropagation();
                                onChange('');
                            }}
                            onKeyDown={(e) => {
                                if (e.key === 'Enter' || e.key === ' ') {
                                    e.stopPropagation();
                                    onChange('');
                                }
                            }}
                            className="rounded p-0.5 text-slate-400 hover:bg-slate-100 hover:text-slate-600 dark:hover:bg-slate-800"
                        >
                            <X className="h-3.5 w-3.5" />
                        </span>
                    )}
                    <ChevronDown className={`h-3.5 w-3.5 text-slate-400 transition-transform ${open ? 'rotate-180' : ''}`} />
                </div>
            </button>

            {open && (
                <div className="absolute left-0 right-0 z-50 mt-1.5 overflow-hidden rounded-xl border border-slate-200 bg-white shadow-xl dark:border-slate-700 dark:bg-slate-900">
                    <div className="border-b border-slate-100 p-2 dark:border-slate-800">
                        <div className="relative">
                            <Search className="pointer-events-none absolute left-2.5 top-1/2 h-3.5 w-3.5 -translate-y-1/2 text-slate-400" />
                            <input
                                ref={inputRef}
                                type="text"
                                value={query}
                                onChange={(e) => setQuery(e.target.value)}
                                placeholder="Filter products..."
                                className="w-full min-h-[40px] sm:min-h-0 rounded-lg border border-slate-200 bg-slate-50 py-1.5 pl-8 pr-2.5 text-base sm:text-xs text-slate-900 focus:border-blue-500 focus:bg-white focus:outline-none dark:border-slate-700 dark:bg-slate-800 dark:text-slate-100"
                            />
                        </div>
                    </div>
                    <div className="max-h-[45dvh] sm:max-h-64 overflow-y-auto overscroll-contain p-1">
                        {filtered.length === 0 ? (
                            <p className="px-3 py-4 text-center text-xs text-slate-500">No matching products</p>
                        ) : (
                            filtered.map((p) => {
                                const isSelected = p.id === value;
                                const price = Number(p[priceField] ?? p.sellingPrice ?? p.costPrice ?? 0);
                                const stock = warehouseStockMap ? (warehouseStockMap[p.id] ?? 0) : null;

                                return (
                                    <button
                                        key={p.id}
                                        type="button"
                                        onClick={() => {
                                            onChange(p.id, p);
                                            setOpen(false);
                                            setQuery('');
                                        }}
                                        className={`flex min-h-[44px] sm:min-h-0 w-full items-start justify-between gap-2.5 rounded-lg px-2.5 py-2.5 sm:py-2 text-left text-xs transition touch-manipulation ${
                                            isSelected
                                                ? 'bg-blue-50 text-blue-900 dark:bg-blue-950/50 dark:text-blue-200'
                                                : 'text-slate-700 hover:bg-slate-100 dark:text-slate-200 dark:hover:bg-slate-800'
                                        }`}
                                    >
                                        <div className="min-w-0 flex-1">
                                            <div className="font-semibold break-words whitespace-normal leading-snug">{p.name}</div>
                                            <div className="truncate text-[11px] text-slate-500 dark:text-slate-400 mt-0.5">
                                                <span className="font-mono">{p.sku || p.SKU}</span>
                                                {p.categoryName ? ` · ${p.categoryName}` : ''}
                                            </div>
                                        </div>
                                        <div className="flex shrink-0 items-center gap-2 pt-0.5">
                                            {stock !== null && (
                                                <span className="rounded bg-slate-100 px-1.5 py-0.5 font-mono text-[10px] font-semibold text-slate-700 dark:bg-slate-800 dark:text-slate-300">
                                                    Stock: {stock}
                                                </span>
                                            )}
                                            <span className="font-mono text-[11px] font-bold text-slate-700 dark:text-slate-300">
                                                {formatCurrency(price)}
                                            </span>
                                            {isSelected && <Check className="h-3.5 w-3.5 text-blue-600" />}
                                        </div>
                                    </button>
                                );
                            })
                        )}
                    </div>
                </div>
            )}
        </div>
    );
}
