import { AlertCircle, Info } from 'lucide-react';

/**
 * Smoothly collapsible inline alert banner with aria-live announcement
 * and single subtle shake on error appearance (no layout jump).
 */
export const Alert = ({
    message = '',
    variant = 'error',
    shakeKey = 0,
    className = ''
}) => {
    const isOpen = Boolean(message);
    const isError = variant === 'error';
    const Icon = isError ? AlertCircle : Info;

    return (
        <div
            className={`stockly-alert-collapse ${className}`}
            data-open={isOpen ? 'true' : 'false'}
            aria-live={isError ? 'assertive' : 'polite'}
            role={isError ? 'alert' : 'status'}
        >
            <div>
                {isOpen && (
                    <div
                        key={isError ? `err-${shakeKey}` : `info-${shakeKey}`}
                        className={`flex items-start gap-2.5 rounded-xl px-3.5 py-3 text-[13px] font-medium leading-relaxed ${
                            isError ? 'stockly-alert-error stockly-alert-shake' : 'stockly-alert-info'
                        }`}
                    >
                        <Icon className="h-4 w-4 shrink-0 mt-0.5" aria-hidden="true" />
                        <div className="flex-1">{message}</div>
                    </div>
                )}
            </div>
        </div>
    );
};

export default Alert;
