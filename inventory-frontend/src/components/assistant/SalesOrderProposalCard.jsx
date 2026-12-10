import { useEffect, useRef, useState } from 'react';
import { ShoppingCart } from 'lucide-react';
import assistantService from '../../services/assistantService';

const money = new Intl.NumberFormat(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 });
const number = new Intl.NumberFormat(undefined, { maximumFractionDigits: 3 });
const amount = value => value == null ? '—' : money.format(value);
const units = value => value == null ? 'Unknown' : number.format(value);
const blankCustomer = '00000000-0000-0000-0000-000000000000';
const control = 'min-w-0 min-h-[44px] w-full rounded border border-slate-300 bg-white p-2 text-base sm:text-sm dark:border-slate-600 dark:bg-slate-900';
const secondary = 'min-h-[44px] rounded-lg border border-slate-300 px-3 py-2 text-sm font-semibold hover:bg-slate-50 disabled:opacity-50 dark:border-slate-600 dark:hover:bg-slate-700 touch-manipulation';
const primary = 'min-h-[44px] rounded-lg bg-violet-700 px-3 py-2 text-sm font-semibold text-white hover:bg-violet-800 disabled:opacity-50 touch-manipulation';

export default function SalesOrderProposalCard({
    initialProposal,
    initialReceipt = null,
    initialCancelled = false,
    onDraftCreated,
    onProposalUpdated,
    onProposalCancelled
}) {
    const [localProposal, setProposal] = useState(null);
    const [edit, setEdit] = useState(null);
    const [localReceipt, setReceipt] = useState(null);
    const [localCancelled, setCancelled] = useState(false);
    const [pending, setPending] = useState('');
    const [error, setError] = useState(null);
    const [expired, setExpired] = useState(false);
    const inflight = useRef(false);

    const proposal = localProposal ?? initialProposal;
    const receipt = localReceipt ?? initialReceipt;
    const cancelled = localCancelled || initialCancelled;

    useEffect(() => {
        const remaining = new Date(proposal.expiresAt).getTime() - Date.now();
        const timer = setTimeout(() => setExpired(true), Math.max(0, remaining));
        return () => clearTimeout(timer);
    }, [proposal.expiresAt]);

    async function act(action) {
        if (inflight.current) return;
        inflight.current = true;
        setPending(action);
        setError(null);
        try {
            const result = await assistantService.actOnSalesOrderProposal(
                proposal,
                action,
                edit && action === 'edit'
                    ? {
                        customerId: edit.customerId,
                        lines: edit.lines.map(line => ({
                            productId: line.productId,
                            quantity: line.quantity === '' ? null : parseInt(line.quantity, 10),
                            unitPrice: line.unitPrice === '' ? null : line.unitPrice
                        }))
                    }
                    : undefined
            );
            if (action === 'edit') {
                setProposal(result.proposal);
                onProposalUpdated?.(result.proposal);
                setExpired(false);
                setEdit(null);
            } else if (action === 'approve') {
                setReceipt(result.salesOrder);
                onDraftCreated?.(result.salesOrder);
            } else {
                setCancelled(true);
                onProposalCancelled?.(proposal.id);
            }
        } catch (err) {
            const response = err.response;
            setError({
                message: response?.data?.message || (response?.status === 403
                    ? 'You do not have permission to use this sales order proposal.'
                    : 'The request could not be completed. Try again.'),
                retryAction: !response || response.status >= 500 ? action : null,
                obsolete: response?.data?.status === 'stale' || response?.status === 410 || response?.status === 403
            });
        } finally {
            inflight.current = false;
            setPending('');
        }
    }

    function beginEdit() {
        setError(null);
        setEdit({
            customerId: proposal.customerId,
            lines: proposal.lines.map(line => ({
                productId: line.productId,
                quantity: line.quantityText ?? '',
                unitPrice: line.unitPriceText ?? ''
            }))
        });
    }

    const activeLines = edit ? edit.lines : proposal.lines;
    const customerMissing = (edit ? edit.customerId : proposal.customerId) === blankCustomer;
    const valid = activeLines.every(line =>
        Number(line.quantity) > 0 && Number.isInteger(Number(line.quantity))
        && line.unitPrice !== '' && Number(line.unitPrice) >= 0);
    const busy = pending !== '';
    const locked = busy || expired || error?.obsolete;

    if (receipt) {
        return (
            <div className="mt-3 rounded-xl border border-emerald-200 bg-emerald-50 p-4 text-sm text-emerald-950 dark:border-emerald-900/60 dark:bg-emerald-950/30 dark:text-emerald-100">
                <p className="font-bold">Draft sales order created: {receipt.salesOrderNumber}</p>
                <p className="mt-1">
                    {receipt.warehouseName} · {receipt.customerName} · {amount(receipt.totalAmount)} · Status: {receipt.status}
                </p>
                <p className="mt-1 text-xs opacity-80">Stock has not been deducted. Confirm and dispatch in Sales Orders.</p>
            </div>
        );
    }

    if (cancelled) {
        return (
            <div className="mt-3 rounded-xl border border-slate-200 bg-slate-50 p-4 text-sm text-slate-600 dark:border-slate-700 dark:bg-slate-800/60 dark:text-slate-300">
                Sales order proposal cancelled. No draft order was created.
            </div>
        );
    }

    return (
        <section className="mt-3 rounded-xl border border-slate-200 bg-white p-4 text-sm text-slate-800 shadow-2xs dark:border-slate-700 dark:bg-slate-800 dark:text-slate-100">
            <div className="flex flex-wrap items-center justify-between gap-2 border-b border-slate-200 pb-3 dark:border-slate-700">
                <div className="flex items-center gap-2 font-bold">
                    <ShoppingCart className="h-4 w-4 text-violet-600 dark:text-violet-400" />
                    <span>Sales order proposal · {proposal.warehouseName}</span>
                </div>
                <span className="text-xs text-slate-500 dark:text-slate-400">
                    {expired ? 'Expired' : `Customer: ${customerMissing ? 'Select customer' : proposal.customerName}`}
                </span>
            </div>

            {edit && (
                <label className="mt-3 block text-xs font-semibold">
                    Customer
                    <select
                        className={`${control} mt-1`}
                        value={edit.customerId}
                        onChange={e => setEdit({ ...edit, customerId: e.target.value })}
                    >
                        <option value={blankCustomer}>Select a customer</option>
                        {proposal.customers.map(c => (
                            <option key={c.id} value={c.id}>{c.name}</option>
                        ))}
                    </select>
                </label>
            )}

            <div className="mt-3 space-y-2">
                {proposal.lines.map((line, idx) => {
                    const current = edit ? edit.lines[idx] : line;
                    const qty = Number(current.quantity);
                    const price = Number(current.unitPrice);
                    const rowTotal = Number.isFinite(qty) && Number.isFinite(price) ? qty * price : null;
                    const exceedsStock = qty > Number(line.onHand);

                    return (
                        <div key={line.productId} className="rounded-lg border border-slate-200 p-3 dark:border-slate-700">
                            <div className="flex flex-wrap justify-between gap-2">
                                <span className="font-semibold">{line.productName} ({line.sku})</span>
                                <span className="font-mono text-xs">
                                    On hand: {units(line.onHand)} {line.UnitCode || line.unitCode}
                                </span>
                            </div>
                            {exceedsStock && (
                                <p className="mt-1 text-xs font-medium text-amber-700 dark:text-amber-300">
                                    Requested quantity exceeds current warehouse stock. Draft creation is allowed, but dispatch will require stock.
                                </p>
                            )}
                            {edit ? (
                                <div className="mt-2 grid gap-2 sm:grid-cols-2">
                                    <label className="text-xs font-semibold">
                                        Quantity
                                        <input
                                            type="number"
                                            min="1"
                                            step="1"
                                            className={`${control} mt-1`}
                                            value={current.quantity}
                                            onChange={e => setEdit({
                                                ...edit,
                                                lines: edit.lines.map((l, i) => i === idx ? { ...l, quantity: e.target.value } : l)
                                            })}
                                        />
                                    </label>
                                    <label className="text-xs font-semibold">
                                        Unit price
                                        <input
                                            type="number"
                                            min="0"
                                            step="0.01"
                                            className={`${control} mt-1`}
                                            value={current.unitPrice}
                                            onChange={e => setEdit({
                                                ...edit,
                                                lines: edit.lines.map((l, i) => i === idx ? { ...l, unitPrice: e.target.value } : l)
                                            })}
                                        />
                                    </label>
                                </div>
                            ) : (
                                <div className="mt-1.5 flex flex-wrap justify-between gap-2 text-xs text-slate-600 dark:text-slate-300">
                                    <span>Qty: {units(line.quantity)} {line.unitCode} · Unit price: {amount(line.unitPrice)}</span>
                                    <span className="font-semibold text-slate-900 dark:text-white">Line total: {amount(rowTotal)}</span>
                                </div>
                            )}
                        </div>
                    );
                })}
            </div>

            {proposal.warnings?.length > 0 && (
                <div className="mt-3 rounded-lg bg-amber-50 p-3 text-xs text-amber-900 dark:bg-amber-950/40 dark:text-amber-200">
                    {proposal.warnings.map(w => <p key={w}>{w}</p>)}
                </div>
            )}

            {error && (
                <div className="mt-3 rounded-lg bg-red-50 p-3 text-xs text-red-900 dark:bg-red-950/40 dark:text-red-200">
                    <p>{error.message}</p>
                    {error.retryAction && (
                        <button type="button" className={`${secondary} mt-2`} onClick={() => act(error.retryAction)}>
                            Retry
                        </button>
                    )}
                </div>
            )}

            <div className="mt-3 flex flex-wrap items-center justify-between gap-3 border-t border-slate-200 pt-3 dark:border-slate-700">
                <span className="font-bold">
                    Estimated total: {amount(activeLines.reduce((sum, l) => sum + (Number(l.quantity) || 0) * (Number(l.unitPrice) || 0), 0))}
                </span>
                <div className="flex flex-wrap gap-2">
                    <button type="button" className={secondary} disabled={busy || error?.obsolete} onClick={() => act('cancel')}>
                        {pending === 'cancel' ? 'Cancelling...' : 'Cancel'}
                    </button>
                    {edit ? (
                        <>
                            <button type="button" className={secondary} disabled={busy} onClick={() => setEdit(null)}>
                                Discard
                            </button>
                            <button type="button" className={primary} disabled={locked || !valid} onClick={() => act('edit')}>
                                {pending === 'edit' ? 'Saving...' : 'Save changes'}
                            </button>
                        </>
                    ) : (
                        <>
                            <button type="button" className={secondary} disabled={locked} onClick={beginEdit}>
                                Edit proposal
                            </button>
                            <button
                                type="button"
                                className={primary}
                                disabled={locked || customerMissing || !valid}
                                onClick={() => act('approve')}
                            >
                                {pending === 'approve' ? 'Creating draft...' : 'Approve and create draft'}
                            </button>
                        </>
                    )}
                </div>
            </div>
        </section>
    );
}
