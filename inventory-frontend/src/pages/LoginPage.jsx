import { useEffect, useRef, useState } from 'react';
import { useNavigate, useLocation } from 'react-router-dom';
import {
    Mail,
    ArrowRight,
    ClipboardList,
    ShoppingBag,
    ChartNoAxesCombined,
    Sun,
    Moon
} from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { useTheme } from '../context/ThemeContext';
import api from '../services/api';
import { Logo } from '../components/ui/Logo';
import { TextField } from '../components/ui/TextField';
import { PasswordField } from '../components/ui/PasswordField';
import { Button } from '../components/ui/Button';
import { Alert } from '../components/ui/Alert';

const REMEMBER_EMAIL_KEY = 'stockly_remember_email';
const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

const FEATURES = [
    {
        icon: ClipboardList,
        title: 'Stock ledger',
        detail: 'Append-only warehouse movements with live on-hand balances.'
    },
    {
        icon: ShoppingBag,
        title: 'Procurement and receipts',
        detail: 'Purchase orders, goods receipts, and sales dispatch in sync.'
    },
    {
        icon: ChartNoAxesCombined,
        title: 'Demand forecasting',
        detail: 'Reorder alerts and replenishment planning across warehouses.'
    }
];

export const LoginPage = () => {
    const navigate = useNavigate();
    const location = useLocation();
    const { login } = useAuth();
    const { isDark, toggleTheme } = useTheme();
    const emailInputRef = useRef(null);

    const [email, setEmail] = useState(() => {
        try {
            return localStorage.getItem(REMEMBER_EMAIL_KEY) || '';
        } catch {
            return '';
        }
    });
    const [password, setPassword] = useState('');
    const [rememberMe, setRememberMe] = useState(() => {
        try {
            return Boolean(localStorage.getItem(REMEMBER_EMAIL_KEY));
        } catch {
            return false;
        }
    });

    const [touched, setTouched] = useState({ email: false, password: false });
    const [fieldErrors, setFieldErrors] = useState({ email: '', password: '' });
    const [banner, setBanner] = useState({ message: '', variant: 'error', key: 0 });
    const [loading, setLoading] = useState(false);
    const [slowWakeup, setSlowWakeup] = useState(false);

    const from = location.state?.from?.pathname || '/';

    useEffect(() => {
        emailInputRef.current?.focus();
        const apiRoot = (api.defaults.baseURL || '').replace(/\/api\/?$/i, '');
        if (apiRoot) {
            fetch(`${apiRoot}/health`, { method: 'GET', cache: 'no-store' }).catch(() => {});
        }
    }, []);

    useEffect(() => {
        if (!loading) {
            setSlowWakeup(false);
            return;
        }
        const timer = setTimeout(() => setSlowWakeup(true), 4000);
        return () => clearTimeout(timer);
    }, [loading]);

    const validateEmail = (value) => {
        const trimmed = value.trim();
        if (!trimmed) return 'Email address is required.';
        if (!EMAIL_PATTERN.test(trimmed)) return 'Enter a valid email address.';
        return '';
    };

    const validatePassword = (value) => {
        if (!value) return 'Password is required.';
        return '';
    };

    const handleEmailChange = (e) => {
        const next = e.target.value;
        setEmail(next);
        if (touched.email) {
            setFieldErrors((prev) => ({ ...prev, email: validateEmail(next) }));
        }
    };

    const handlePasswordChange = (e) => {
        const next = e.target.value;
        setPassword(next);
        if (touched.password) {
            setFieldErrors((prev) => ({ ...prev, password: validatePassword(next) }));
        }
    };

    const handleBlur = (field) => {
        setTouched((prev) => ({ ...prev, [field]: true }));
        if (field === 'email') {
            setFieldErrors((prev) => ({ ...prev, email: validateEmail(email) }));
        } else if (field === 'password') {
            setFieldErrors((prev) => ({ ...prev, password: validatePassword(password) }));
        }
    };

    const handleSubmit = async (e) => {
        e.preventDefault();

        const emailErr = validateEmail(email);
        const passwordErr = validatePassword(password);
        setTouched({ email: true, password: true });
        setFieldErrors({ email: emailErr, password: passwordErr });

        if (emailErr || passwordErr) {
            return;
        }

        setBanner((prev) => ({ ...prev, message: '' }));
        setLoading(true);

        try {
            if (rememberMe) {
                localStorage.setItem(REMEMBER_EMAIL_KEY, email.trim());
            } else {
                localStorage.removeItem(REMEMBER_EMAIL_KEY);
            }
        } catch {
            // Ignore storage errors in restricted browser contexts.
        }

        try {
            await login(email.trim(), password);
            navigate(from, { replace: true });
        } catch (err) {
            console.error('Login error:', err);
            const serverMsg = err.response?.data?.message || err.response?.data?.title;
            let errorMessage = 'Invalid email or password. Please try again.';
            if (serverMsg) {
                errorMessage = serverMsg;
            } else if (err.code === 'ERR_NETWORK') {
                errorMessage = 'Unable to reach the server. Please check your connection or try again shortly.';
            }

            setBanner((prev) => ({
                message: errorMessage,
                variant: 'error',
                key: prev.key + 1
            }));
        } finally {
            setLoading(false);
        }
    };

    return (
        <main className="stockly-auth-page min-h-screen w-full relative overflow-hidden flex items-center justify-center px-5 py-10 sm:px-8">
            {/* Subtle background grid & restrained ambient glow */}
            <div className="pointer-events-none absolute inset-0 stockly-auth-grid" aria-hidden="true" />
            <div
                className="pointer-events-none absolute -top-28 -left-28 h-[420px] w-[420px] rounded-full blur-[120px] opacity-100"
                style={{ backgroundColor: isDark ? 'rgba(31, 92, 255, 0.16)' : 'rgba(37, 99, 235, 0.22)' }}
                aria-hidden="true"
            />
            <div
                className="pointer-events-none absolute -bottom-32 right-0 h-[340px] w-[340px] rounded-full blur-[130px] opacity-100"
                style={{ backgroundColor: isDark ? 'rgba(58, 114, 255, 0.10)' : 'rgba(59, 130, 246, 0.16)' }}
                aria-hidden="true"
            />

            {/* Theme toggle */}
            <div className="absolute top-4 right-4 sm:top-6 sm:right-6 z-20">
                <button
                    type="button"
                    onClick={toggleTheme}
                    aria-label={isDark ? 'Switch to light mode' : 'Switch to dark mode'}
                    className="inline-flex items-center gap-2 rounded-xl border border-[#D8E1F0] bg-white/95 px-3 py-2 text-xs font-medium text-[#475569] shadow-[0_2px_8px_rgba(15,23,42,0.06)] backdrop-blur-sm transition hover:bg-white hover:text-[#0F172A] focus-visible:outline-none focus-visible:border-[#1F5CFF] focus-visible:ring-2 focus-visible:ring-[#1F5CFF]/50 dark:border-[rgba(148,163,184,0.16)] dark:bg-[rgba(15,23,42,0.88)] dark:text-slate-300 dark:shadow-xs dark:hover:bg-slate-800 dark:hover:text-white cursor-pointer"
                >
                    {isDark ? <Sun className="h-3.5 w-3.5 text-amber-400" /> : <Moon className="h-3.5 w-3.5 text-blue-600" />}
                    <span>{isDark ? 'Light mode' : 'Dark mode'}</span>
                </button>
            </div>

            <div className="relative z-10 w-full max-w-[1040px] grid grid-cols-1 lg:grid-cols-12 gap-10 lg:gap-14 items-center pt-8 sm:pt-0">
                {/* Left Column: Brand & operational manifest */}
                <section className="stockly-left-enter lg:col-span-6 space-y-6">
                    <Logo size="lg" />

                    <div className="space-y-3.5">
                        <h1
                            className="text-[32px] sm:text-[40px] xl:text-[44px] font-semibold tracking-[-0.03em] leading-[1.12] max-w-[500px]"
                            style={{ color: 'var(--stockly-text-primary)' }}
                        >
                            Warehouse and inventory control, unified.
                        </h1>
                        <p
                            className="text-[15px] sm:text-[16px] leading-relaxed max-w-[440px]"
                            style={{ color: 'var(--stockly-text-muted)' }}
                        >
                            Real-time stock ledgers, vendor procurement, and demand forecasting in one workspace.
                        </p>
                    </div>

                    <ul className="divide-y divide-slate-900/10 dark:divide-slate-800/80 border-t border-slate-900/10 dark:border-slate-800/80 pt-1 max-w-[460px]">
                        {FEATURES.map(({ icon: Icon, title, detail }) => (
                            <li key={title} className="flex items-start gap-3.5 py-3.5">
                                <span
                                    className="mt-0.5 flex h-8 w-8 shrink-0 items-center justify-center rounded-lg border border-blue-600/20 bg-blue-600/10 text-blue-600 dark:border-blue-500/25 dark:bg-blue-500/12 dark:text-blue-400"
                                >
                                    <Icon className="h-4 w-4" aria-hidden="true" />
                                </span>
                                <div className="min-w-0">
                                    <p
                                        className="text-[14px] font-semibold leading-snug"
                                        style={{ color: 'var(--stockly-text-primary)' }}
                                    >
                                        {title}
                                    </p>
                                    <p
                                        className="text-[13px] leading-snug mt-0.5"
                                        style={{ color: 'var(--stockly-text-muted)' }}
                                    >
                                        {detail}
                                    </p>
                                </div>
                            </li>
                        ))}
                    </ul>
                </section>

                {/* Right Column: Login Card */}
                <section className="lg:col-span-6 w-full max-w-[436px] mx-auto lg:ml-auto lg:mr-0">
                    <div className="stockly-auth-card p-7 sm:p-9">
                        <div className="mb-7">
                            <h2
                                className="text-[26px] sm:text-[28px] font-semibold tracking-[-0.025em] leading-tight"
                                style={{ color: 'var(--stockly-text-primary)' }}
                            >
                                Sign in to Stockly
                            </h2>
                            <p
                                className="text-[14px] mt-1.5"
                                style={{ color: 'var(--stockly-text-muted)' }}
                            >
                                Enter your credentials to access your warehouse workspace.
                            </p>
                        </div>

                        <Alert
                            message={banner.message}
                            variant={banner.variant}
                            shakeKey={banner.key}
                        />

                        <form onSubmit={handleSubmit} noValidate className="space-y-5">
                            <TextField
                                id="login-email"
                                inputRef={emailInputRef}
                                label="Email address"
                                icon={Mail}
                                type="email"
                                required
                                autoComplete="username"
                                value={email}
                                onChange={handleEmailChange}
                                onBlur={() => handleBlur('email')}
                                placeholder="name@company.com"
                                error={fieldErrors.email}
                            />

                            <PasswordField
                                id="login-password"
                                label="Password"
                                required
                                autoComplete="current-password"
                                value={password}
                                onChange={handlePasswordChange}
                                onBlur={() => handleBlur('password')}
                                placeholder="Enter your password"
                                error={fieldErrors.password}
                            />

                            <div>
                                <label
                                    htmlFor="remember-me"
                                    className="inline-flex min-h-[44px] items-center gap-2.5 text-[13px] font-medium cursor-pointer select-none"
                                    style={{ color: 'var(--stockly-text-muted)' }}
                                >
                                    <input
                                        id="remember-me"
                                        type="checkbox"
                                        checked={rememberMe}
                                        onChange={(e) => setRememberMe(e.target.checked)}
                                        className="h-4 w-4 rounded border border-[#D8E1F0] bg-white dark:border-[rgba(148,163,184,0.16)] dark:bg-[#141E33] text-[#1F5CFF] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#1F5CFF]/50 focus-visible:ring-offset-0 cursor-pointer accent-[#1F5CFF]"
                                    />
                                    <span>Remember me</span>
                                </label>
                            </div>

                            <Button type="submit" loading={loading}>
                                <span>Sign in</span>
                                <ArrowRight className="h-4 w-4" aria-hidden="true" />
                            </Button>

                            {loading && slowWakeup && (
                                <p
                                    role="status"
                                    className="text-center text-xs font-medium leading-relaxed"
                                    style={{ color: 'var(--stockly-text-muted)' }}
                                >
                                    Waking up the cloud server — first sign-in after idle time may take up to a minute.
                                </p>
                            )}
                        </form>
                    </div>

                    <p
                        className="text-center mt-5 text-xs"
                        style={{ color: 'var(--stockly-icon-muted)' }}
                    >
                        Authorized warehouse personnel only
                    </p>
                </section>
            </div>
        </main>
    );
};

export default LoginPage;
