import api from './api';

export const userService = {
    async getAll() {
        const response = await api.get('/users');
        return response.data;
    },

    async create(data) {
        const response = await api.post('/users', data);
        return response.data;
    },

    async changeGlobalRole(id, globalRole) {
        const response = await api.patch(`/users/${id}/role`, { globalRole });
        return response.data;
    },

    async changeStatus(id, isActive) {
        const response = await api.patch(`/users/${id}/status`, { isActive });
        return response.data;
    },

    async assignWarehouse(data) {
        const response = await api.post('/warehouse-assignments', data);
        return response.data;
    },

    async changeWarehouseRole(assignmentId, role) {
        const response = await api.patch(`/warehouse-assignments/${assignmentId}/role`, { role });
        return response.data;
    },

    async changeWarehouseStatus(assignmentId, isActive) {
        const response = await api.patch(`/warehouse-assignments/${assignmentId}/status`, { isActive });
        return response.data;
    }
};

export default userService;
