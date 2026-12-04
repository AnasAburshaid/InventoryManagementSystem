/**
 * Primary SaaS action button with 48px height, top-to-bottom blue gradient,
 * hover lift, pressed state, and accessible loading spinner.
 */
export const Button = ({
    children,
    loading = false,
    disabled = false,
    type = 'button',
    className = '',
    ...buttonProps
}) => {
    return (
        <button
            type={type}
            disabled={disabled || loading}
            aria-busy={loading}
            className={`stockly-btn-primary inline-flex w-full items-center justify-center gap-2 px-5 text-[15px] font-semibold disabled:opacity-60 disabled:cursor-not-allowed cursor-pointer ${className}`}
            {...buttonProps}
        >
            {loading ? (
                <>
                    <span
                        className="h-5 w-5 animate-spin rounded-full border-2 border-white/90 border-t-transparent"
                        aria-hidden="true"
                    />
                    <span className="sr-only">Signing in...</span>
                </>
            ) : (
                children
            )}
        </button>
    );
};

export default Button;
