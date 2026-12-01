import React, { useState, useEffect } from 'react';
import { NavLink, useNavigate } from 'react-router-dom';
import { Menu } from 'lucide-react';
import { useAuth } from '../../context/AuthContext';
import { navigationShortcuts } from '../../context/warehousePermissions';
import Sidebar from './Sidebar';
import Navbar from './Navbar';
import CommandPalette from '../common/CommandPalette';
import ShortcutsModal from '../common/ShortcutsModal';

export const Layout = ({ children }) => {
    const { user, permissions } = useAuth();
    const [commandPaletteOpen, setCommandPaletteOpen] = useState(false);
    const [shortcutsModalOpen, setShortcutsModalOpen] = useState(false);
    const [mobileNavigationOpen, setMobileNavigationOpen] = useState(false);
    const navigate = useNavigate();

    // Global keyboard shortcut listeners
    useEffect(() => {
        let lastKey = '';
        let lastKeyTime = 0;

        const handleKeyDown = (e) => {
            // Check if user is typing inside an input, textarea, or contentEditable element
            const tag = e.target.tagName?.toLowerCase();
            const isTyping = tag === 'input' || tag === 'textarea' || e.target.isContentEditable;

            // 1. Ctrl+K or Cmd+K: Open Command Palette
            if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
                e.preventDefault();
                setCommandPaletteOpen((prev) => !prev);
                return;
            }

            // 2. Escape: Close modals
            if (e.key === 'Escape') {
                if (commandPaletteOpen) {
                    e.preventDefault();
                    setCommandPaletteOpen(false);
                } else if (shortcutsModalOpen) {
                    e.preventDefault();
                    setShortcutsModalOpen(false);
                } else if (mobileNavigationOpen) {
                    e.preventDefault();
                    setMobileNavigationOpen(false);
                }
                return;
            }

            // If user is currently typing in an input, do not trigger sequence navigation shortcuts
            if (isTyping) return;

            // 3. Question mark '?': Open Shortcuts Guide
            if (e.key === '?' && !e.ctrlKey && !e.metaKey) {
                e.preventDefault();
                setShortcutsModalOpen(true);
                return;
            }

            // 4. G-sequences (e.g. 'g' then 'c' for Stock Counts)
            const now = Date.now();
            if (e.key.toLowerCase() === 'g') {
                lastKey = 'g';
                lastKeyTime = now;
                return;
            }

            if (lastKey === 'g' && now - lastKeyTime < 1000) {
                lastKey = '';
                const destination = navigationShortcuts[e.key.toLowerCase()];
                if (destination && permissions.canVisit(destination)) {
                    e.preventDefault();
                    navigate(destination);
                }
            }
        };

        window.addEventListener('keydown', handleKeyDown);
        return () => window.removeEventListener('keydown', handleKeyDown);
    }, [commandPaletteOpen, shortcutsModalOpen, mobileNavigationOpen, navigate, permissions]);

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
                }}
                onOpenShortcuts={() => {
                    setMobileNavigationOpen(false);
                    setShortcutsModalOpen(true);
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
                        onOpenShortcuts={() => setShortcutsModalOpen(true)}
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
                onOpenShortcuts={() => {
                    setCommandPaletteOpen(false);
                    setShortcutsModalOpen(true);
                }}
            />

            {/* Keyboard Shortcuts Cheatsheet Modal */}
            <ShortcutsModal
                isOpen={shortcutsModalOpen}
                onClose={() => setShortcutsModalOpen(false)}
            />
        </div>
    );
};

export default Layout;
