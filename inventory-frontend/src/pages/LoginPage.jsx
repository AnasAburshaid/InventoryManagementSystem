import { useEffect, useRef, useState } from 'react';
import { useNavigate, useLocation } from 'react-router-dom';
import {
    Mail,
    ArrowRight,
    ClipboardList,
    ShoppingBag,
    ChartNoAxesCombined
} from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { Logo } from '../components/ui/Logo';
import { TextField } from '../components/ui/TextField';
import { PasswordField } from '../components/ui/PasswordField';
import { Button } from '../components/ui/Button';
import { Alert } from '../components/ui/Alert';

const REMEMBER_EMAIL_KEY = 'stockly_remember_email';
const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

const FEATURES = [
    { icon: ClipboardList, label: 'Stock ledger' },
    { icon: ShoppingBag, label: 'Procurement' },
    { icon: ChartNoAxesCombined, label: 'Forecasting' }
];

export const LoginPage = () => {
    const navigate = useNavigate();
    const location = useLocation();
    const { login } = useAuth();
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

    const from = location.state?.from?.pathname || '/';

    useEffect(() => {
        emailInputRef.current?.focus();
    }, []);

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
            {/* Subtle background grid & ambient blue glow */}
            <div className="pointer-events-none absolute inset-0 stockly-auth-grid" aria-hidden="true" />
            <div
                className="pointer-events-none absolute -top-24 -left-24 h-[440px] w-[440px] rounded-full blur-[120px]"
                style={{ backgroundColor: 'rgba(31, 92, 255, 0.16)' }}
                aria-hidden="true"
            />
            <div
                className="pointer-events-none absolute -bottom-32 right-0 h-[360px] w-[360px] rounded-full blur-[130px]"
                style={{ backgroundColor: 'rgba(58, 114, 255, 0.10)' }}
                aria-hidden="true"
            />

            <div className="relative z-10 w-full max-w-[1060px] grid grid-cols-1 lg:grid-cols-12 gap-10 lg:gap-14 items-center">
                {/* Left Column: Brand & concise value statement */}
                <section className="stockly-left-enter lg:col-span-6 space-y-6">
                    <Logo size="lg" />

                    <div className="space-y-4">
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
                            Real-time stock ledgers, vendor procurement, and demand forecasting in one calm command center.
                        </p>
                    </div>

                    <ul className="flex flex-wrap items-center gap-x-6 gap-y-3 pt-1">
                        {FEATURES.map(({ icon: Icon, label }) => (
                            <li
                                key={label}
                                className="inline-flex items-center gap-2 text-[14px] font-medium"
                                style={{ color: 'var(--stockly-text-secondary)' }}
                            >
                                <span
                                    className="flex h-7 w-7 items-center justify-center rounded-lg border"
                                    style={{
                                        backgroundColor: 'rgba(31, 92, 255, 0.12)',
                                        borderColor: 'rgba(31, 92, 255, 0.25)',
                                        color: '#60A5FA'
                                    }}
                                >
                                    <Icon className="h-3.5 w-3.5" aria-hidden="true" />
                                </span>
                                <span>{label}</span>
                            </li>
                        ))}
                    </ul>
                </section>

                {/* Right Column: Login Card */}
                <section className="lg:col-span-6 w-full max-w-[440px] mx-auto lg:ml-auto lg:mr-0">
                    <div className="stockly-auth-card p-7 sm:p-10">
                        <div className="mb-7">
                            <h2
                                className="text-[28px] font-semibold tracking-[-0.025em] leading-tight"
                                style={{ color: 'var(--stockly-text-primary)' }}
                            >
                                Sign in to Stockly
                            </h2>
                            <p
                                className="text-[14px] mt-1.5"
                                style={{ color: 'var(--stockly-text-muted)' }}
                            >
                                Enter your account credentials to continue.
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
                                        className="h-4 w-4 rounded border-white/20 bg-[#1A2438] text-[#1F5CFF] focus:ring-2 focus:ring-[#1F5CFF]/50 focus:ring-offset-0 cursor-pointer accent-[#1F5CFF]"
                                    />
                                    <span>Remember me</span>
                                </label>
                            </div>

                            <Button type="submit" loading={loading}>
                                <span>Sign in</span>
                                <ArrowRight className="h-4 w-4" aria-hidden="true" />
                            </Button>
                        </form>
                    </div>

                    <p
                        className="text-center mt-5 text-xs"
                        style={{ color: 'var(--stockly-icon-muted)' }}
                    >
                        Stockly &middot; Authorized access only
                    </p>
                </section>
            </div>
        </main>
    );
};

export default LoginPage;
