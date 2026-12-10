import { useAuth } from '../context/AuthContext';
import React, { useState, useEffect } from 'react';
import { Link } from 'react-router-dom';
import supplierService from '../services/supplierService';
import { DeleteIntegrityModal } from '../components/common/DeleteIntegrityModal';
import {
    Truck,
    Plus,
    Search,
    Mail,
    Phone,
    Calendar,
    RefreshCw,
    AlertCircle,
    CheckCircle2,
    ArrowRight,
    Edit2,
    Trash2,
    Power,
    PowerOff,
    ShieldCheck,
    X
} from 'lucide-react';

export const SuppliersPage = () => {
    const { permissions } = useAuth();
    const [suppliers, setSuppliers] = useState([]);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState('');
    const [search, setSearch] = useState('');

    // Create / Edit Modal state
    const [isModalOpen, setIsModalOpen] = useState(false);
    const [editingSupplier, setEditingSupplier] = useState(null);
    const [name, setName] = useState('');
    const [email, setEmail] = useState('');
    const [phone, setPhone] = useState('');
    const [submitting, setSubmitting] = useState(false);
    const [modalError, setModalError] = useState('');
    const [modalSuccess, setModalSuccess] = useState('');

    // Delete Integrity Modal state
    const [deleteTarget, setDeleteTarget] = useState(null);
    const [deleteReport, setDeleteReport] = useState(null);
    const [deleteChecking, setDeleteChecking] = useState(false);
    const [deleting, setDeleting] = useState(false);
    const [deleteError, setDeleteError] = useState('');

    const fetchSuppliers = async () => {
        setLoading(true);
        setError('');
        try {
            const data = await supplierService.getAll();
            setSuppliers(data || []);
        } catch (err) {
            console.error('Error fetching suppliers:', err);
            setError('Failed to load suppliers from backend.');
        } finally {
            setLoading(false);
        }
    };

    useEffect(() => {
        fetchSuppliers();
    }, []);

    const openCreateModal = () => {
        setEditingSupplier(null);
        setName('');
        setEmail('');
        setPhone('');
        setModalError('');
        setModalSuccess('');
        setIsModalOpen(true);
    };

    const openEditModal = (sup) => {
        setEditingSupplier(sup);
        setName(sup.name || '');
        setEmail(sup.email || '');
        setPhone(sup.phone || '');
        setModalError('');
        setModalSuccess('');
        setIsModalOpen(true);
    };

    const handleSaveSupplier = async (e) => {
        e.preventDefault();
        setSubmitting(true);
        setModalError('');
        setModalSuccess('');

        try {
            if (editingSupplier) {
                const updated = await supplierService.update(editingSupplier.id, {
                    name: name.trim(),
                    email: email.trim() || null,
                    phone: phone.trim() || null,
                    canSupplyAllCategories: editingSupplier.canSupplyAllCategories,
                    canSupplyAllBrands: editingSupplier.canSupplyAllBrands
                });
                setModalSuccess(`Supplier "${updated.name}" updated successfully!`);
            } else {
                const newSupplier = await supplierService.create({
                    name: name.trim(),
                    email: email.trim() || null,
                    phone: phone.trim() || null
                });
                setModalSuccess(`Supplier "${newSupplier.name}" added successfully!`);
                setName('');
                setEmail('');
                setPhone('');
            }

            await fetchSuppliers();
            setTimeout(() => {
                setIsModalOpen(false);
                setModalSuccess('');
            }, 900);
        } catch (err) {
            console.error('Save supplier error:', err);
            const msg = err.response?.data?.message || err.response?.data?.title || 'Failed to save supplier.';
            setModalError(msg);
        } finally {
            setSubmitting(false);
        }
    };

    const handleToggleStatus = async (sup) => {
        setError('');
        try {
            await supplierService.changeStatus(sup.id, !sup.isActive);
            await fetchSuppliers();
        } catch (err) {
            console.error('Toggle supplier status error:', err);
            setError(err.response?.data?.message || 'Failed to update supplier status.');
        }
    };

    const openDeleteModal = async (sup) => {
        setDeleteTarget(sup);
        setDeleteReport(null);
        setDeleteError('');
        setDeleteChecking(true);
        try {
            const report = await supplierService.getDeleteCheck(sup.id);
            setDeleteReport(report);
        } catch (err) {
            const status = err.response?.status;
            const serverMsg = err.response?.data?.message || err.response?.data?.title;
            const reason = serverMsg
                || (status === 404
                    ? 'Dependency check endpoint not found (HTTP 404). The backend update may still be deploying or needs a restart.'
                    : status === 403
                        ? 'Access denied (HTTP 403). Only a Company Admin can delete suppliers.'
                        : status
                            ? `Server returned HTTP ${status}.`
                            : err.message || 'Network error.');
            setDeleteError(`Failed to check supplier dependencies: ${reason}`);
        } finally {
            setDeleteChecking(false);
        }
    };

    const handleConfirmDelete = async () => {
        if (!deleteTarget) return;
        setDeleting(true);
        setDeleteError('');
        try {
            await supplierService.delete(deleteTarget.id);
            setDeleteTarget(null);
            await fetchSuppliers();
        } catch (err) {
            if (err.response?.status === 409 && err.response?.data?.blockers) {
                setDeleteReport(err.response.data);
            } else {
                setDeleteError(err.response?.data?.message || 'Failed to delete supplier.');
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
            await supplierService.changeStatus(deleteTarget.id, false);
            setDeleteTarget(null);
            await fetchSuppliers();
        } catch (err) {
            setDeleteError(err.response?.data?.message || 'Failed to deactivate supplier.');
        } finally {
            setDeleting(false);
        }
    };

    const filteredSuppliers = suppliers.filter((s) =>
        s.name.toLowerCase().includes(search.toLowerCase()) ||
        (s.email && s.email.toLowerCase().includes(search.toLowerCase())) ||
        (s.phone && s.phone.includes(search))
    );

    return (
        <div className="space-y-6">
            {/* Header */}
            <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
                <div>
                    <h1 className="text-2xl font-bold tracking-tight text-slate-900">Suppliers</h1>
                    <p className="text-sm text-slate-500 mt-1">
                        Manage vendor relationships, procurement contacts, and distributor partners.
                    </p>
                </div>
                <div className="flex items-center gap-2 sm:gap-3">
                    <button
                        onClick={fetchSuppliers}
                        disabled={loading}
                        className="inline-flex min-h-[44px] sm:min-h-0 items-center gap-2 rounded-lg border border-slate-300 bg-white px-3.5 py-2 text-xs font-semibold text-slate-700 shadow-sm transition hover:bg-slate-50 disabled:opacity-60 touch-manipulation"
                    >
                        <RefreshCw className={`h-3.5 w-3.5 ${loading ? 'animate-spin text-blue-600' : ''}`} />
                        <span>Refresh</span>
                    </button>
                    {permissions.isAdmin && (<button
                        onClick={openCreateModal}
                        className="inline-flex min-h-[44px] sm:min-h-0 flex-1 sm:flex-initial justify-center items-center gap-2 rounded-lg bg-blue-600 px-4 py-2 text-xs font-semibold text-white shadow-sm transition hover:bg-blue-500 shadow-blue-500/20 touch-manipulation"
                    >
                        <Plus className="h-4 w-4" />
                        <span>New Supplier</span>
                    </button>)}
                </div>
            </div>

            {!permissions.isAdmin && (
                <div role="status" className="flex items-center gap-2.5 rounded-xl border border-amber-200 bg-amber-50 px-4 py-3 text-xs font-medium text-amber-900">
                    <ShieldCheck className="h-4 w-4 shrink-0 text-amber-600" />
                    <span>Read-only directory: Only a Company Admin can create, edit, deactivate, or delete suppliers.</span>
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
                        placeholder="Search by supplier name, email, or phone..."
                        className="w-full min-h-[44px] sm:min-h-0 rounded-xl border border-slate-200 bg-white pl-10 pr-10 py-2.5 text-base sm:text-xs text-slate-900 placeholder-slate-400 outline-none transition focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20"
                    />
                    {search && (
                        <button
                            type="button"
                            onClick={() => setSearch('')}
                            aria-label="Clear supplier search"
                            className="absolute right-1.5 top-1/2 -translate-y-1/2 flex h-8 w-8 items-center justify-center rounded-lg text-slate-400 hover:bg-slate-100 hover:text-slate-600 touch-manipulation"
                        >
                            <X className="h-4 w-4" />
                        </button>
                    )}
                </div>
            </div>

            {/* Suppliers Grid */}
            {loading ? (
                <div className="flex justify-center p-12">
                    <div className="h-8 w-8 animate-spin rounded-full border-4 border-blue-600 border-t-transparent"></div>
                </div>
            ) : filteredSuppliers.length === 0 ? (
                <div className="rounded-2xl border border-dashed border-slate-300 bg-white p-12 text-center">
                    <Truck className="mx-auto h-12 w-12 text-slate-300" />
                    <h3 className="mt-4 text-sm font-semibold text-slate-900">No suppliers found</h3>
                    <p className="mt-1 text-xs text-slate-500">
                        {search ? 'Try modifying your search filter.' : 'Add your first supplier contact.'}
                    </p>
                </div>
            ) : (
                <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-5">
                    {filteredSuppliers.map((sup) => (
                        <div key={sup.id} className="rounded-2xl border border-slate-200/80 bg-white p-6 shadow-sm">
                            <div className="flex items-start justify-between gap-2">
                                <div className="flex items-center gap-3 min-w-0">
                                    <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl bg-indigo-50 text-indigo-600">
                                        <Truck className="h-5 w-5" />
                                    </div>
                                    <div className="min-w-0">
                                        <h3 className="text-base font-semibold text-slate-900 truncate">{sup.name}</h3>
                                        <span className={`inline-flex items-center rounded-full px-2 py-0.5 text-[10px] font-medium ${
                                            sup.isActive
                                                ? 'bg-emerald-50 text-emerald-700'
                                                : 'bg-slate-100 text-slate-600'
                                        }`}>
                                            {sup.isActive ? 'Active Vendor' : 'Inactive'}
                                        </span>
                                    </div>
                                </div>
                                {permissions.isAdmin && (
                                    <div className="flex items-center gap-1 shrink-0">
                                        <button
                                            type="button"
                                            onClick={() => openEditModal(sup)}
                                            title="Edit supplier"
                                            aria-label={`Edit ${sup.name}`}
                                            className="flex h-9 w-9 items-center justify-center rounded-lg text-slate-400 hover:bg-slate-100 hover:text-blue-600 touch-manipulation"
                                        >
                                            <Edit2 className="h-4 w-4" />
                                        </button>
                                        <button
                                            type="button"
                                            onClick={() => handleToggleStatus(sup)}
                                            title={sup.isActive ? 'Deactivate supplier' : 'Activate supplier'}
                                            aria-label={sup.isActive ? `Deactivate ${sup.name}` : `Activate ${sup.name}`}
                                            className={`flex h-9 w-9 items-center justify-center rounded-lg touch-manipulation ${
                                                sup.isActive
                                                    ? 'text-slate-400 hover:bg-amber-50 hover:text-amber-600'
                                                    : 'text-emerald-600 hover:bg-emerald-50'
                                            }`}
                                        >
                                            {sup.isActive ? <PowerOff className="h-4 w-4" /> : <Power className="h-4 w-4" />}
                                        </button>
                                        <button
                                            type="button"
                                            onClick={() => openDeleteModal(sup)}
                                            title="Delete supplier"
                                            aria-label={`Delete ${sup.name}`}
                                            className="flex h-9 w-9 items-center justify-center rounded-lg text-slate-400 hover:bg-red-50 hover:text-red-600 touch-manipulation"
                                        >
                                            <Trash2 className="h-4 w-4" />
                                        </button>
                                    </div>
                                )}
                            </div>

                            <div className="mt-4 space-y-2 border-t border-slate-100 pt-4 text-xs text-slate-600">
                                {sup.email && (
                                    <div className="flex items-center gap-2">
                                        <Mail className="h-4 w-4 text-slate-400 shrink-0" />
                                        <a href={`mailto:${sup.email}`} className="text-blue-600 hover:underline">{sup.email}</a>
                                    </div>
                                )}
                                {sup.phone && (
                                    <div className="flex items-center gap-2">
                                        <Phone className="h-4 w-4 text-slate-400 shrink-0" />
                                        <span>{sup.phone}</span>
                                    </div>
                                )}
                                <div className="flex items-center gap-2 text-slate-400">
                                    <Calendar className="h-4 w-4 shrink-0" />
                                    <span>Joined {new Date(sup.createdAt).toLocaleDateString()}</span>
                                </div>
                            </div>

                            <div className="mt-5 border-t border-slate-100 pt-4 flex items-center justify-between text-xs">
                                <span className="inline-flex items-center gap-1 rounded-md bg-slate-100 px-2 py-0.5 text-[11px] font-semibold text-slate-600">
                                    Verified Vendor
                                </span>
                                <Link
                                    to={`/suppliers/${sup.id}`}
                                    className="inline-flex min-h-[40px] sm:min-h-0 items-center gap-1.5 rounded-lg bg-indigo-50 px-3 py-1.5 text-xs font-semibold text-indigo-700 hover:bg-indigo-100 transition touch-manipulation"
                                >
                                    <span>Capabilities & Stock</span>
                                    <ArrowRight className="h-3.5 w-3.5" />
                                </Link>
                            </div>
                        </div>
                    ))}
                </div>
            )}

            {/* Create / Edit Supplier Modal */}
            {permissions.isAdmin && isModalOpen && (
                <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/50 backdrop-blur-sm p-3 sm:p-4">
                    <div className="w-full max-w-md max-h-[90dvh] overflow-y-auto overscroll-contain rounded-2xl border border-slate-200 bg-white p-4 sm:p-6 shadow-2xl">
                        <div className="flex items-center justify-between border-b border-slate-100 pb-4">
                            <h3 className="text-base font-semibold text-slate-900">
                                {editingSupplier ? 'Edit Supplier' : 'Add New Supplier'}
                            </h3>
                            <button
                                type="button"
                                onClick={() => setIsModalOpen(false)}
                                aria-label="Close modal"
                                className="flex h-10 w-10 sm:h-8 sm:w-8 items-center justify-center rounded-lg text-slate-400 hover:bg-slate-100 hover:text-slate-600 touch-manipulation"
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

                        <form onSubmit={handleSaveSupplier} className="mt-4 space-y-4">
                            <div>
                                <label className="block text-xs font-semibold text-slate-700 uppercase tracking-wider mb-1.5">
                                    Supplier Name *
                                </label>
                                <input
                                    type="text"
                                    required
                                    value={name}
                                    onChange={(e) => setName(e.target.value)}
                                    placeholder="e.g. Acme Logistics Global"
                                    className="w-full min-h-[44px] sm:min-h-0 rounded-lg border border-slate-300 px-3.5 py-2.5 text-base sm:text-sm text-slate-900 outline-none focus:border-blue-500"
                                />
                            </div>

                            <div>
                                <label className="block text-xs font-semibold text-slate-700 uppercase tracking-wider mb-1.5">
                                    Email Address
                                </label>
                                <input
                                    type="email"
                                    value={email}
                                    onChange={(e) => setEmail(e.target.value)}
                                    placeholder="vendor@company.com"
                                    className="w-full min-h-[44px] sm:min-h-0 rounded-lg border border-slate-300 px-3.5 py-2.5 text-base sm:text-sm text-slate-900 outline-none focus:border-blue-500"
                                />
                            </div>

                            <div>
                                <label className="block text-xs font-semibold text-slate-700 uppercase tracking-wider mb-1.5">
                                    Phone Number
                                </label>
                                <input
                                    type="tel"
                                    value={phone}
                                    onChange={(e) => setPhone(e.target.value)}
                                    placeholder="+1 555-0199"
                                    className="w-full min-h-[44px] sm:min-h-0 rounded-lg border border-slate-300 px-3.5 py-2.5 text-base sm:text-sm text-slate-900 outline-none focus:border-blue-500"
                                />
                            </div>

                            <div className="flex items-center justify-end gap-3 pt-3 border-t border-slate-100">
                                <button
                                    type="button"
                                    onClick={() => setIsModalOpen(false)}
                                    className="min-h-[44px] sm:min-h-0 rounded-lg border border-slate-300 px-4 py-2 text-xs font-semibold text-slate-700 hover:bg-slate-50 touch-manipulation"
                                >
                                    Cancel
                                </button>
                                <button
                                    type="submit"
                                    disabled={submitting}
                                    className="min-h-[44px] sm:min-h-0 rounded-lg bg-blue-600 px-4 py-2 text-xs font-semibold text-white hover:bg-blue-500 disabled:opacity-60 touch-manipulation"
                                >
                                    {submitting ? 'Saving...' : (editingSupplier ? 'Save Changes' : 'Add Supplier')}
                                </button>
                            </div>
                        </form>
                    </div>
                </div>
            )}

            <DeleteIntegrityModal
                isOpen={Boolean(deleteTarget)}
                entityLabel="Supplier"
                itemName={deleteTarget?.name}
                loadingCheck={deleteChecking}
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

export default SuppliersPage;
