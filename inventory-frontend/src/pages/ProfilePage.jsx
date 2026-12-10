import { useState } from 'react';
import { KeyRound, ShieldCheck, UserRound, Warehouse } from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { profileService } from '../services/profileService';

const panel = 'rounded-2xl border border-slate-200 bg-white p-5 shadow-sm sm:p-6 dark:border-slate-700';
const button = 'min-h-[44px] w-full sm:w-auto rounded-lg bg-blue-700 px-4 py-2.5 text-sm font-semibold text-white transition hover:bg-blue-800 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-blue-600 disabled:opacity-60 touch-manipulation';

function errorMessages(error, fallback) {
    const { data, status } = error.response || {};
    if (status === 401) return ['Your session has expired. Sign in again to continue.'];
    if (status === 403) return ['This account cannot access profile settings.'];
    if (Array.isArray(data?.errors)) return data.errors;
    if (data?.errors) return Object.values(data.errors).flat();
    return [fallback];
}

function Feedback({ notice }) {
    if (!notice) return null;

    return (
        <div role={notice.error ? 'alert' : 'status'} className={notice.error
            ? 'rounded-lg bg-red-50 px-3 py-2 text-sm text-red-800 dark:bg-red-950/40 dark:text-red-300'
            : 'rounded-lg bg-emerald-50 px-3 py-2 text-sm text-emerald-800 dark:bg-emerald-950/40 dark:text-emerald-300'}>
            {notice.messages.map((message) => <p key={message}>{message}</p>)}
        </div>
    );
}

function Field({ id, label, hint, ...input }) {
    return (
        <div>
            <label htmlFor={id} className="mb-1.5 block text-sm font-medium">{label}</label>
            <input id={id} {...input} aria-describedby={hint ? `${id}-hint` : undefined}
                className="w-full min-h-[44px] sm:min-h-0 rounded-lg border border-slate-300 bg-transparent px-3 py-2.5 text-base sm:text-sm focus-visible:outline-2 focus-visible:outline-blue-600 disabled:opacity-60 dark:border-slate-600" />
            {hint && <p id={`${id}-hint`} className="mt-1.5 text-xs text-slate-600 dark:text-slate-400">{hint}</p>}
        </div>
    );
}

function WarehouseAccess({ profile }) {
    return (
        <section className={panel} aria-labelledby="warehouse-access-heading">
            <div className="mb-4 flex items-center gap-2">
                <Warehouse size={19} className="text-blue-700 dark:text-blue-400" aria-hidden="true" />
                <h2 id="warehouse-access-heading" className="text-lg font-semibold">Warehouse access</h2>
            </div>
            {profile.hasGlobalAccess && (
                <p className="mb-4 flex items-center gap-2 rounded-lg bg-blue-50 p-3 text-sm font-medium text-blue-900 dark:bg-blue-950/40 dark:text-blue-200">
                    <ShieldCheck size={18} className="shrink-0" aria-hidden="true" />
                    Global Admin access to all warehouses
                </p>
            )}
            {profile.warehouseAssignments.length === 0 ? (
                !profile.hasGlobalAccess && (
                    <p className="text-sm text-slate-600 dark:text-slate-400">You have no warehouse assignments.</p>
                )
            ) : (
                <div className="overflow-x-auto">
                    <table className="w-full text-left text-sm">
                        <thead className="border-b border-slate-200 text-slate-600 dark:border-slate-700 dark:text-slate-300">
                            <tr>
                                <th scope="col" className="py-2 pr-2 font-medium">Warehouse</th>
                                <th scope="col" className="py-2 pr-2 font-medium">Role</th>
                                <th scope="col" className="py-2 font-medium">Status</th>
                            </tr>
                        </thead>
                        <tbody className="divide-y divide-slate-200 dark:divide-slate-700">
                            {profile.warehouseAssignments.map((assignment) => (
                                <tr key={assignment.warehouseId}>
                                    <th scope="row" className="wrap-break-word py-3 pr-2 font-medium">{assignment.warehouseName}</th>
                                    <td className="py-3 pr-2">{assignment.role}</td>
                                    <td className="py-3">
                                        <span className={assignment.isActive
                                            ? 'rounded-md bg-emerald-50 px-2 py-0.5 text-xs font-semibold text-emerald-800 dark:bg-emerald-950/50 dark:text-emerald-300'
                                            : 'rounded-md bg-slate-100 px-2 py-0.5 text-xs font-semibold text-slate-700 dark:text-slate-300'}>
                                            {assignment.isActive ? 'Active' : 'Inactive'}
                                        </span>
                                        {!assignment.isWarehouseActive && (
                                            <span className="mt-1 block text-xs text-slate-600 dark:text-slate-400">Warehouse inactive</span>
                                        )}
                                    </td>
                                </tr>
                            ))}
                        </tbody>
                    </table>
                </div>
            )}
        </section>
    );
}

function ProfileSettings({ initialProfile }) {
    const { token, user, updateProfile } = useAuth();
    const [username, setUsername] = useState(initialProfile.username);
    const [email, setEmail] = useState(initialProfile.email);
    const [displayName, setDisplayName] = useState(initialProfile.displayName ?? user?.fullName ?? '');
    const [emailPassword, setEmailPassword] = useState('');
    const [currentPassword, setCurrentPassword] = useState('');
    const [newPassword, setNewPassword] = useState('');
    const [confirmPassword, setConfirmPassword] = useState('');
    const [accountNotice, setAccountNotice] = useState(null);
    const [passwordNotice, setPasswordNotice] = useState(null);
    const [saving, setSaving] = useState(null);
    const currentDisplayName = initialProfile.displayName ?? user?.fullName ?? '';
    const isLockedDemoAccount = (initialProfile.email || '').trim().toLowerCase() === 'user@gmail.com';
    const emailChanged = email.trim() !== initialProfile.email;
    const accountChanged = emailChanged || username.trim() !== initialProfile.username || displayName.trim() !== currentDisplayName;

    async function saveAccount(event) {
        event.preventDefault();
        setAccountNotice(null);
        setSaving('account');
        try {
            const result = await profileService.update({
                username: username.trim(),
                email: email.trim(),
                displayName: displayName.trim(),
                currentPassword: emailChanged ? emailPassword : undefined
            });
            updateProfile(result.profile, result.session, token);
            setUsername(result.profile.username);
            setEmail(result.profile.email);
            setDisplayName(result.profile.displayName ?? currentDisplayName);
            setEmailPassword('');
            setAccountNotice({ messages: [emailChanged
                ? 'Account updated. Use your new email the next time you sign in.'
                : 'Account information updated.'] });
        } catch (error) {
            setAccountNotice({ error: true, messages: errorMessages(error, 'Could not update your account. Try again.') });
        } finally {
            setSaving(null);
        }
    }

    async function savePassword(event) {
        event.preventDefault();
        setPasswordNotice(null);
        if (newPassword !== confirmPassword) {
            setPasswordNotice({ error: true, messages: ['The new passwords do not match.'] });
            return;
        }
        setSaving('password');
        try {
            await profileService.changePassword({ currentPassword, newPassword });
            setCurrentPassword('');
            setNewPassword('');
            setConfirmPassword('');
            setPasswordNotice({ messages: ['Password changed successfully.'] });
        } catch (error) {
            setPasswordNotice({ error: true, messages: errorMessages(error, 'Could not change your password. Try again.') });
        } finally {
            setSaving(null);
        }
    }

    return (
        <div className="grid items-start gap-5 xl:grid-cols-[minmax(0,1fr)_minmax(0,0.9fr)]">
            <div className="space-y-5">
                {isLockedDemoAccount && (
                    <div role="status" className="rounded-2xl border border-amber-300/80 bg-amber-50 px-4 py-3 text-sm font-medium text-amber-900 dark:border-amber-700/60 dark:bg-amber-950/40 dark:text-amber-200">
                        Shared demo account: display name, username, email, and password are locked and cannot be modified.
                    </div>
                )}
                <section className={panel} aria-labelledby="account-heading">
                    <div className="mb-4 flex items-center gap-2">
                        <UserRound size={19} className="text-blue-700 dark:text-blue-400" aria-hidden="true" />
                        <h2 id="account-heading" className="text-lg font-semibold">Account information</h2>
                    </div>
                    <form onSubmit={saveAccount} className="space-y-4">
                        <fieldset disabled={saving !== null || isLockedDemoAccount} className="space-y-4">
                            <Field id="profile-display-name" label="Display name" autoComplete="name" required maxLength={150}
                                hint="Shown in the application header." value={displayName} onChange={(event) => setDisplayName(event.target.value)} />
                            <Field id="profile-username" label="Username" autoComplete="username" required maxLength={256}
                                hint="Your unique account identifier."
                                value={username} onChange={(event) => setUsername(event.target.value)} />
                            <Field id="profile-email" label="Email" type="email" autoComplete="email" required maxLength={256}
                                hint="Use this email to sign in." value={email} onChange={(event) => {
                                    setEmail(event.target.value);
                                    if (event.target.value.trim() === initialProfile.email) setEmailPassword('');
                                }} />
                            {emailChanged && (
                                <Field id="profile-email-password" label="Current password" type="password" autoComplete="current-password"
                                    hint="Confirm your password to change your sign-in email." required
                                    value={emailPassword} onChange={(event) => setEmailPassword(event.target.value)} />
                            )}
                        </fieldset>
                        <Feedback notice={accountNotice} />
                        <button className={button} type="submit" disabled={isLockedDemoAccount || !accountChanged || saving !== null}>
                            {saving === 'account' ? 'Saving…' : 'Save changes'}
                        </button>
                    </form>
                </section>

                <section className={panel} aria-labelledby="password-heading">
                    <div className="mb-4 flex items-center gap-2">
                        <KeyRound size={19} className="text-blue-700 dark:text-blue-400" aria-hidden="true" />
                        <h2 id="password-heading" className="text-lg font-semibold">Change password</h2>
                    </div>
                    <form onSubmit={savePassword} className="space-y-4">
                        <fieldset disabled={saving !== null || isLockedDemoAccount} className="space-y-4">
                            <Field id="profile-current-password" label="Current password" type="password" autoComplete="current-password"
                                required value={currentPassword} onChange={(event) => setCurrentPassword(event.target.value)} />
                            <Field id="profile-new-password" label="New password" type="password" autoComplete="new-password"
                                required value={newPassword} onChange={(event) => setNewPassword(event.target.value)} />
                            <Field id="profile-confirm-password" label="Confirm new password" type="password" autoComplete="new-password"
                                required value={confirmPassword} onChange={(event) => setConfirmPassword(event.target.value)} />
                        </fieldset>
                        <Feedback notice={passwordNotice} />
                        <button className={button} type="submit" disabled={isLockedDemoAccount || saving !== null}>
                            {saving === 'password' ? 'Updating…' : 'Update password'}
                        </button>
                    </form>
                </section>
            </div>

            <WarehouseAccess profile={initialProfile} />
        </div>
    );
}

export default function ProfilePage() {
    const { profile, user } = useAuth();
    const name = profile.displayName ?? user?.fullName ?? '';
    const initials = name.trim().split(/\s+/).filter(Boolean).slice(0, 2).map(word => word[0]).join('').toUpperCase();

    return (
        <div className="mx-auto max-w-6xl space-y-6">
            <header className="flex flex-wrap items-center gap-4 rounded-2xl border border-slate-200 bg-white p-5 shadow-sm sm:p-7 dark:border-slate-700">
                <div aria-hidden="true" className="grid size-14 shrink-0 place-items-center rounded-2xl bg-blue-100 text-xl font-semibold text-blue-800 dark:bg-blue-950/70 dark:text-blue-200">
                    {initials || <UserRound size={24} />}
                </div>
                <div className="min-w-0">
                    <h1 className="text-2xl font-bold tracking-tight sm:text-3xl">My Profile</h1>
                    <p className="mt-1 wrap-break-word text-sm text-slate-600 dark:text-slate-300">{name || profile.email}</p>
                </div>
            </header>
            <ProfileSettings initialProfile={profile} />
        </div>
    );
}
