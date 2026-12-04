import { Boxes } from 'lucide-react';

/**
 * Stockly brand lockup: vivid-blue rounded-square icon mark + wordmark.
 */
export const Logo = ({ size = 'md', className = '' }) => {
    const iconBoxSize = size === 'lg' ? 'h-11 w-11 rounded-xl' : 'h-9 w-9 rounded-[10px]';
    const iconSize = size === 'lg' ? 'h-5 w-5' : 'h-[18px] w-[18px]';
    const textSize = size === 'lg' ? 'text-[22px]' : 'text-lg';

    return (
        <div className={`inline-flex items-center gap-3 select-none ${className}`}>
            <div
                className={`flex ${iconBoxSize} items-center justify-center text-white shadow-[0_8px_20px_rgba(31,92,255,0.32)] border border-white/15`}
                style={{
                    background: 'linear-gradient(180deg, var(--stockly-accent-hover) 0%, var(--stockly-accent) 100%)'
                }}
            >
                <Boxes className={iconSize} aria-hidden="true" />
            </div>
            <span
                className={`${textSize} font-semibold tracking-[-0.025em]`}
                style={{ color: 'var(--stockly-text-primary)' }}
            >
                Stockly
            </span>
        </div>
    );
};

export default Logo;
