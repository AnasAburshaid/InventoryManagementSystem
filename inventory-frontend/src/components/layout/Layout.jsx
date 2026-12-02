import { useState, useEffect } from 'react';
import { NavLink } from 'react-router-dom';
import { Menu } from 'lucide-react';
import { useAuth } from '../../context/AuthContext';
import Sidebar from './Sidebar';
import Navbar from './Navbar';
import CommandPalette from '../common/CommandPalette';
import AssistantDrawer from '../assistant/AssistantDrawer';

export const Layout = ({ children }) => {
    const { user } = useAuth();
    const [commandPaletteOpen, setCommandPaletteOpen] = useState(false);
    const [mobileNavigationOpen, setMobileNavigationOpen] = useState(false);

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
                <div className="flex items-center justify-between gap-3 border-b border-slate-200 bg-white px-4 py-2 dark:border-slate-700 dark:bg-slate-900 lg:hidden">
                    <button type="button" aria-label="Open navigation" aria-controls="application-sidebar" aria-expanded={mobileNavigationOpen}
                        onClick={() => setMobileNavigationOpen(open => !open)}
                        className="grid size-10 shrink-0 place-items-center rounded-lg border border-slate-200 dark:border-slate-700">
                        <Menu size={20} aria-hidden="true" />
                    </button>
                    <NavLink to="/profile" title="My Profile"
                        className="min-w-0 truncate rounded-md px-2 py-2 text-sm font-semibold hover:text-blue-600 focus-visible:outline-2 focus-visible:outline-blue-600 aria-[current=page]:text-blue-600 dark:hover:text-blue-400 dark:aria-[current=page]:text-blue-400">
                        {user?.fullName || user?.email || 'My Profile'}
                    </NavLink>
                    <button type="button" onClick={() => setCommandPaletteOpen(true)}
                        className="rounded-lg border border-slate-200 px-3 py-2 text-sm dark:border-slate-700">Search</button>
                </div>
                <div className="sticky top-0 z-20 hidden lg:block">
                    <Navbar
                        onOpenCommandPalette={() => setCommandPaletteOpen(true)}
                    />
                </div>
                <main className="flex-1 p-4 sm:p-6 lg:p-8 max-w-7xl w-full mx-auto min-w-0">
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
