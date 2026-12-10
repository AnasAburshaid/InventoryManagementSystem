import { useAuth } from '../context/AuthContext';
import React, { useState, useEffect } from 'react';
import { Link } from 'react-router-dom';
import warehouseService from '../services/warehouseService';
import DeleteIntegrityModal from '../components/common/DeleteIntegrityModal';
import {
    Warehouse,
    Plus,
    Search,
    MapPin,
    Hash,
    Calendar,
    RefreshCw,
    AlertCircle,
    CheckCircle2,
    ArrowRight,
    X,
    Pencil,
    Trash2,
    Power
} from 'lucide-react';

export const WarehousesPage = () => {
    const { permissions } = useAuth();
    const [availableWarehouses, setWarehouses] = useState([]);
    const warehouses = permissions.filterWarehouses(availableWarehouses);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState('');
    const [search, setSearch] = useState('');

    // Modal state (Create / Edit)
    const [isModalOpen, setIsModalOpen] = useState(false);
    const [editingWarehouse, setEditingWarehouse] = useState(null);
    const [modalName, setModalName] = useState('');
    const [modalAddress, setModalAddress] = useState('');
    const [submitting, setSubmitting] = useState(false);
    const [modalError, setModalError] = useState('');
    const [modalSuccess, setModalSuccess] = useState('');

    // Delete integrity modal state
    const [deleteTarget, setDeleteTarget] = useState(null);
    const [deleteCheckLoading, setDeleteCheckLoading] = useState(false);
    const [deleteReport, setDeleteReport] = useState(null);
    const [deleting, setDeleting] = useState(false);
    const [deleteError, setDeleteError] = useState('');

    const fetchWarehouses = async () => {
        setLoading(true);
        setError('');
        try {
            const data = await warehouseService.getAll();
            setWarehouses(data || []);
        } catch (err) {
            console.error('Error fetching warehouses:', err);
            setError('Failed to load warehouses from backend.');
        } finally {
            setLoading(false);
        }
    };

    useEffect(() => {
        fetchWarehouses();
    }, []);

    const handleSaveWarehouse = async (e) => {
        e.preventDefault();
        setSubmitting(true);
        setModalError('');
        setModalSuccess('');

        try {
            if (editingWarehouse) {
                const updated = await warehouseService.update(editingWarehouse.id, {
                    name: modalName.trim(),
                    address: modalAddress.trim() || null,
                    canAcceptAllCategories: editingWarehouse.canAcceptAllCategories ?? true
                });
                setModalSuccess(`Warehouse "${updated.name}" updated successfully!`);
            } else {
                const newWarehouse = await warehouseService.create({
                    name: modalName.trim(),
                    address: modalAddress.trim() || null
                });
                setModalSuccess(`Warehouse "${newWarehouse.name}" created successfully with code ${newWarehouse.code}!`);
                setModalName('');
                setModalAddress('');
            }
            await fetchWarehouses();
            setTimeout(() => {
                setIsModalOpen(false);
                setEditingWarehouse(null);
                setModalSuccess('');
            }, 1000);
        } catch (err) {
            console.error('Save warehouse error:', err);
            const msg = err.response?.data?.message || err.response?.data?.title || `Failed to ${editingWarehouse ? 'update' : 'create'} warehouse.`;
            setModalError(msg);
        } finally {
            setSubmitting(false);
        }
    };

    const openCreateModal = () => {
        setEditingWarehouse(null);
        setModalName('');
        setModalAddress('');
        setModalError('');
        setModalSuccess('');
        setIsModalOpen(true);
    };

    const openEditModal = (e, wh) => {
        e.preventDefault();
        e.stopPropagation();
        setEditingWarehouse(wh);
        setModalName(wh.name || '');
        setModalAddress(wh.address || '');
        setModalError('');
        setModalSuccess('');
        setIsModalOpen(true);
    };

    const openDeleteModal = async (e, wh) => {
        e.preventDefault();
        e.stopPropagation();
        setDeleteTarget(wh);
        setDeleteReport(null);
        setDeleteError('');
        setDeleteCheckLoading(true);
        try {
            const report = await warehouseService.getDeleteCheck(wh.id);
            setDeleteReport(report);
        } catch (err) {
            setDeleteError(err.response?.data?.message || 'Failed to check warehouse dependencies.');
        } finally {
            setDeleteCheckLoading(false);
        }
    };

    const handleConfirmDelete = async () => {
        if (!deleteTarget) return;
        setDeleting(true);
        setDeleteError('');
        try {
            await warehouseService.remove(deleteTarget.id);
            setDeleteTarget(null);
            await fetchWarehouses();
        } catch (err) {
            if (err.response?.status === 409 && err.response?.data?.blockers) {
                setDeleteReport(err.response.data);
            } else {
                setDeleteError(err.response?.data?.message || 'Failed to delete warehouse.');
            }
        } finally {
            setDeleting(false);
        }
    };

    const handleDeactivateInstead = async () => {
        if (!deleteTarget) return;
        setDeleting(true);
        setDeleteError('');
        try {
            await warehouseService.changeStatus(deleteTarget.id, false);
            setDeleteTarget(null);
            await fetchWarehouses();
        } catch (err) {
            setDeleteError(err.response?.data?.message || 'Failed to deactivate warehouse.');
        } finally {
            setDeleting(false);
        }
    };

    const handleReactivateWarehouse = async (e, wh) => {
        e.preventDefault();
        e.stopPropagation();
        try {
            await warehouseService.changeStatus(wh.id, true);
            await fetchWarehouses();
        } catch (err) {
            setError(err.response?.data?.message || 'Failed to activate warehouse.');
        }
    };

    const filteredWarehouses = warehouses.filter((w) =>
        w.name.toLowerCase().includes(search.toLowerCase()) ||
        w.code.toLowerCase().includes(search.toLowerCase()) ||
        (w.address && w.address.toLowerCase().includes(search.toLowerCase()))
    );

    return (
        <div className="space-y-6">
            {/* Header */}
            <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
                <div>
                    <h1 className="text-2xl font-bold tracking-tight text-slate-900">Warehouses</h1>
                    <p className="text-sm text-slate-500 mt-1">
                        Manage your distribution hubs, fulfillment centers, and warehouse properties.
                    </p>
                </div>
                <div className="flex items-center gap-3">
                    <button
                        onClick={fetchWarehouses}
                        disabled={loading}
                        className="inline-flex min-h-[44px] sm:min-h-0 items-center gap-2 rounded-lg border border-slate-300 bg-white px-3.5 py-2 text-xs font-semibold text-slate-700 shadow-sm transition hover:bg-slate-50 disabled:opacity-60 touch-manipulation cursor-pointer"
                    >
                        <RefreshCw className={`h-3.5 w-3.5 ${loading ? 'animate-spin text-blue-600' : ''}`} />
                        <span>Refresh</span>
                    </button>
                    {permissions.isAdmin && (<button
                        onClick={openCreateModal}
                        className="inline-flex min-h-[44px] sm:min-h-0 flex-1 sm:flex-initial justify-center items-center gap-2 rounded-lg bg-blue-600 px-4 py-2 text-xs font-semibold text-white shadow-sm transition hover:bg-blue-500 shadow-blue-500/20 touch-manipulation cursor-pointer"
                    >
                        <Plus className="h-4 w-4" />
                        <span>New Warehouse</span>
                    </button>)}
                </div>
            </div>

            {!permissions.isAdmin && (
                <div role="status" className="flex items-center gap-2.5 rounded-xl border border-amber-200 bg-amber-50 px-4 py-3 text-xs font-medium text-amber-900">
                    <AlertCircle className="h-4 w-4 shrink-0 text-amber-600" />
                    <span>Read-only list: Only a Company Admin can create, edit, deactivate, or delete warehouses.</span>
                </div>
            )}

            {error && (
                <div className="flex items-center gap-3 rounded-xl border border-red-500/30 bg-red-50 p-4 text-xs text-red-800">
                    <AlertCircle className="h-4 w-4 shrink-0 text-red-600" />
                    <span>{error}</span>
                </div>
            )}

            {/* Search Filter */}
            <div className="flex items-center gap-3">
                <div className="relative flex-1 max-w-md">
                    <Search className="absolute left-3.5 top-1/2 -translate-y-1/2 h-4 w-4 text-slate-400" />
                    <input
                        type="text"
                        value={search}
                        onChange={(e) => setSearch(e.target.value)}
                        placeholder="Search by warehouse name, code, or address..."
                        className="w-full min-h-[44px] sm:min-h-0 rounded-xl border border-slate-200 bg-white pl-10 pr-9 py-2.5 text-base sm:text-xs text-slate-900 placeholder-slate-400 outline-none transition focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20"
                    />
                    {search && (
                        <button
                            type="button"
                            onClick={() => setSearch('')}
                            aria-label="Clear warehouse search"
                            className="absolute right-2.5 top-1/2 -translate-y-1/2 p-1.5 text-slate-400 hover:text-slate-600 cursor-pointer"
                        >
                            <X className="h-3.5 w-3.5" />
                        </button>
                    )}
                </div>
            </div>

            {/* Warehouse Cards Grid */}
            {loading ? (
                <div className="flex justify-center p-12">
                    <div className="h-8 w-8 animate-spin rounded-full border-4 border-blue-600 border-t-transparent"></div>
                </div>
            ) : filteredWarehouses.length === 0 ? (
                <div className="rounded-2xl border border-dashed border-slate-300 bg-white p-12 text-center">
                    <Warehouse className="mx-auto h-12 w-12 text-slate-300" />
                    <h3 className="mt-4 text-sm font-semibold text-slate-900">No warehouses found</h3>
                    <p className="mt-1 text-xs text-slate-500">
                        {search ? 'Try modifying your search filter.' : 'Get started by creating your first warehouse facility.'}
                    </p>
                    {!search && permissions.isAdmin && (
                        <button
                            onClick={() => setIsModalOpen(true)}
                            className="mt-4 inline-flex items-center gap-2 rounded-lg bg-blue-600 px-3.5 py-2 text-xs font-semibold text-white shadow-sm hover:bg-blue-500"
                        >
                            <Plus className="h-3.5 w-3.5" />
                            <span>Add Warehouse</span>
                        </button>
                    )}
                </div>
            ) : (
                <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-5">
                    {filteredWarehouses.map((wh) => (
                        <Link
                            key={wh.id}
                            to={`/warehouses/${wh.id}`}
                            className="group flex flex-col justify-between rounded-2xl border border-slate-200/80 bg-white p-6 shadow-sm transition hover:border-blue-300 hover:shadow-md focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-blue-600"
                        >
                            <div>
                                <div className="flex items-start justify-between gap-3">
                                    <div className="flex items-center gap-3">
                                        <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl bg-blue-50 text-blue-600 group-hover:bg-blue-600 group-hover:text-white transition">
                                            <Warehouse className="h-5 w-5" />
                                        </div>
                                        <div>
                                            <h3 className="text-base font-semibold text-slate-900 group-hover:text-blue-700 transition">{wh.name}</h3>
                                            <div className="flex items-center gap-1.5 text-xs text-slate-500 mt-0.5">
                                                <Hash className="h-3 w-3 text-slate-400" />
                                                <span className="font-mono font-medium text-slate-700">{wh.code}</span>
                                            </div>
                                        </div>
                                    </div>
                                    <span
                                        className={`inline-flex items-center rounded-full px-2.5 py-0.5 text-xs font-medium ${
                                            wh.isActive
                                                ? 'bg-emerald-50 text-emerald-700 border border-emerald-200'
                                                : 'bg-slate-100 text-slate-600'
                                        }`}
                                    >
                                        {wh.isActive ? 'Active' : 'Inactive'}
                                    </span>
                                </div>

                                <div className="mt-4 space-y-2 border-t border-slate-100 pt-4 text-xs text-slate-600">
                                    <div className="flex items-start gap-2">
                                        <MapPin className="h-4 w-4 shrink-0 text-slate-400 mt-0.5" />
                                        <span>{wh.address || 'No physical address specified'}</span>
                                    </div>
                                    <div className="flex items-center gap-2">
                                        <Calendar className="h-4 w-4 shrink-0 text-slate-400" />
                                        <span>Created {new Date(wh.createdAt).toLocaleDateString()}</span>
                                    </div>
                                </div>
                            </div>

                            <div className="mt-5 border-t border-slate-100 pt-4 flex items-center justify-between gap-2 text-xs">
                                <div className="flex items-center gap-1">
                                    {permissions.isAdmin && (
                                        <>
                                            {!wh.isActive && (
                                                <button
                                                    type="button"
                                                    onClick={(e) => handleReactivateWarehouse(e, wh)}
                                                    title="Activate warehouse"
                                                    aria-label={`Activate ${wh.name}`}
                                                    className="inline-flex h-10 w-10 sm:h-auto sm:w-auto items-center justify-center rounded-lg p-1.5 text-emerald-600 hover:bg-emerald-50 transition touch-manipulation"
                                                >
                                                    <Power className="h-4 w-4 sm:h-3.5 sm:w-3.5" />
                                                </button>
                                            )}
                                            <button
                                                type="button"
                                                onClick={(e) => openEditModal(e, wh)}
                                                title="Edit warehouse"
                                                aria-label={`Edit ${wh.name}`}
                                                className="inline-flex h-10 w-10 sm:h-auto sm:w-auto items-center justify-center rounded-lg p-1.5 text-slate-500 hover:bg-blue-50 hover:text-blue-600 transition touch-manipulation"
                                            >
                                                <Pencil className="h-4 w-4 sm:h-3.5 sm:w-3.5" />
                                            </button>
                                            <button
                                                type="button"
                                                onClick={(e) => openDeleteModal(e, wh)}
                                                title="Delete warehouse"
                                                aria-label={`Delete ${wh.name}`}
                                                className="inline-flex h-10 w-10 sm:h-auto sm:w-auto items-center justify-center rounded-lg p-1.5 text-slate-500 hover:bg-red-50 hover:text-red-600 transition touch-manipulation"
                                            >
                                                <Trash2 className="h-4 w-4 sm:h-3.5 sm:w-3.5" />
                                            </button>
                                        </>
                                    )}
                                </div>
                                <span className="inline-flex min-h-[40px] sm:min-h-0 items-center gap-1.5 rounded-lg bg-blue-50 px-3 py-1.5 text-xs font-semibold text-blue-700 group-hover:bg-blue-100 transition">
                                    <span>View Inventory &amp; Details</span>
                                    <ArrowRight className="h-3.5 w-3.5" />
                                </span>
                            </div>
                        </Link>
                    ))}
                </div>
            )}

            {/* Create Warehouse Modal */}
            {permissions.isAdmin && isModalOpen && (
                <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/50 backdrop-blur-sm p-3 sm:p-4">
                    <div className="w-full max-w-md max-h-[90dvh] overflow-y-auto rounded-2xl border border-slate-200 bg-white p-4 sm:p-6 shadow-2xl">
                        <div className="flex items-center justify-between border-b border-slate-100 pb-4">
                            <div className="flex items-center gap-2">
                                <Warehouse className="h-5 w-5 text-blue-600" />
                                <h3 className="text-base font-semibold text-slate-900">
                                    {editingWarehouse ? `Edit Warehouse (${editingWarehouse.code})` : 'Create New Warehouse'}
                                </h3>
                            </div>
                            <button
                                onClick={() => { setIsModalOpen(false); setEditingWarehouse(null); }}
                                aria-label="Close modal"
                                className="inline-flex h-10 w-10 sm:h-8 sm:w-8 items-center justify-center rounded-lg text-slate-400 hover:text-slate-600 transition touch-manipulation"
                            >
                                <X className="h-5 w-5" />
                            </button>
                        </div>

                        {modalError && (
                            <div className="mt-4 flex items-start gap-2.5 rounded-lg border border-red-500/30 bg-red-50 p-3 text-xs text-red-700">
                                <AlertCircle className="h-4 w-4 shrink-0 mt-0.5 text-red-600" />
                                <span>{modalError}</span>
                            </div>
                        )}

                        {modalSuccess && (
                            <div className="mt-4 flex items-start gap-2.5 rounded-lg border border-emerald-500/30 bg-emerald-50 p-3 text-xs text-emerald-700">
                                <CheckCircle2 className="h-4 w-4 shrink-0 mt-0.5 text-emerald-600" />
                                <span>{modalSuccess}</span>
                            </div>
                        )}

                        <form onSubmit={handleSaveWarehouse} className="mt-4 space-y-4">
                            <div>
                                <label className="block text-xs font-semibold text-slate-700 uppercase tracking-wider mb-1.5">
                                    Warehouse Name *
                                </label>
                                <input
                                    type="text"
                                    required
                                    minLength={2}
                                    maxLength={100}
                                    value={modalName}
                                    onChange={(e) => setModalName(e.target.value)}
                                    placeholder="e.g. Central Logistics Hub"
                                    className="w-full min-h-[44px] rounded-lg border border-slate-300 bg-white px-3.5 py-2.5 text-base sm:text-sm text-slate-900 placeholder-slate-400 outline-none transition focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20"
                                />
                            </div>

                            <div>
                                <label className="block text-xs font-semibold text-slate-700 uppercase tracking-wider mb-1.5">
                                    Physical Address (Optional)
                                </label>
                                <textarea
                                    rows={3}
                                    maxLength={250}
                                    value={modalAddress}
                                    onChange={(e) => setModalAddress(e.target.value)}
                                    placeholder="e.g. 742 Evergreen Terrace, Sector 4"
                                    className="w-full rounded-lg border border-slate-300 bg-white px-3.5 py-2.5 text-base sm:text-sm text-slate-900 placeholder-slate-400 outline-none transition focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20"
                                />
                                <p className="text-[11px] text-slate-400 mt-1">
                                    The warehouse code (e.g. WH-001) will be generated automatically.
                                </p>
                            </div>

                            <div className="flex items-center justify-end gap-3 pt-3 border-t border-slate-100">
                                <button
                                    type="button"
                                    onClick={() => setIsModalOpen(false)}
                                    className="min-h-[44px] sm:min-h-0 rounded-lg border border-slate-300 px-4 py-2 text-xs font-semibold text-slate-700 hover:bg-slate-50 transition touch-manipulation"
                                >
                                    Cancel
                                </button>
                                <button
                                    type="submit"
                                    disabled={submitting}
                                    className="inline-flex min-h-[44px] sm:min-h-0 flex-1 sm:flex-initial justify-center items-center gap-2 rounded-lg bg-blue-600 px-4 py-2 text-xs font-semibold text-white shadow-sm hover:bg-blue-500 disabled:opacity-60 transition touch-manipulation"
                                >
                                    {submitting ? (
                                        <div className="h-4 w-4 animate-spin rounded-full border-2 border-white border-t-transparent" />
                                    ) : (
                                        <span>{editingWarehouse ? 'Save Changes' : 'Create Warehouse'}</span>
                                    )}
                                </button>
                            </div>
                        </form>
                    </div>
                </div>
            )}

            <DeleteIntegrityModal
                isOpen={Boolean(deleteTarget)}
                entityLabel="Warehouse"
                itemName={deleteTarget?.name}
                itemCode={deleteTarget?.code}
                loadingCheck={deleteCheckLoading}
                report={deleteReport}
                deleting={deleting}
                error={deleteError}
                onClose={() => setDeleteTarget(null)}
                onConfirmDelete={handleConfirmDelete}
                onDeactivateInstead={handleDeactivateInstead}
            />
        </div>
    );
};

export default WarehousesPage;
