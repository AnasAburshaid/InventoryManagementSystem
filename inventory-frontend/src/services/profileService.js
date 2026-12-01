import api from './api';

export const profileService = {
    async get({ signal } = {}) {
        const response = await api.get('/auth/me', { signal });
        return response.data;
    },

    async update(account) {
        const response = await api.put('/auth/me', account);
        return response.data;
    },

    async changePassword(passwords) {
        await api.post('/auth/me/password', passwords);
    }
};
