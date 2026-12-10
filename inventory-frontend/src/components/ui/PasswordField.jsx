import { useState } from 'react';
import { Eye, EyeOff, Lock } from 'lucide-react';

/**
 * Accessible password input with leading lock icon, 44px minimum touch-target
 * visibility toggle, and inline validation feedback.
 */
export const PasswordField = ({
    id,
    label,
    error = '',
    className = '',
    ...inputProps
}) => {
    const [visible, setVisible] = useState(false);
    const errorId = error ? `${id}-error` : undefined;

    return (
        <div className={className}>
            <label
                htmlFor={id}
                className="block text-[13px] font-medium mb-2"
                style={{ color: 'var(--stockly-label)' }}
            >
                {label}
            </label>
            <div className="relative stockly-input-wrap">
                <Lock
                    className="stockly-input-icon pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 h-[18px] w-[18px] transition-colors duration-150"
                    style={{ color: 'var(--stockly-icon-muted)' }}
                    aria-hidden="true"
                />
                <input
                    id={id}
                    type={visible ? 'text' : 'password'}
                    aria-invalid={Boolean(error)}
                    aria-describedby={errorId}
                    className="stockly-input w-full pl-11 pr-12 text-[14px]"
                    {...inputProps}
                />
                <button
                    type="button"
                    onClick={() => setVisible((prev) => !prev)}
                    aria-label={visible ? 'Hide password' : 'Show password'}
                    aria-pressed={visible}
                    className="absolute right-0.5 top-1/2 -translate-y-1/2 flex h-11 w-11 items-center justify-center rounded-lg transition-colors duration-150 hover:text-slate-900 dark:hover:text-white focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#1F5CFF]/60 cursor-pointer"
                    style={{ color: 'var(--stockly-icon-muted)' }}
                >
                    {visible ? (
                        <EyeOff className="h-[18px] w-[18px]" aria-hidden="true" />
                    ) : (
                        <Eye className="h-[18px] w-[18px]" aria-hidden="true" />
                    )}
                </button>
            </div>
            {error && (
                <p
                    id={errorId}
                    role="status"
                    className="mt-1.5 text-xs font-medium"
                    style={{ color: 'var(--stockly-error-text)' }}
                >
                    {error}
                </p>
            )}
        </div>
    );
};

export default PasswordField;
