import { useState, useEffect } from 'react';
import { NavLink } from 'react-router-dom';
import { Menu, Search, Sun, Moon, Boxes } from 'lucide-react';
import { useAuth } from '../../context/AuthContext';
import { useTheme } from '../../context/ThemeContext';
import Sidebar from './Sidebar';
import Navbar from './Navbar';
import CommandPalette from '../common/CommandPalette';
import AssistantDrawer from '../assistant/AssistantDrawer';

export const Layout = ({ children }) => {
    const { user } = useAuth();
    const { isDark, toggleTheme } = useTheme();
    const [commandPaletteOpen, setCommandPaletteOpen] = useState(false);
    const [mobileNavigationOpen, setMobileNavigationOpen] = useState(false);

    useEffect(() => {
        if (!mobileNavigationOpen) return undefined;
        const prev = document.body.style.overflow;
        document.body.style.overflow = 'hidden';
        return () => {
            document.body.style.overflow = prev;
        };
    }, [mobileNavigationOpen]);

    useEffect(() => {
        const handleKeyDown = (e) => {
            if (e.key === 'Escape') {
                if (commandPaletteOpen) {
                    e.preventDefault();
                    setCommandPaletteOpen(false);
                } else if (mobileNavigationOpen) {
                    e.preventDefault();
                    setMobileNavigationOpen(false);
                }
            }
        };

        const handleToggleCommandPalette = () => setCommandPaletteOpen((prev) => !prev);
        window.addEventListener('keydown', handleKeyDown);
        window.addEventListener('toggle-command-palette', handleToggleCommandPalette);
        return () => {
            window.removeEventListener('keydown', handleKeyDown);
            window.removeEventListener('toggle-command-palette', handleToggleCommandPalette);
        };
    }, [commandPaletteOpen, mobileNavigationOpen]);

    return (
        <div className="min-h-screen bg-slate-50/70 dark:bg-[#0B1120] text-slate-800 dark:text-[#F1F5F9] flex selection:bg-blue-600 selection:text-white transition-colors duration-200 relative overflow-x-hidden">
            {/* Sidebar */}
            {mobileNavigationOpen && <button type="button" tabIndex={-1} aria-label="Dismiss navigation"
                className="fixed inset-0 z-20 bg-slate-950/60 lg:hidden" onClick={() => setMobileNavigationOpen(false)} />}
            <Sidebar mobileOpen={mobileNavigationOpen}
                onMobileClose={() => setMobileNavigationOpen(false)}
                onOpenCommandPalette={() => {
                    setMobileNavigationOpen(false);
                    setCommandPaletteOpen(true);
                }} />

            {/* Main Content Area */}
            <div className="flex-1 flex flex-col lg:pl-68 min-w-0">
                <header className="sticky top-0 z-20 flex h-14 items-center justify-between gap-2 border-b border-slate-200/90 bg-white/95 px-3 backdrop-blur-md dark:border-[#334155] dark:bg-[#111827]/95 lg:hidden">
                    <div className="flex items-center gap-2 min-w-0">
                        <button
                            type="button"
                            aria-label="Open navigation"
                            aria-controls="application-sidebar"
                            aria-expanded={mobileNavigationOpen}
                            onClick={() => setMobileNavigationOpen(open => !open)}
                            className="grid h-10 w-10 shrink-0 place-items-center rounded-xl border border-slate-200 bg-slate-50 text-slate-700 hover:bg-slate-100 dark:border-[#334155] dark:bg-[#1E293B] dark:text-slate-200"
                        >
                            <Menu size={20} aria-hidden="true" />
                        </button>
                        <NavLink to="/" className="flex items-center gap-2 min-w-0">
                            <span className="flex h-8 w-8 shrink-0 items-center justify-center rounded-lg bg-blue-600 text-white shadow-xs">
                                <Boxes className="h-4 w-4" aria-hidden="true" />
                            </span>
                            <span className="truncate text-sm font-bold tracking-tight text-slate-900 dark:text-white">
                                Stockly
                            </span>
                        </NavLink>
                    </div>
                    <div className="flex items-center gap-1.5 shrink-0">
                        <button
                            type="button"
                            aria-label="Search"
                            onClick={() => setCommandPaletteOpen(true)}
                            className="grid h-10 w-10 place-items-center rounded-xl border border-slate-200 bg-slate-50 text-slate-600 hover:bg-slate-100 dark:border-[#334155] dark:bg-[#1E293B] dark:text-slate-300"
                        >
                            <Search size={17} aria-hidden="true" />
                        </button>
                        <button
                            type="button"
                            onClick={toggleTheme}
                            aria-label={isDark ? 'Switch to light mode' : 'Switch to dark mode'}
                            className="grid h-10 w-10 place-items-center rounded-xl border border-slate-200 bg-slate-50 text-slate-600 dark:border-[#334155] dark:bg-[#1E293B] dark:text-amber-400"
                        >
                            {isDark ? <Sun size={17} aria-hidden="true" /> : <Moon size={17} aria-hidden="true" />}
                        </button>
                        <NavLink
                            to="/profile"
                            title="My Profile"
                            className="flex h-10 items-center gap-2 rounded-xl border border-slate-200 bg-slate-50 px-2.5 text-xs font-bold text-slate-800 hover:border-blue-400 aria-[current=page]:border-blue-500 dark:border-[#334155] dark:bg-[#1E293B] dark:text-[#F1F5F9]"
                        >
                            <span className="flex h-6 w-6 shrink-0 items-center justify-center rounded-md bg-blue-600 text-[11px] font-bold text-white">
                                {user?.fullName?.charAt(0) || user?.email?.charAt(0) || 'U'}
                            </span>
                            <span className="hidden sm:inline max-w-[110px] truncate">
                                {user?.fullName || user?.email || 'Profile'}
                            </span>
                        </NavLink>
                    </div>
                </header>
                <div className="sticky top-0 z-20 hidden lg:block">
                    <Navbar
                        onOpenCommandPalette={() => setCommandPaletteOpen(true)}
                    />
                </div>
                <main className="flex-1 p-3 sm:p-6 lg:p-8 max-w-7xl w-full mx-auto min-w-0 overflow-x-hidden">
                    {children}
                </main>
            </div>

            {/* Global Command Palette */}
            <CommandPalette
                isOpen={commandPaletteOpen}
                onClose={() => setCommandPaletteOpen(false)}
            />

            {/* Floating Inventory Assistant Drawer */}
            <AssistantDrawer />
        </div>
    );
};

export default Layout;
