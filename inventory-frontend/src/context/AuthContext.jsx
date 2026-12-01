import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState } from 'react';
import authService from '../services/authService';
import { profileService } from '../services/profileService';
import { authorizationEvent, expiredMessage, forbiddenMessage } from '../services/authorizationFeedback';
import AccessDialog from '../components/common/AccessDialog';
import { createWarehousePermissions } from './warehousePermissions';

const AuthContext = createContext(null);

export const AuthProvider = ({ children }) => {
    const [user, setUser] = useState(() => authService.getCurrentUser());
    const [token, setToken] = useState(() => authService.getCurrentUser() ? authService.getToken() : null);
    const [profile, setProfile] = useState(null);
    const [profileError, setProfileError] = useState(false);
    const [accessNotice, setAccessNotice] = useState(null);
    const profileVersion = useRef(0);

    const applyProfile = useCallback((current, expectedToken) => {
        if (authService.getToken() !== expectedToken) return;
        profileVersion.current++;
        setProfile(current);
        setProfileError(false);
        const stored = authService.getCurrentUser();
        if (stored && current.displayName && stored.fullName !== current.displayName) {
            const updated = { ...stored, fullName: current.displayName };
            localStorage.setItem('user_info', JSON.stringify(updated));
            setUser(updated);
        }
    }, []);

    const refreshProfile = useCallback(async () => {
        if (!token || authService.getToken() !== token) return;
        const version = ++profileVersion.current;
        try {
            const current = await profileService.get();
            if (profileVersion.current === version) applyProfile(current, token);
        } catch {
            if (profileVersion.current === version && authService.getToken() === token)
                setProfileError(true);
        }
    }, [applyProfile, token]);

    useEffect(() => {
        void refreshProfile();
        window.addEventListener('focus', refreshProfile);
        return () => window.removeEventListener('focus', refreshProfile);
    }, [refreshProfile]);

    const login = async (email, password) => {
        const data = await authService.login(email, password);
        setAccessNotice(null);
        setProfile(null);
        setProfileError(false);
        setToken(data.accessToken);
        setUser(authService.getCurrentUser());
        return data;
    };

    const updateProfile = (current, data, previousToken) => {
        if (authService.getToken() !== previousToken) return;
        if (data) {
            setUser(authService.saveSession(data));
            setToken(data.accessToken);
        }
        applyProfile(current, data?.accessToken ?? previousToken);
    };

    const logout = useCallback(() => {
        profileVersion.current++;
        authService.logout();
        setToken(null);
        setUser(null);
        setProfile(null);
        setProfileError(false);
    }, []);

    useEffect(() => {
        const handleFailure = ({ detail }) => {
            if (!detail.token || detail.token !== authService.getToken()) return;
            setAccessNotice(detail.status);
            if (detail.status === 401) logout();
            else if (detail.refresh) void refreshProfile();
        };
        window.addEventListener(authorizationEvent, handleFailure);
        return () => window.removeEventListener(authorizationEvent, handleFailure);
    }, [logout, refreshProfile]);

    useEffect(() => {
        if (!token || !user?.expiresAt) return;
        const delay = Date.parse(user.expiresAt) - Date.now();
        if (!Number.isFinite(delay)) return;
        const timer = window.setTimeout(() => {
            if (authService.getToken() !== token) return;
            setAccessNotice(401);
            logout();
        }, Math.max(0, delay));
        return () => window.clearTimeout(timer);
    }, [logout, token, user?.expiresAt]);

    const permissions = useMemo(() => createWarehousePermissions(profile), [profile]);

    const value = {
        user,
        token,
        isAuthenticated: !!token,
        isLoading: Boolean(token && !profile && !profileError),
        profile,
        profileError,
        refreshProfile,
        permissions,
        login,
        updateProfile,
        logout
    };

    return (
        <AuthContext.Provider value={value}>
            {children}
            {accessNotice && (
                <AccessDialog title={accessNotice === 401 ? 'Session expired' : 'Access restricted'}
                    message={accessNotice === 401 ? expiredMessage : forbiddenMessage}
                    onClose={() => setAccessNotice(null)} />
            )}
        </AuthContext.Provider>
    );
};

export const useAuth = () => {
    const context = useContext(AuthContext);
    if (!context) {
        throw new Error('useAuth must be used within an AuthProvider');
    }
    return context;
};
