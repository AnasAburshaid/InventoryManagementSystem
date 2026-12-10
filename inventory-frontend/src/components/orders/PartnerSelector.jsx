import { useEffect, useMemo, useRef, useState } from 'react';
import { Building2, Check, ChevronDown, Mail, Phone, Search, Truck, Users, X } from 'lucide-react';

/**
 * Searchable partner (Supplier or Customer) selector replacing basic <select> dropdowns.
 * Displays contact metadata and active status to help operators pick the right counterparty.
 */
export default function PartnerSelector({
    mode = 'supplier', // 'supplier' | 'customer'
    items = [],
    value = '',
    onChange,
    accent = 'blue', // 'blue' | 'violet'
    required = true
}) {
    const [open, setOpen] = useState(false);
    const [query, setQuery] = useState('');
    const containerRef = useRef(null);
    const searchInputRef = useRef(null);

    const isSupplier = mode === 'supplier';
    const Icon = isSupplier ? Truck : Users;
    const label = isSupplier ? 'Supplier' : 'Customer';

    const activeItems = useMemo(
        () => items.filter((item) => item.isActive !== false),
        [items]
    );

    const selected = useMemo(
        () => activeItems.find((item) => item.id === value) || items.find((item) => item.id === value) || null,
        [activeItems, items, value]
    );

    const filtered = useMemo(() => {
        const q = query.trim().toLowerCase();
        if (!q) return activeItems;
        return activeItems.filter((item) =>
            (item.name || '').toLowerCase().includes(q)
            || (item.email || '').toLowerCase().includes(q)
            || (item.phone || '').toLowerCase().includes(q)
            || (item.contactPerson || '').toLowerCase().includes(q)
        );
    }, [activeItems, query]);

    useEffect(() => {
        if (!open) return;
        const timer = window.innerWidth >= 640 ? setTimeout(() => searchInputRef.current?.focus(), 30) : null;
        const handleOutside = (event) => {
            if (containerRef.current && !containerRef.current.contains(event.target)) {
                setOpen(false);
            }
        };
        const handleKey = (event) => {
            if (event.key === 'Escape') setOpen(false);
        };
        document.addEventListener('mousedown', handleOutside);
        document.addEventListener('keydown', handleKey);
        return () => {
            if (timer) clearTimeout(timer);
            document.removeEventListener('mousedown', handleOutside);
            document.removeEventListener('keydown', handleKey);
        };
    }, [open]);

    const ringClass = accent === 'violet'
        ? 'focus-within:border-violet-500 focus-within:ring-2 focus-within:ring-violet-500/20'
        : 'focus-within:border-blue-500 focus-within:ring-2 focus-within:ring-blue-500/20';

    const selectedBadgeClass = accent === 'violet'
        ? 'bg-violet-50 text-violet-700 border-violet-200 dark:bg-violet-950/50 dark:text-violet-300 dark:border-violet-800/60'
        : 'bg-blue-50 text-blue-700 border-blue-200 dark:bg-blue-950/50 dark:text-blue-300 dark:border-blue-800/60';

    return (
        <div ref={containerRef} className="relative">
            <label className="mb-1.5 flex items-center justify-between text-xs font-semibold text-slate-700 dark:text-slate-300">
                <span>
                    {label} {required && <span className="text-rose-500">*</span>}
                </span>
                <span className="text-[11px] font-normal text-slate-500 dark:text-slate-400">
                    {activeItems.length} active
                </span>
            </label>

            <button
                type="button"
                aria-haspopup="listbox"
                aria-expanded={open}
                onClick={() => setOpen((prev) => !prev)}
                className={`flex min-h-[44px] w-full items-center justify-between gap-3 rounded-xl border border-slate-300 bg-white px-3.5 py-2.5 text-left transition active:scale-[0.99] touch-manipulation dark:border-slate-700 dark:bg-slate-900 ${ringClass}`}
            >
                <div className="flex min-w-0 items-center gap-3">
                    <div className={`flex h-9 w-9 shrink-0 items-center justify-center rounded-lg border ${selected ? selectedBadgeClass : 'border-slate-200 bg-slate-100 text-slate-500 dark:border-slate-700 dark:bg-slate-800 dark:text-slate-400'}`}>
                        <Icon className="h-4 w-4" aria-hidden="true" />
                    </div>
                    {selected ? (
                        <div className="min-w-0">
                            <p className="truncate text-sm font-semibold text-slate-900 dark:text-slate-100">
                                {selected.name}
                            </p>
                            <p className="truncate text-xs text-slate-500 dark:text-slate-400">
                                {[selected.email, selected.phone].filter(Boolean).join(' · ') || 'Active account'}
                            </p>
                        </div>
                    ) : (
                        <div className="min-w-0">
                            <p className="text-sm text-slate-500 dark:text-slate-400">
                                Search and select {label.toLowerCase()}…
                            </p>
                        </div>
                    )}
                </div>

                <div className="flex shrink-0 items-center gap-1">
                    {selected && (
                        <span
                            role="button"
                            tabIndex={0}
                            aria-label={`Clear ${label.toLowerCase()}`}
                            onClick={(e) => {
                                e.stopPropagation();
                                onChange('');
                            }}
                            onKeyDown={(e) => {
                                if (e.key === 'Enter' || e.key === ' ') {
                                    e.preventDefault();
                                    e.stopPropagation();
                                    onChange('');
                                }
                            }}
                            className="rounded-md p-1 text-slate-400 hover:bg-slate-100 hover:text-slate-600 dark:hover:bg-slate-800 dark:hover:text-slate-200"
                        >
                            <X className="h-3.5 w-3.5" />
                        </span>
                    )}
                    <ChevronDown className={`h-4 w-4 text-slate-400 transition-transform duration-150 ${open ? 'rotate-180' : ''}`} />
                </div>
            </button>

            {open && (
                <div className="absolute left-0 right-0 z-30 mt-1.5 overflow-hidden rounded-xl border border-slate-200 bg-white shadow-xl dark:border-slate-700 dark:bg-slate-900">
                    <div className="border-b border-slate-100 p-2.5 dark:border-slate-800">
                        <div className="relative">
                            <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
                            <input
                                ref={searchInputRef}
                                type="text"
                                value={query}
                                onChange={(e) => setQuery(e.target.value)}
                                placeholder={`Search ${label.toLowerCase()} by name, email, or phone…`}
                                className="w-full min-h-[44px] sm:min-h-0 rounded-lg border border-slate-200 bg-slate-50 py-2 pl-9 pr-3 text-base sm:text-xs text-slate-900 placeholder-slate-400 focus:border-blue-500 focus:bg-white focus:outline-none dark:border-slate-700 dark:bg-slate-800 dark:text-slate-100"
                            />
                        </div>
                    </div>

                    <ul role="listbox" className="max-h-60 divide-y divide-slate-100 overflow-y-auto overscroll-contain dark:divide-slate-800">
                        {filtered.length === 0 ? (
                            <li className="px-4 py-6 text-center text-xs text-slate-500 dark:text-slate-400">
                                No matching {label.toLowerCase()}s found.
                            </li>
                        ) : (
                            filtered.map((item) => {
                                const isSelected = item.id === value;
                                return (
                                    <li key={item.id}>
                                        <button
                                            type="button"
                                            role="option"
                                            aria-selected={isSelected}
                                            onClick={() => {
                                                onChange(item.id);
                                                setOpen(false);
                                                setQuery('');
                                            }}
                                            className={`flex min-h-[48px] w-full items-center justify-between gap-3 px-3.5 py-2.5 text-left transition hover:bg-slate-50 dark:hover:bg-slate-800/80 touch-manipulation ${
                                                isSelected ? 'bg-slate-50 dark:bg-slate-800/60' : ''
                                            }`}
                                        >
                                            <div className="min-w-0">
                                                <div className="flex items-center gap-2">
                                                    <span className="truncate text-xs font-semibold text-slate-900 dark:text-slate-100">
                                                        {item.name}
                                                    </span>
                                                    {isSupplier && item.canSupplyAllCategories && (
                                                        <span className="inline-flex items-center gap-0.5 rounded bg-emerald-50 px-1.5 py-0.5 text-[10px] font-medium text-emerald-700 dark:bg-emerald-950/50 dark:text-emerald-300">
                                                            <Building2 className="h-2.5 w-2.5" /> Full catalog
                                                        </span>
                                                    )}
                                                </div>
                                                <div className="mt-0.5 flex flex-wrap items-center gap-3 text-[11px] text-slate-500 dark:text-slate-400">
                                                    {item.email && (
                                                        <span className="inline-flex items-center gap-1 truncate">
                                                            <Mail className="h-3 w-3" /> {item.email}
                                                        </span>
                                                    )}
                                                    {item.phone && (
                                                        <span className="inline-flex items-center gap-1">
                                                            <Phone className="h-3 w-3" /> {item.phone}
                                                        </span>
                                                    )}
                                                </div>
                                            </div>
                                            {isSelected && (
                                                <Check className={`h-4 w-4 shrink-0 ${accent === 'violet' ? 'text-violet-600' : 'text-blue-600'}`} />
                                            )}
                                        </button>
                                    </li>
                                );
                            })
                        )}
                    </ul>
                </div>
            )}
        </div>
    );
}
