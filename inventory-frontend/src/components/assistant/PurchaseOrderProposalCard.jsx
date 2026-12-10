import { useEffect, useRef, useState } from 'react';
import { ClipboardList } from 'lucide-react';
import assistantService from '../../services/assistantService';

const money = new Intl.NumberFormat(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 });
const number = new Intl.NumberFormat(undefined, { maximumFractionDigits: 3 });
const amount = value => value == null ? '—' : money.format(value);
const units = value => value == null ? 'Unknown' : number.format(value);
const blankSupplier = '00000000-0000-0000-0000-000000000000';
const control = 'min-w-0 min-h-[44px] w-full rounded border border-slate-300 bg-white p-2 text-base sm:text-sm dark:border-slate-600 dark:bg-slate-900';
const secondary = 'min-h-[44px] rounded-lg border border-slate-300 px-3 py-2 text-sm font-semibold hover:bg-slate-50 disabled:opacity-50 dark:border-slate-600 dark:hover:bg-slate-700 touch-manipulation';
const primary = 'min-h-[44px] rounded-lg bg-indigo-700 px-3 py-2 text-sm font-semibold text-white hover:bg-indigo-800 disabled:opacity-50 touch-manipulation';

export default function PurchaseOrderProposalCard({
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
            const result = await assistantService.actOnPurchaseOrderProposal(proposal, action,
                edit && action === 'edit' ? {
                    supplierId: edit.supplierId,
                    lines: edit.lines.map(line => ({
                        productId: line.productId,
                        quantity: line.quantity === '' ? null : parseInt(line.quantity, 10),
                        unitPrice: line.unitPrice === '' ? null : line.unitPrice,
                        priceOverrideReason: line.priceOverrideReason || null,
                    })),
                } : undefined);
            if (action === 'edit') {
                setProposal(result.proposal);
                onProposalUpdated?.(result.proposal);
                setExpired(false);
                setEdit(null);
            } else if (action === 'approve') {
                setReceipt(result.purchaseOrder);
                onDraftCreated?.(result.purchaseOrder);
            } else {
                setCancelled(true);
                onProposalCancelled?.(proposal.id);
            }
        } catch (err) {
            const response = err.response;
            setError({
                message: response?.data?.message || (response?.status === 403
                    ? 'You do not have permission to use this proposal.'
                    : 'The request could not be completed. Try again.'),
                retryAction: !response || response.status >= 500 ? action : null,
                obsolete: response?.data?.status === 'stale' || response?.status === 410 || response?.status === 403,
            });
        } finally {
            inflight.current = false;
            setPending('');
        }
    }

    function beginEdit() {
        setError(null);
        setEdit({
            supplierId: proposal.supplierId,
            lines: proposal.lines.map(line => ({
                productId: line.productId, quantity: line.quantityText ?? '', unitPrice: line.unitPriceText ?? '',
                priceOverrideReason: line.priceOverrideReason || '',
            })),
        });
    }

    function setLine(index, field, value) {
        setEdit(draft => ({
            ...draft,
            lines: draft.lines.map((line, i) => i === index ? { ...line, [field]: value } : line),
        }));
    }

    const complete = proposal.supplierId !== blankSupplier && proposal.estimatedTotal != null;
    const blocked = expired || error?.obsolete;
    return (
        <section aria-labelledby={'proposal-title-' + proposal.id} className="mt-3 w-full min-w-0 max-w-3xl rounded-xl border border-indigo-200 bg-white p-4 text-sm shadow-sm dark:border-indigo-800 dark:bg-slate-900">
            <div className="flex items-start gap-3">
                <ClipboardList size={21} className="mt-0.5 shrink-0 text-indigo-600 dark:text-indigo-300" aria-hidden="true" />
                <div>
                    <h3 id={'proposal-title-' + proposal.id} className="font-bold">Purchase order proposal</h3>
                    <p className="mt-1 text-slate-600 dark:text-slate-300">{proposal.warehouseName} · {proposal.supplierName}</p>
                </div>
            </div>
            {receipt ? (
                <div role="status" className="mt-3 rounded-lg bg-emerald-50 p-3 text-emerald-950 dark:bg-emerald-950 dark:text-emerald-200">
                    <p className="font-semibold">Draft {receipt.purchaseOrderNumber} created</p>
                    <p className="break-all text-xs">Purchase order ID {receipt.id}</p>
                    <p className="mt-1">{proposal.lines.length} line(s) · Estimated total {proposal.estimatedTotalText}. Ask me to prepare another draft when you need one.</p>
                </div>
            ) : cancelled ? <p className="mt-3" role="status">Proposal cancelled.</p> : (
                <form className="mt-3 space-y-3" onSubmit={event => { event.preventDefault(); if (edit) act('edit'); }}>
                    <p className="text-xs text-slate-600 dark:text-slate-300">Revision {proposal.revision} · Expires {new Date(proposal.expiresAt).toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' })}</p>
                    {edit && <label className="block space-y-1 font-medium">Supplier
                        <select className={control} disabled={!!pending} value={edit.supplierId} onChange={event => {
                            const supplierId = event.target.value;
                            setEdit(draft => ({ ...draft, supplierId, lines: draft.lines.map(line =>
                                ({ ...line, unitPrice: '', priceOverrideReason: '' })) }));
                        }}>
                            <option value={blankSupplier}>Choose a supplier</option>
                            {proposal.suppliers.map(supplier => <option key={supplier.id} value={supplier.id}>{supplier.name}</option>)}
                        </select>
                    </label>}
                    <ul className="divide-y divide-slate-200 rounded-lg border border-slate-200 dark:divide-slate-700 dark:border-slate-700">
                        {proposal.lines.map((line, index) => <li key={line.productId} className="space-y-2 p-3">
                            <div className="flex flex-wrap justify-between gap-2">
                                <div className="min-w-0"><p className="break-words font-semibold">{line.productName}</p><p className="text-xs text-slate-600 dark:text-slate-300">{line.sku}</p></div>
                                <p className="text-sm font-semibold tabular-nums">{line.totalText ?? 'Terms incomplete'}</p>
                            </div>
                            {edit ? (
                                <div className="grid gap-2 sm:grid-cols-2">
                                    <label className="block text-xs">Quantity ({line.unitCode})<input className={control} type="number" min="1" step="1" inputMode="numeric" disabled={!!pending} value={edit.lines[index].quantity} onChange={event => setLine(index, 'quantity', event.target.value.replace(/[^\d]/g, ''))} /></label>
                                    <label className="block text-xs">Unit price<input className={control} type="number" min="0" step="0.01" disabled={!!pending} value={edit.lines[index].unitPrice} onChange={event => setLine(index, 'unitPrice', event.target.value)} /></label>
                                    <label className="block text-xs sm:col-span-2">Price override reason<input className={control} maxLength={160} disabled={!!pending} value={edit.lines[index].priceOverrideReason} onChange={event => setLine(index, 'priceOverrideReason', event.target.value)} /></label>
                                </div>
                            ) : <p className="text-xs">Quantity {line.quantityText ?? 'Unknown'} {line.unitCode} · Unit price {line.unitPriceText ?? 'Unknown'}{line.priceOverrideReason ? ' · Manual override' : ''}</p>}
                            <p className="text-xs text-slate-600 dark:text-slate-300">Warehouse available {units(line.available)} · Supplier available {units(line.supplierAvailability)} · Last purchase price {amount(line.catalogPrice)}{line.leadTimeDays == null ? '' : ' · Lead time ' + line.leadTimeDays + ' days'}</p>
                            {line.supplierAvailability != null && line.quantity > line.supplierAvailability &&
                                <p className="text-xs text-amber-800 dark:text-amber-300">Quantity exceeds the recorded supplier availability.</p>}
                        </li>)}
                    </ul>
                    {proposal.warnings.length > 0 && <ul className="list-disc space-y-1 pl-4 text-xs text-amber-800 dark:text-amber-300">{proposal.warnings.map(warning => <li key={warning}>{warning}</li>)}</ul>}
                    {!complete && <p className="text-xs text-amber-800 dark:text-amber-300">Choose a supplier and complete the missing quantities or unit prices before approval.</p>}
                    <p className="text-right font-semibold">Estimated total {proposal.estimatedTotalText ?? '—'}</p>
                    {(error || expired) && <p role="alert" className="text-sm text-rose-700 dark:text-rose-300">{error?.message || 'This proposal expired. Ask for a fresh proposal.'}</p>}
                    <div className="flex flex-wrap gap-2" aria-busy={!!pending}>
                        {edit ? <>
                            <button type="submit" className={primary} disabled={!!pending || (blocked && error?.retryAction !== 'edit')}>{pending ? 'Saving…' : error?.retryAction === 'edit' ? 'Retry edit' : 'Review updated proposal'}</button>
                            <button type="button" className={secondary} disabled={!!pending} onClick={() => { setEdit(null); setError(null); }}>Discard edits</button>
                        </> : <>
                            <button type="button" className={primary} disabled={!!pending || !complete || (blocked && error?.retryAction !== 'approve')} onClick={() => act('approve')}>{pending === 'approve' ? 'Creating draft…' : error?.retryAction === 'approve' ? 'Retry approval' : 'Approve and create draft'}</button>
                            <button type="button" className={secondary} disabled={!!pending || blocked} onClick={beginEdit}>Edit proposal</button>
                            <button type="button" className={secondary} disabled={!!pending || blocked} onClick={() => act('cancel')}>{pending === 'cancel' ? 'Cancelling…' : 'Cancel proposal'}</button>
                        </>}
                    </div>
                </form>
            )}
        </section>
    );
}

