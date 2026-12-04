/**
 * Accessible dark-surface text input with leading icon, 48px height,
 * focus ring glow, and inline validation feedback.
 */
export const TextField = ({
    id,
    label,
    icon: Icon,
    error = '',
    className = '',
    inputRef,
    ...inputProps
}) => {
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
                {Icon && (
                    <Icon
                        className="stockly-input-icon pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 h-[18px] w-[18px] transition-colors duration-150"
                        style={{ color: 'var(--stockly-icon-muted)' }}
                        aria-hidden="true"
                    />
                )}
                <input
                    ref={inputRef}
                    id={id}
                    aria-invalid={Boolean(error)}
                    aria-describedby={errorId}
                    className={`stockly-input w-full ${Icon ? 'pl-11' : 'pl-4'} pr-4 text-[14px]`}
                    {...inputProps}
                />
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

export default TextField;
