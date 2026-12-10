import { useEffect, useMemo, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import userService from '../services/userService';
import warehouseService from '../services/warehouseService';
import {
    Users,
    UserPlus,
    ShieldCheck,
    Warehouse,
    Search,
    RefreshCw,
    AlertCircle,
    CheckCircle2,
    X,
    Plus,
    Trash2,
    Power,
    PowerOff
} from 'lucide-react';

const WAREHOUSE_ROLE_LABELS = {
    Employee: 'Member',
    Supervisor: 'Supervisor',
    Manager: 'Manager'
};

const WAREHOUSE_ROLE_COLORS = {
    Employee: 'bg-slate-100 text-slate-800 border-slate-300 dark:bg-slate-800 dark:text-slate-100 dark:border-slate-600',
    Supervisor: 'bg-blue-50 text-blue-800 border-blue-200 dark:bg-blue-950/70 dark:text-blue-200 dark:border-blue-700',
    Manager: 'bg-indigo-50 text-indigo-800 border-indigo-200 dark:bg-indigo-950/70 dark:text-indigo-200 dark:border-indigo-700'
};

export const UsersPage = () => {
    const { user: currentUser, permissions } = useAuth();
    const [users, setUsers] = useState([]);
    const [warehouses, setWarehouses] = useState([]);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState('');
    const [feedback, setFeedback] = useState('');
    const [search, setSearch] = useState('');

    // Create User Modal
    const [isCreateOpen, setIsCreateOpen] = useState(false);
    const [fullName, setFullName] = useState('');
    const [email, setEmail] = useState('');
    const [password, setPassword] = useState('');
    const [globalRole, setGlobalRole] = useState('Employee');
    const [initialAssignments, setInitialAssignments] = useState([]);
    const [creating, setCreating] = useState(false);
    const [createError, setCreateError] = useState('');

    // Assign Warehouse Modal
    const [assignTargetUser, setAssignTargetUser] = useState(null);
    const [assignWarehouseId, setAssignWarehouseId] = useState('');
    const [assignRole, setAssignRole] = useState('Employee');
    const [assigning, setAssigning] = useState(false);
    const [assignError, setAssignError] = useState('');

    const loadData = async () => {
        setLoading(true);
        setError('');
        try {
            const [usersData, whData] = await Promise.all([
                userService.getAll(),
                warehouseService.getAll().catch(() => [])
            ]);
            setUsers(usersData || []);
            setWarehouses((whData || []).filter(w => w.isActive));
        } catch (err) {
            console.error('Failed to load users:', err);
            setError(err.response?.data?.message || 'Failed to load users and permissions.');
        } finally {
            setLoading(false);
        }
    };

    useEffect(() => {
        let active = true;
        Promise.all([
            userService.getAll(),
            warehouseService.getAll().catch(() => [])
        ]).then(([usersData, whData]) => {
            if (!active) return;
            setUsers(usersData || []);
            setWarehouses((whData || []).filter(w => w.isActive));
            setLoading(false);
        }).catch((err) => {
            if (!active) return;
            console.error('Failed to load users:', err);
            setError(err.response?.data?.message || 'Failed to load users and permissions.');
            setLoading(false);
        });
        return () => { active = false; };
    }, []);

    const showSuccess = (msg) => {
        setFeedback(msg);
        setTimeout(() => setFeedback(''), 4000);
    };

    const filteredUsers = useMemo(() => {
        const term = search.trim().toLowerCase();
        if (!term) return users;
        return users.filter(u =>
            u.fullName?.toLowerCase().includes(term) ||
            u.email?.toLowerCase().includes(term) ||
            u.globalRole?.toLowerCase().includes(term)
        );
    }, [users, search]);

    const handleToggleInitialWarehouse = (warehouseId) => {
        setInitialAssignments(prev => {
            const exists = prev.find(a => a.warehouseId === warehouseId);
            if (exists) {
                return prev.filter(a => a.warehouseId !== warehouseId);
            }
            return [...prev, { warehouseId, role: 'Employee' }];
        });
    };

    const handleInitialWarehouseRoleChange = (warehouseId, role) => {
        setInitialAssignments(prev =>
            prev.map(a => a.warehouseId === warehouseId ? { ...a, role } : a)
        );
    };

    const handleCreateUser = async (e) => {
        e.preventDefault();
        setCreating(true);
        setCreateError('');
        try {
            const created = await userService.create({
                fullName: fullName.trim(),
                email: email.trim(),
                password,
                globalRole,
                initialAssignments: globalRole === 'Admin' ? [] : initialAssignments
            });
            setIsCreateOpen(false);
            setFullName('');
            setEmail('');
            setPassword('');
            setGlobalRole('Employee');
            setInitialAssignments([]);
            await loadData();
            showSuccess(`User "${created.fullName}" (${created.email}) created successfully.`);
        } catch (err) {
            setCreateError(err.response?.data?.message || 'Failed to create user.');
        } finally {
            setCreating(false);
        }
    };

    const handleChangeGlobalRole = async (targetUser, newRole) => {
        setError('');
        try {
            await userService.changeGlobalRole(targetUser.id, newRole);
            await loadData();
            showSuccess(`Updated ${targetUser.fullName}'s system role to ${newRole === 'Employee' ? 'Member' : newRole}.`);
        } catch (err) {
            setError(err.response?.data?.message || 'Failed to update user role.');
        }
    };

    const handleToggleUserStatus = async (targetUser) => {
        setError('');
        try {
            await userService.changeStatus(targetUser.id, !targetUser.isActive);
            await loadData();
            showSuccess(`${targetUser.fullName} is now ${!targetUser.isActive ? 'Active' : 'Inactive'}.`);
        } catch (err) {
            setError(err.response?.data?.message || 'Failed to update user status.');
        }
    };

    const openAssignModal = (targetUser) => {
        setAssignTargetUser(targetUser);
        const activeAssignedIds = new Set(
            (targetUser.warehouseAssignments || [])
                .filter(a => a.isActive)
                .map(a => a.warehouseId)
        );
        const firstAvailable = warehouses.find(w => !activeAssignedIds.has(w.id));
        setAssignWarehouseId(firstAvailable?.id || warehouses[0]?.id || '');
        setAssignRole('Employee');
        setAssignError('');
    };

    const handleAssignWarehouse = async (e) => {
        e.preventDefault();
        if (!assignTargetUser || !assignWarehouseId) return;
        setAssigning(true);
        setAssignError('');
        try {
            // If an inactive assignment already exists for this warehouse, reactivate & update role
            const existing = (assignTargetUser.warehouseAssignments || []).find(
                a => a.warehouseId === assignWarehouseId
            );
            if (existing) {
                if (!existing.isActive) {
                    await userService.changeWarehouseStatus(existing.assignmentId, true);
                }
                if (existing.role !== assignRole) {
                    await userService.changeWarehouseRole(existing.assignmentId, assignRole);
                }
            } else {
                await userService.assignWarehouse({
                    userId: assignTargetUser.id,
                    warehouseId: assignWarehouseId,
                    role: assignRole
                });
            }
            setAssignTargetUser(null);
            await loadData();
            showSuccess(`Warehouse permission updated for ${assignTargetUser.fullName}.`);
        } catch (err) {
            setAssignError(err.response?.data?.message || 'Failed to assign warehouse permission.');
        } finally {
            setAssigning(false);
        }
    };

    const handleChangeWarehouseRole = async (assignment, newRole) => {
        setError('');
        try {
            await userService.changeWarehouseRole(assignment.assignmentId, newRole);
            await loadData();
            showSuccess(`Updated ${assignment.warehouseName} permission to ${WAREHOUSE_ROLE_LABELS[newRole] || newRole}.`);
        } catch (err) {
            setError(err.response?.data?.message || 'Failed to update warehouse permission.');
        }
    };

    const handleRemoveWarehousePermission = async (targetUser, assignment) => {
        setError('');
        try {
            await userService.changeWarehouseStatus(assignment.assignmentId, false);
            await loadData();
            showSuccess(`Removed ${assignment.warehouseName} access from ${targetUser.fullName}.`);
        } catch (err) {
            setError(err.response?.data?.message || 'Failed to remove warehouse permission.');
        }
    };

    if (!permissions.isAdmin) {
        return (
            <div className="rounded-2xl border border-red-200 bg-red-50 p-6 text-sm text-red-800">
                Administrator access is required to manage users and permissions.
            </div>
        );
    }

    const activeCount = users.filter(u => u.isActive).length;
    const adminCount = users.filter(u => u.globalRole === 'Admin').length;
    const memberCount = users.filter(u => u.globalRole !== 'Admin').length;

    return (
        <div className="space-y-6">
            {/* Header */}
            <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
                <div>
                    <h1 className="text-2xl font-bold tracking-tight text-slate-900 dark:text-slate-100">Users &amp; Permissions</h1>
                    <p className="text-sm text-slate-500 dark:text-slate-400 mt-1">
                        Create team accounts, assign default Member roles, promote Supervisors/Managers, and control warehouse access.
                    </p>
                </div>
                <div className="flex flex-wrap items-center gap-2 sm:gap-2.5">
                    <button
                        type="button"
                        onClick={loadData}
                        disabled={loading}
                        className="inline-flex min-h-[44px] sm:min-h-0 items-center gap-2 rounded-xl border border-slate-300 dark:border-slate-700 bg-white dark:bg-slate-800 px-3.5 py-2 text-xs font-semibold text-slate-700 dark:text-slate-200 shadow-xs hover:bg-slate-50 dark:hover:bg-slate-700 disabled:opacity-60 transition touch-manipulation"
                    >
                        <RefreshCw className={`h-3.5 w-3.5 ${loading ? 'animate-spin text-blue-600 dark:text-blue-400' : ''}`} />
                        <span>Refresh</span>
                    </button>
                    <button
                        type="button"
                        onClick={() => {
                            setCreateError('');
                            setIsCreateOpen(true);
                        }}
                        className="inline-flex min-h-[44px] sm:min-h-0 flex-1 sm:flex-initial justify-center items-center gap-2 rounded-xl bg-blue-600 px-4 py-2 text-xs font-semibold text-white shadow-sm hover:bg-blue-500 transition touch-manipulation"
                    >
                        <UserPlus className="h-4 w-4" />
                        <span>Create User</span>
                    </button>
                </div>
            </div>

            {/* Stats */}
            <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
                <div className="rounded-2xl border border-slate-200 dark:border-slate-700 bg-white dark:bg-slate-900 p-4 shadow-xs flex items-center gap-3.5">
                    <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-blue-50 dark:bg-blue-950/70 text-blue-600 dark:text-blue-400">
                        <Users className="h-5 w-5" />
                    </div>
                    <div>
                        <p className="text-xs font-medium text-slate-500 dark:text-slate-400">Total Users</p>
                        <p className="text-xl font-bold text-slate-900 dark:text-slate-100">{users.length} <span className="text-xs font-normal text-slate-400">({activeCount} active)</span></p>
                    </div>
                </div>
                <div className="rounded-2xl border border-slate-200 dark:border-slate-700 bg-white dark:bg-slate-900 p-4 shadow-xs flex items-center gap-3.5">
                    <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-indigo-50 dark:bg-indigo-950/70 text-indigo-600 dark:text-indigo-400">
                        <ShieldCheck className="h-5 w-5" />
                    </div>
                    <div>
                        <p className="text-xs font-medium text-slate-500 dark:text-slate-400">System Admins</p>
                        <p className="text-xl font-bold text-slate-900 dark:text-slate-100">{adminCount}</p>
                    </div>
                </div>
                <div className="rounded-2xl border border-slate-200 dark:border-slate-700 bg-white dark:bg-slate-900 p-4 shadow-xs flex items-center gap-3.5">
                    <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-emerald-50 dark:bg-emerald-950/70 text-emerald-600 dark:text-emerald-400">
                        <Warehouse className="h-5 w-5" />
                    </div>
                    <div>
                        <p className="text-xs font-medium text-slate-500 dark:text-slate-400">Members &amp; Warehouse Staff</p>
                        <p className="text-xl font-bold text-slate-900 dark:text-slate-100">{memberCount}</p>
                    </div>
                </div>
            </div>

            {error && (
                <div className="flex items-center gap-2.5 rounded-xl border border-red-200 dark:border-red-800 bg-red-50 dark:bg-red-950/60 p-3.5 text-xs text-red-800 dark:text-red-200">
                    <AlertCircle className="h-4 w-4 shrink-0 text-red-600 dark:text-red-400" />
                    <span>{error}</span>
                </div>
            )}

            {feedback && (
                <div className="flex items-center gap-2.5 rounded-xl border border-emerald-200 dark:border-emerald-800 bg-emerald-50 dark:bg-emerald-950/60 p-3.5 text-xs text-emerald-800 dark:text-emerald-200">
                    <CheckCircle2 className="h-4 w-4 shrink-0 text-emerald-600 dark:text-emerald-400" />
                    <span>{feedback}</span>
                </div>
            )}

            {/* Search */}
            <div className="relative max-w-md">
                <Search className="absolute left-3.5 top-1/2 -translate-y-1/2 h-4 w-4 text-slate-400" />
                <input
                    type="text"
                    value={search}
                    onChange={(e) => setSearch(e.target.value)}
                    placeholder="Search users by name, email, or role..."
                    className="w-full min-h-[44px] sm:min-h-0 rounded-xl border border-slate-200 dark:border-slate-700 bg-white dark:bg-slate-900 pl-10 pr-4 py-2.5 text-base sm:text-xs text-slate-900 dark:text-slate-100 placeholder-slate-400 outline-none focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20"
                />
            </div>

            {/* Users Table */}
            <div className="rounded-2xl border border-slate-200 dark:border-slate-700 bg-white dark:bg-slate-900 shadow-sm overflow-hidden">
                <div className="divide-y divide-slate-100 dark:divide-slate-800 md:hidden">
                    {loading ? (
                        <div className="px-4 py-10 text-center text-xs text-slate-400">
                            Loading users...
                        </div>
                    ) : filteredUsers.length === 0 ? (
                        <div className="px-4 py-10 text-center text-xs text-slate-400">
                            No users match your search.
                        </div>
                    ) : (
                        filteredUsers.map((u) => {
                            const isSelf = currentUser?.userId === u.id || currentUser?.email === u.email;
                            const activeAssignments = (u.warehouseAssignments || []).filter(a => a.isActive);
                            return (
                                <div key={u.id} className="space-y-3 p-4">
                                    <div className="flex items-start justify-between gap-2">
                                        <div className="min-w-0">
                                            <div className="font-bold text-sm text-slate-900 dark:text-slate-100 truncate">
                                                {u.fullName || 'Unnamed User'}
                                                {isSelf && <span className="ml-2 rounded-full bg-blue-50 dark:bg-blue-950/70 px-2 py-0.5 text-[10px] font-semibold text-blue-700 dark:text-blue-300 border border-blue-200 dark:border-blue-700">You</span>}
                                            </div>
                                            <div className="text-xs text-slate-500 dark:text-slate-400 truncate">{u.email}</div>
                                        </div>
                                        <span
                                            className={`shrink-0 inline-flex items-center rounded-full px-2.5 py-0.5 text-[11px] font-bold border ${
                                                u.isActive
                                                    ? 'bg-emerald-50 text-emerald-700 border-emerald-200 dark:bg-emerald-950/70 dark:text-emerald-200 dark:border-emerald-700'
                                                    : 'bg-slate-100 text-slate-600 border-slate-200 dark:bg-slate-800 dark:text-slate-300 dark:border-slate-600'
                                            }`}
                                        >
                                            {u.isActive ? 'Active' : 'Inactive'}
                                        </span>
                                    </div>
                                    <div className="flex flex-wrap items-center justify-between gap-2">
                                        <select
                                            value={u.globalRole === 'Admin' ? 'Admin' : 'Employee'}
                                            disabled={isSelf}
                                            onChange={(e) => handleChangeGlobalRole(u, e.target.value)}
                                            className="min-h-[40px] rounded-lg border border-slate-300 dark:border-slate-600 bg-white dark:bg-slate-800 px-2.5 py-1.5 text-base sm:text-xs font-semibold text-slate-800 dark:text-slate-100 disabled:opacity-60 outline-none"
                                        >
                                            <option value="Employee">Member (Standard)</option>
                                            <option value="Admin">System Admin (All Access)</option>
                                        </select>
                                        <button
                                            type="button"
                                            disabled={isSelf}
                                            onClick={() => handleToggleUserStatus(u)}
                                            className={`inline-flex min-h-[40px] items-center gap-1 rounded-lg px-3 py-1.5 text-xs font-semibold border transition disabled:opacity-40 touch-manipulation ${
                                                u.isActive
                                                    ? 'border-amber-200 bg-amber-50 text-amber-800 dark:border-amber-700 dark:bg-amber-950/60 dark:text-amber-200'
                                                    : 'border-emerald-200 bg-emerald-50 text-emerald-800 dark:border-emerald-700 dark:bg-emerald-950/60 dark:text-emerald-200'
                                            }`}
                                        >
                                            {u.isActive ? <PowerOff className="h-3.5 w-3.5" /> : <Power className="h-3.5 w-3.5" />}
                                            <span>{u.isActive ? 'Deactivate' : 'Activate'}</span>
                                        </button>
                                    </div>
                                    {u.globalRole === 'Admin' ? (
                                        <span className="inline-flex items-center gap-1.5 rounded-lg bg-indigo-50 dark:bg-indigo-950/70 px-2.5 py-1 text-[11px] font-semibold text-indigo-700 dark:text-indigo-200 border border-indigo-200 dark:border-indigo-700">
                                            <ShieldCheck className="h-3.5 w-3.5" />
                                            Full Access to All Warehouses
                                        </span>
                                    ) : (
                                        <div className="space-y-2">
                                            {activeAssignments.length > 0 && (
                                                <div className="flex flex-wrap gap-2">
                                                    {activeAssignments.map((a) => (
                                                        <div
                                                            key={a.assignmentId}
                                                            className={`inline-flex items-center gap-1.5 rounded-lg border px-2.5 py-1 text-xs font-medium ${WAREHOUSE_ROLE_COLORS[a.role] || WAREHOUSE_ROLE_COLORS.Employee}`}
                                                        >
                                                            <span className="font-semibold">{a.warehouseName}</span>
                                                            <select
                                                                value={a.role}
                                                                onChange={(e) => handleChangeWarehouseRole(a, e.target.value)}
                                                                className="min-h-[36px] rounded bg-white/90 dark:bg-slate-900 px-1.5 py-0.5 text-base sm:text-[11px] font-bold text-slate-800 dark:text-slate-100 border border-slate-200 dark:border-slate-600 outline-none"
                                                            >
                                                                <option value="Employee">Member</option>
                                                                <option value="Supervisor">Supervisor</option>
                                                                <option value="Manager">Manager</option>
                                                            </select>
                                                            <button
                                                                type="button"
                                                                onClick={() => handleRemoveWarehousePermission(u, a)}
                                                                aria-label={`Remove ${a.warehouseName} permission`}
                                                                className="flex h-8 w-8 items-center justify-center rounded text-slate-500 dark:text-slate-300 hover:bg-red-100 dark:hover:bg-red-900/60 hover:text-red-700 touch-manipulation"
                                                            >
                                                                <Trash2 className="h-3.5 w-3.5" />
                                                            </button>
                                                        </div>
                                                    ))}
                                                </div>
                                            )}
                                            <button
                                                type="button"
                                                onClick={() => openAssignModal(u)}
                                                className="inline-flex min-h-[40px] items-center gap-1.5 rounded-lg border border-dashed border-blue-300 dark:border-blue-600 bg-blue-50/50 dark:bg-blue-950/40 px-3 py-1.5 text-xs font-semibold text-blue-700 dark:text-blue-300 touch-manipulation"
                                            >
                                                <Plus className="h-3.5 w-3.5" />
                                                <span>Grant Warehouse Permission</span>
                                            </button>
                                        </div>
                                    )}
                                </div>
                            );
                        })
                    )}
                </div>
                <div className="hidden md:block overflow-x-auto">
                    <table className="w-full text-left text-xs">
                        <thead className="bg-slate-50 dark:bg-slate-800/80 border-b border-slate-200 dark:border-slate-700 text-slate-500 dark:text-slate-300 font-semibold uppercase tracking-wider">
                            <tr>
                                <th className="px-5 py-3.5">User</th>
                                <th className="px-5 py-3.5">System Role</th>
                                <th className="px-5 py-3.5">Warehouse Permissions</th>
                                <th className="px-5 py-3.5 text-center">Status</th>
                                <th className="px-5 py-3.5 text-right">Actions</th>
                            </tr>
                        </thead>
                        <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
                            {loading ? (
                                <tr>
                                    <td colSpan={5} className="px-5 py-10 text-center text-slate-400">
                                        Loading users...
                                    </td>
                                </tr>
                            ) : filteredUsers.length === 0 ? (
                                <tr>
                                    <td colSpan={5} className="px-5 py-10 text-center text-slate-400">
                                        No users match your search.
                                    </td>
                                </tr>
                            ) : (
                                filteredUsers.map((u) => {
                                    const isSelf = currentUser?.userId === u.id || currentUser?.email === u.email;
                                    const activeAssignments = (u.warehouseAssignments || []).filter(a => a.isActive);
                                    return (
                                        <tr key={u.id} className="hover:bg-slate-50/60 dark:hover:bg-slate-800/50 transition align-top">
                                            <td className="px-5 py-4">
                                                <div className="font-bold text-sm text-slate-900 dark:text-slate-100">
                                                    {u.fullName || 'Unnamed User'}
                                                    {isSelf && <span className="ml-2 rounded-full bg-blue-50 dark:bg-blue-950/70 px-2 py-0.5 text-[10px] font-semibold text-blue-700 dark:text-blue-300 border border-blue-200 dark:border-blue-700">You</span>}
                                                </div>
                                                <div className="text-xs text-slate-500 dark:text-slate-400 mt-0.5">{u.email}</div>
                                            </td>
                                            <td className="px-5 py-4">
                                                <select
                                                    value={u.globalRole === 'Admin' ? 'Admin' : 'Employee'}
                                                    disabled={isSelf}
                                                    onChange={(e) => handleChangeGlobalRole(u, e.target.value)}
                                                    title={isSelf ? 'You cannot demote your own Admin account' : 'Change system role'}
                                                    className="rounded-lg border border-slate-300 dark:border-slate-600 bg-white dark:bg-slate-800 px-2.5 py-1.5 text-xs font-semibold text-slate-800 dark:text-slate-100 disabled:opacity-60 focus:border-blue-500 outline-none"
                                                >
                                                    <option value="Employee">Member (Standard)</option>
                                                    <option value="Admin">System Admin (All Access)</option>
                                                </select>
                                            </td>
                                            <td className="px-5 py-4">
                                                {u.globalRole === 'Admin' ? (
                                                    <span className="inline-flex items-center gap-1.5 rounded-lg bg-indigo-50 dark:bg-indigo-950/70 px-2.5 py-1 text-[11px] font-semibold text-indigo-700 dark:text-indigo-200 border border-indigo-200 dark:border-indigo-700">
                                                        <ShieldCheck className="h-3.5 w-3.5" />
                                                        Full Access to All Warehouses
                                                    </span>
                                                ) : (
                                                    <div className="space-y-2">
                                                        {activeAssignments.length === 0 ? (
                                                            <span className="text-[11px] text-slate-400 italic">No warehouse permissions assigned</span>
                                                        ) : (
                                                            <div className="flex flex-wrap gap-2">
                                                                {activeAssignments.map((a) => (
                                                                    <div
                                                                        key={a.assignmentId}
                                                                        className={`inline-flex items-center gap-1.5 rounded-lg border px-2.5 py-1 text-[11px] font-medium ${WAREHOUSE_ROLE_COLORS[a.role] || WAREHOUSE_ROLE_COLORS.Employee}`}
                                                                    >
                                                                        <span className="font-semibold">{a.warehouseName}</span>
                                                                        <select
                                                                            value={a.role}
                                                                            onChange={(e) => handleChangeWarehouseRole(a, e.target.value)}
                                                                            className="rounded bg-white/90 dark:bg-slate-900 px-1.5 py-0.5 text-[11px] font-bold text-slate-800 dark:text-slate-100 border border-slate-200 dark:border-slate-600 outline-none"
                                                                        >
                                                                            <option value="Employee">Member</option>
                                                                            <option value="Supervisor">Supervisor</option>
                                                                            <option value="Manager">Manager</option>
                                                                        </select>
                                                                        <button
                                                                            type="button"
                                                                            onClick={() => handleRemoveWarehousePermission(u, a)}
                                                                            title={`Remove ${a.warehouseName} access`}
                                                                            className="rounded p-0.5 text-slate-500 dark:text-slate-300 hover:bg-red-100 dark:hover:bg-red-900/60 hover:text-red-700 dark:hover:text-red-200 transition"
                                                                        >
                                                                            <Trash2 className="h-3 w-3" />
                                                                        </button>
                                                                    </div>
                                                                ))}
                                                            </div>
                                                        )}
                                                        <div>
                                                            <button
                                                                type="button"
                                                                onClick={() => openAssignModal(u)}
                                                                className="inline-flex items-center gap-1 rounded-lg border border-dashed border-blue-300 dark:border-blue-600 bg-blue-50/50 dark:bg-blue-950/40 px-2.5 py-1 text-[11px] font-semibold text-blue-700 dark:text-blue-300 hover:bg-blue-100 dark:hover:bg-blue-900/50 transition"
                                                            >
                                                                <Plus className="h-3 w-3" />
                                                                <span>Grant Warehouse Permission</span>
                                                            </button>
                                                        </div>
                                                    </div>
                                                )}
                                            </td>
                                            <td className="px-5 py-4 text-center">
                                                <span
                                                    className={`inline-flex items-center rounded-full px-2.5 py-0.5 text-[11px] font-bold border ${
                                                        u.isActive
                                                            ? 'bg-emerald-50 text-emerald-700 border-emerald-200 dark:bg-emerald-950/70 dark:text-emerald-200 dark:border-emerald-700'
                                                            : 'bg-slate-100 text-slate-600 border-slate-200 dark:bg-slate-800 dark:text-slate-300 dark:border-slate-600'
                                                    }`}
                                                >
                                                    {u.isActive ? 'Active' : 'Inactive'}
                                                </span>
                                            </td>
                                            <td className="px-5 py-4 text-right">
                                                <button
                                                    type="button"
                                                    disabled={isSelf}
                                                    onClick={() => handleToggleUserStatus(u)}
                                                    title={isSelf ? 'Cannot deactivate your own account' : (u.isActive ? 'Deactivate user' : 'Activate user')}
                                                    className={`inline-flex items-center gap-1 rounded-lg px-2.5 py-1.5 text-[11px] font-semibold border transition disabled:opacity-40 ${
                                                        u.isActive
                                                            ? 'border-amber-200 bg-amber-50 text-amber-800 hover:bg-amber-100 dark:border-amber-700 dark:bg-amber-950/60 dark:text-amber-200 dark:hover:bg-amber-900/60'
                                                            : 'border-emerald-200 bg-emerald-50 text-emerald-800 hover:bg-emerald-100 dark:border-emerald-700 dark:bg-emerald-950/60 dark:text-emerald-200 dark:hover:bg-emerald-900/60'
                                                    }`}
                                                >
                                                    {u.isActive ? <PowerOff className="h-3.5 w-3.5" /> : <Power className="h-3.5 w-3.5" />}
                                                    <span>{u.isActive ? 'Deactivate' : 'Activate'}</span>
                                                </button>
                                            </td>
                                        </tr>
                                    );
                                })
                            )}
                        </tbody>
                    </table>
                </div>
            </div>

            {/* Create User Modal */}
            {isCreateOpen && (
                <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/55 backdrop-blur-sm p-3 sm:p-4">
                    <div className="w-full max-w-lg rounded-2xl border border-slate-200 dark:border-slate-700 bg-white dark:bg-slate-900 p-4 sm:p-6 shadow-2xl max-h-[90dvh] overflow-y-auto overscroll-contain">
                        <div className="flex items-center justify-between border-b border-slate-100 dark:border-slate-800 pb-4">
                            <div className="flex items-center gap-2">
                                <UserPlus className="h-5 w-5 text-blue-600 dark:text-blue-400" />
                                <h3 className="text-base font-bold text-slate-900 dark:text-slate-100">Create New User</h3>
                            </div>
                            <button
                                type="button"
                                onClick={() => setIsCreateOpen(false)}
                                aria-label="Close modal"
                                className="flex h-10 w-10 sm:h-8 sm:w-8 items-center justify-center rounded-lg text-slate-400 hover:bg-slate-100 hover:text-slate-600 dark:hover:bg-slate-800 dark:hover:text-slate-200 transition touch-manipulation"
                            >
                                <X className="h-5 w-5" />
                            </button>
                        </div>

                        {createError && (
                            <div className="mt-4 flex items-start gap-2 rounded-xl border border-red-200 dark:border-red-800 bg-red-50 dark:bg-red-950/60 p-3 text-xs text-red-700 dark:text-red-200">
                                <AlertCircle className="h-4 w-4 shrink-0 mt-0.5" />
                                <span>{createError}</span>
                            </div>
                        )}

                        <form onSubmit={handleCreateUser} className="mt-4 space-y-4">
                            <div>
                                <label className="block text-xs font-semibold text-slate-700 dark:text-slate-300 uppercase tracking-wider mb-1.5">
                                    Full Name *
                                </label>
                                <input
                                    type="text"
                                    required
                                    minLength={2}
                                    value={fullName}
                                    onChange={(e) => setFullName(e.target.value)}
                                    placeholder="e.g. Sara Al-Mansoor"
                                    className="w-full min-h-[44px] sm:min-h-0 rounded-xl border border-slate-300 dark:border-slate-600 bg-white dark:bg-slate-800 px-3.5 py-2 text-base sm:text-xs text-slate-900 dark:text-slate-100 outline-none focus:border-blue-500"
                                />
                            </div>

                            <div>
                                <label className="block text-xs font-semibold text-slate-700 dark:text-slate-300 uppercase tracking-wider mb-1.5">
                                    Email Address *
                                </label>
                                <input
                                    type="email"
                                    required
                                    value={email}
                                    onChange={(e) => setEmail(e.target.value)}
                                    placeholder="sara@company.com"
                                    className="w-full min-h-[44px] sm:min-h-0 rounded-xl border border-slate-300 dark:border-slate-600 bg-white dark:bg-slate-800 px-3.5 py-2 text-base sm:text-xs text-slate-900 dark:text-slate-100 outline-none focus:border-blue-500"
                                />
                            </div>

                            <div>
                                <label className="block text-xs font-semibold text-slate-700 dark:text-slate-300 uppercase tracking-wider mb-1.5">
                                    Initial Password *
                                </label>
                                <input
                                    type="password"
                                    required
                                    minLength={8}
                                    value={password}
                                    onChange={(e) => setPassword(e.target.value)}
                                    placeholder="Min 8 chars, upper, lower, digit, symbol"
                                    className="w-full min-h-[44px] sm:min-h-0 rounded-xl border border-slate-300 dark:border-slate-600 bg-white dark:bg-slate-800 px-3.5 py-2 text-base sm:text-xs text-slate-900 dark:text-slate-100 outline-none focus:border-blue-500"
                                />
                            </div>

                            <div>
                                <label className="block text-xs font-semibold text-slate-700 dark:text-slate-300 uppercase tracking-wider mb-1.5">
                                    Account Role *
                                </label>
                                <select
                                    value={globalRole}
                                    onChange={(e) => setGlobalRole(e.target.value)}
                                    className="w-full min-h-[44px] sm:min-h-0 rounded-xl border border-slate-300 dark:border-slate-600 bg-white dark:bg-slate-800 px-3.5 py-2 text-base sm:text-xs font-semibold text-slate-900 dark:text-slate-100 outline-none focus:border-blue-500"
                                >
                                    <option value="Employee">Member (Default system permissions + assigned warehouses)</option>
                                    <option value="Admin">System Admin (Full access across all warehouses &amp; settings)</option>
                                </select>
                            </div>

                            {globalRole !== 'Admin' && warehouses.length > 0 && (
                                <div className="space-y-2 rounded-xl border border-slate-200 dark:border-slate-700 bg-slate-50/70 dark:bg-slate-800/60 p-3.5">
                                    <p className="text-xs font-bold text-slate-800 dark:text-slate-200">
                                        Warehouse Permissions (Optional — defaults to Member)
                                    </p>
                                    <div className="space-y-2 max-h-44 overflow-y-auto overscroll-contain pr-1">
                                        {warehouses.map((wh) => {
                                            const selected = initialAssignments.find(a => a.warehouseId === wh.id);
                                            return (
                                                <div key={wh.id} className="flex flex-wrap items-center justify-between gap-2 rounded-lg bg-white dark:bg-slate-900 border border-slate-200 dark:border-slate-700 px-3 py-2">
                                                    <label className="flex min-h-[36px] items-center gap-2 text-xs font-medium text-slate-800 dark:text-slate-200 cursor-pointer touch-manipulation">
                                                        <input
                                                            type="checkbox"
                                                            checked={Boolean(selected)}
                                                            onChange={() => handleToggleInitialWarehouse(wh.id)}
                                                            className="h-4 w-4 rounded border-slate-300 dark:border-slate-600 text-blue-600 focus:ring-blue-500"
                                                        />
                                                        <span>{wh.name} <span className="font-mono text-slate-400">({wh.code})</span></span>
                                                    </label>
                                                    {selected && (
                                                        <select
                                                            value={selected.role}
                                                            onChange={(e) => handleInitialWarehouseRoleChange(wh.id, e.target.value)}
                                                            className="min-h-[38px] sm:min-h-0 rounded-lg border border-slate-300 dark:border-slate-600 bg-white dark:bg-slate-800 px-2 py-1 text-base sm:text-[11px] font-semibold text-slate-800 dark:text-slate-100 outline-none"
                                                        >
                                                            <option value="Employee">Member (Default)</option>
                                                            <option value="Supervisor">Supervisor</option>
                                                            <option value="Manager">Manager</option>
                                                        </select>
                                                    )}
                                                </div>
                                            );
                                        })}
                                    </div>
                                </div>
                            )}

                            <div className="flex justify-end gap-2 pt-3 border-t border-slate-100 dark:border-slate-800">
                                <button
                                    type="button"
                                    onClick={() => setIsCreateOpen(false)}
                                    className="min-h-[44px] sm:min-h-0 rounded-xl border border-slate-300 dark:border-slate-600 px-4 py-2 text-xs font-semibold text-slate-700 dark:text-slate-200 hover:bg-slate-50 dark:hover:bg-slate-800 transition touch-manipulation"
                                >
                                    Cancel
                                </button>
                                <button
                                    type="submit"
                                    disabled={creating}
                                    className="min-h-[44px] sm:min-h-0 rounded-xl bg-blue-600 px-5 py-2 text-xs font-semibold text-white shadow-sm hover:bg-blue-500 disabled:opacity-60 transition touch-manipulation"
                                >
                                    {creating ? 'Creating...' : 'Create User'}
                                </button>
                            </div>
                        </form>
                    </div>
                </div>
            )}

            {/* Grant Warehouse Permission Modal */}
            {assignTargetUser && (
                <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/55 backdrop-blur-sm p-3 sm:p-4">
                    <div className="w-full max-w-md max-h-[90dvh] overflow-y-auto overscroll-contain rounded-2xl border border-slate-200 dark:border-slate-700 bg-white dark:bg-slate-900 p-4 sm:p-6 shadow-2xl">
                        <div className="flex items-center justify-between border-b border-slate-100 dark:border-slate-800 pb-4">
                            <div>
                                <h3 className="text-base font-bold text-slate-900 dark:text-slate-100">Grant Warehouse Permission</h3>
                                <p className="text-xs text-slate-500 dark:text-slate-400 mt-0.5">{assignTargetUser.fullName} ({assignTargetUser.email})</p>
                            </div>
                            <button
                                type="button"
                                onClick={() => setAssignTargetUser(null)}
                                aria-label="Close modal"
                                className="flex h-10 w-10 sm:h-8 sm:w-8 items-center justify-center rounded-lg text-slate-400 hover:bg-slate-100 hover:text-slate-600 dark:hover:bg-slate-800 dark:hover:text-slate-200 transition touch-manipulation"
                            >
                                <X className="h-5 w-5" />
                            </button>
                        </div>

                        {assignError && (
                            <div className="mt-4 flex items-start gap-2 rounded-xl border border-red-200 dark:border-red-800 bg-red-50 dark:bg-red-950/60 p-3 text-xs text-red-700 dark:text-red-200">
                                <AlertCircle className="h-4 w-4 shrink-0 mt-0.5" />
                                <span>{assignError}</span>
                            </div>
                        )}

                        <form onSubmit={handleAssignWarehouse} className="mt-4 space-y-4">
                            <div>
                                <label className="block text-xs font-semibold text-slate-700 dark:text-slate-300 uppercase tracking-wider mb-1.5">
                                    Warehouse *
                                </label>
                                <select
                                    required
                                    value={assignWarehouseId}
                                    onChange={(e) => setAssignWarehouseId(e.target.value)}
                                    className="w-full min-h-[44px] sm:min-h-0 rounded-xl border border-slate-300 dark:border-slate-600 bg-white dark:bg-slate-800 px-3.5 py-2 text-base sm:text-xs text-slate-900 dark:text-slate-100 outline-none focus:border-blue-500"
                                >
                                    {warehouses.map((wh) => (
                                        <option key={wh.id} value={wh.id}>
                                            {wh.name} ({wh.code})
                                        </option>
                                    ))}
                                </select>
                            </div>

                            <div>
                                <label className="block text-xs font-semibold text-slate-700 dark:text-slate-300 uppercase tracking-wider mb-1.5">
                                    Permission Role *
                                </label>
                                <select
                                    value={assignRole}
                                    onChange={(e) => setAssignRole(e.target.value)}
                                    className="w-full min-h-[44px] sm:min-h-0 rounded-xl border border-slate-300 dark:border-slate-600 bg-white dark:bg-slate-800 px-3.5 py-2 text-base sm:text-xs font-semibold text-slate-900 dark:text-slate-100 outline-none focus:border-blue-500"
                                >
                                    <option value="Employee">Member (View inventory, orders, counts, forecasts)</option>
                                    <option value="Supervisor">Supervisor (Create/edit orders, movements, audit logs)</option>
                                    <option value="Manager">Manager (Approve stock counts &amp; full warehouse control)</option>
                                </select>
                            </div>

                            <div className="flex justify-end gap-2 pt-3 border-t border-slate-100 dark:border-slate-800">
                                <button
                                    type="button"
                                    onClick={() => setAssignTargetUser(null)}
                                    className="min-h-[44px] sm:min-h-0 rounded-xl border border-slate-300 dark:border-slate-600 px-4 py-2 text-xs font-semibold text-slate-700 dark:text-slate-200 hover:bg-slate-50 dark:hover:bg-slate-800 transition touch-manipulation"
                                >
                                    Cancel
                                </button>
                                <button
                                    type="submit"
                                    disabled={assigning}
                                    className="min-h-[44px] sm:min-h-0 rounded-xl bg-blue-600 px-5 py-2 text-xs font-semibold text-white shadow-sm hover:bg-blue-500 disabled:opacity-60 transition touch-manipulation"
                                >
                                    {assigning ? 'Saving...' : 'Grant Permission'}
                                </button>
                            </div>
                        </form>
                    </div>
                </div>
            )}
        </div>
    );
};

export default UsersPage;
