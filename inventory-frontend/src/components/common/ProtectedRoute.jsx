import { Navigate, useLocation, useNavigate } from 'react-router-dom';
import { useAuth } from '../../context/AuthContext';
import { forbiddenMessage } from '../../services/authorizationFeedback';
import AccessDialog from './AccessDialog';

export const ProtectedRoute = ({ children }) => {
    const { isAuthenticated, isLoading, profile, permissions, refreshProfile } = useAuth();
    const location = useLocation();
    const navigate = useNavigate();

    if (isLoading) {
        return (
            <div role="status" aria-label="Loading account permissions" className="flex h-screen w-full items-center justify-center">
                <div className="h-10 w-10 animate-spin rounded-full border-4 border-blue-600 border-t-transparent"></div>
            </div>
        );
    }

    if (!isAuthenticated) {
        return <Navigate to="/login" state={{ from: location }} replace />;
    }

    if (!profile) {
        return <main className="mx-auto max-w-md p-8 text-center">
            <p role="alert">Your account and warehouse access could not be loaded.</p>
            <button type="button" className="mt-4 rounded-lg bg-blue-700 px-4 py-2 text-white"
                onClick={refreshProfile}>Try again</button>
        </main>;
    }

    if (!permissions.canVisit(location.pathname)) {
        const role = permissions.requiredRole(location.pathname);
        let detail;
        if (location.pathname.startsWith('/warehouses/')) detail = 'This warehouse requires an active assignment.';
        else if (role === 'Supervisor') detail = 'This page requires Supervisor or Manager access at an assigned warehouse.';
        else if (role) detail = 'This page requires an active warehouse assignment.';
        return (
            <div className="min-h-screen bg-slate-50 dark:bg-slate-950">
                <AccessDialog title="Access restricted" message={forbiddenMessage} detail={detail}
                    onClose={() => navigate('/', { replace: true })} />
            </div>
        );
    }

    return children;
};

export default ProtectedRoute;
