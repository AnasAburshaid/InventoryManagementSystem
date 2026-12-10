import api from './api';

export const customerService = {
    async getAll() {
        const response = await api.get('/customers');
        return response.data;
    },

    async create(data) {
        const response = await api.post('/customers', data);
        return response.data;
    },

    async update(id, data) {
        const response = await api.put(`/customers/${id}`, data);
        return response.data;
    },

    async changeStatus(id, isActive) {
        const response = await api.patch(`/customers/${id}/status`, { isActive });
        return response.data;
    },

    async getDeleteCheck(id) {
        const response = await api.get(`/customers/${id}/delete-check`);
        return response.data;
    },

    async delete(id) {
        const response = await api.delete(`/customers/${id}`);
        return response.data;
    }
};

export default customerService;
