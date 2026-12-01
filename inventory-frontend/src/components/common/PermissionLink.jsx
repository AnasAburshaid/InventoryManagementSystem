import { Link } from 'react-router-dom';
import { useAuth } from '../../context/AuthContext';

export default function PermissionLink({ to, ...props }) {
    const { permissions } = useAuth();
    return permissions.canVisit(to) ? <Link to={to} {...props} /> : null;
}
