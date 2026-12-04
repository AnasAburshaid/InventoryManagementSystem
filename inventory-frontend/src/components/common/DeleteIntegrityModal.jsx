import { AlertTriangle, CheckCircle2, Lock, ShieldAlert, Trash2, X, Loader2, PowerOff } from 'lucide-react';

export const DeleteIntegrityModal = ({
    isOpen,
    entityLabel,
    itemName,
    itemCode,
    loadingCheck,
    report,
    deleting,
    error,
    onClose,
    onConfirmDelete,
    onDeactivateInstead
}) => {
    if (!isOpen) return null;

    const canDelete = report?.canDelete === true;
    const blockers = report?.blockers ?? [];

    return (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/55 backdrop-blur-sm p-3 sm:p-4">
            <div className="w-full max-w-xl max-h-[90dvh] overflow-y-auto rounded-2xl border border-slate-200 bg-white p-4 sm:p-6 shadow-2xl">
                <div className="flex items-start justify-between gap-3 border-b border-slate-100 pb-4">
                    <div className="flex items-center gap-3">
                        <div className={`flex h-10 w-10 shrink-0 items-center justify-center rounded-xl ${
                            canDelete ? 'bg-red-50 text-red-600' : 'bg-amber-50 text-amber-600'
                        }`}>
                            {canDelete ? <Trash2 className="h-5 w-5" /> : <ShieldAlert className="h-5 w-5" />}
                        </div>
                        <div>
                            <h3 className="text-base font-bold text-slate-900">
                                {canDelete ? `Delete ${entityLabel}` : `Cannot Delete ${entityLabel}`}
                            </h3>
                            <p className="text-xs text-slate-500 mt-0.5">
                                {itemName} {itemCode ? <span className="font-mono font-semibold text-slate-700">({itemCode})</span> : null}
                            </p>
                        </div>
                    </div>
                    <button
                        type="button"
                        onClick={onClose}
                        className="rounded-lg p-1 text-slate-400 hover:bg-slate-100 hover:text-slate-600 transition"
                    >
                        <X className="h-5 w-5" />
                    </button>
                </div>

                {error && (
                    <div className="mt-4 flex items-start gap-2 rounded-xl border border-red-200 bg-red-50 p-3 text-xs text-red-700">
                        <AlertTriangle className="h-4 w-4 shrink-0 mt-0.5" />
                        <span>{error}</span>
                    </div>
                )}

                {loadingCheck ? (
                    <div className="flex flex-col items-center justify-center py-10 text-slate-500">
                        <Loader2 className="h-7 w-7 animate-spin text-blue-600 mb-2" />
                        <p className="text-xs font-medium">Checking data integrity & dependent records...</p>
                    </div>
                ) : report ? (
                    <div className="mt-4 space-y-4">
                        <div className={`rounded-xl border p-3.5 text-xs leading-relaxed ${
                            canDelete
                                ? 'border-red-200 bg-red-50/70 text-red-800'
                                : 'border-amber-200 bg-amber-50/70 text-amber-900'
                        }`}>
                            <div className="flex items-start gap-2.5">
                                {canDelete ? (
                                    <CheckCircle2 className="h-4 w-4 shrink-0 mt-0.5 text-emerald-600" />
                                ) : (
                                    <AlertTriangle className="h-4 w-4 shrink-0 mt-0.5 text-amber-600" />
                                )}
                                <p className="font-medium">{report.message}</p>
                            </div>
                        </div>

                        {blockers.length > 0 && (
                            <div className="space-y-2.5 max-h-72 overflow-y-auto pr-1">
                                <p className="text-[11px] font-bold uppercase tracking-wider text-slate-500">
                                    Why it cannot be deleted & how to resolve ({blockers.length})
                                </p>
                                {blockers.map((b, idx) => (
                                    <div
                                        key={`${b.entity}-${idx}`}
                                        className="rounded-xl border border-slate-200 bg-slate-50/70 p-3.5 space-y-1.5"
                                    >
                                        <div className="flex items-center justify-between gap-2">
                                            <div className="flex items-center gap-2">
                                                {b.isImmutableHistory && (
                                                    <Lock className="h-3.5 w-3.5 text-slate-500 shrink-0" title="Immutable audit history" />
                                                )}
                                                <span className="text-xs font-bold text-slate-900">{b.entity}</span>
                                            </div>
                                            <span className="rounded-full bg-slate-200 px-2 py-0.5 text-[11px] font-bold text-slate-800">
                                                {b.count} record{b.count === 1 ? '' : 's'}
                                            </span>
                                        </div>
                                        <p className="text-xs text-slate-700">{b.reason}</p>
                                        <p className="text-[11px] font-medium text-blue-700 bg-blue-50/80 border border-blue-100 rounded-lg px-2.5 py-1.5">
                                            What to do: {b.actionRequired}
                                        </p>
                                    </div>
                                ))}
                            </div>
                        )}

                        <div className="flex flex-col-reverse sm:flex-row sm:flex-wrap items-stretch sm:items-center justify-end gap-2.5 pt-3 border-t border-slate-100">
                            <button
                                type="button"
                                onClick={onClose}
                                className="rounded-xl border border-slate-300 bg-white px-4 py-2 text-xs font-semibold text-slate-700 hover:bg-slate-50 transition"
                            >
                                Cancel
                            </button>

                            {!canDelete && report.canDeactivateInstead && onDeactivateInstead && (
                                <button
                                    type="button"
                                    disabled={deleting}
                                    onClick={onDeactivateInstead}
                                    className="inline-flex items-center gap-1.5 rounded-xl bg-amber-600 px-4 py-2 text-xs font-semibold text-white shadow-sm hover:bg-amber-700 disabled:opacity-50 transition"
                                >
                                    <PowerOff className="h-3.5 w-3.5" />
                                    <span>{deleting ? 'Deactivating...' : `Deactivate ${entityLabel} Instead`}</span>
                                </button>
                            )}

                            {canDelete && (
                                <button
                                    type="button"
                                    disabled={deleting}
                                    onClick={onConfirmDelete}
                                    className="inline-flex items-center gap-1.5 rounded-xl bg-red-600 px-4 py-2 text-xs font-semibold text-white shadow-sm hover:bg-red-700 disabled:opacity-50 transition"
                                >
                                    <Trash2 className="h-3.5 w-3.5" />
                                    <span>{deleting ? 'Deleting...' : `Permanently Delete ${entityLabel}`}</span>
                                </button>
                            )}
                        </div>
                    </div>
                ) : null}
            </div>
        </div>
    );
};

export default DeleteIntegrityModal;
