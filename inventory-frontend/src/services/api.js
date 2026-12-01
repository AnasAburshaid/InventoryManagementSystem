import axios from 'axios';
import { authorizationFailure } from './authorizationFeedback';

const api = axios.create({
    // Updated to point to your exact C# port!
    baseURL: import.meta.env.VITE_API_BASE_URL || 'http://localhost:5068/api',
    headers: {
        'Content-Type': 'application/json',
    }
});

api.interceptors.request.use(
    (config) => {
        const token = localStorage.getItem('jwt_token');
        config.sessionToken = token;
        if (token) {
            config.headers.Authorization = `Bearer ${token}`;
        }
        return config;
    },
    (error) => {
        return Promise.reject(error);
    }
);

api.interceptors.response.use(undefined, (error) => {
    const status = error.response?.status;
    const path = error.config?.url;
    if (path !== '/auth/login' && (status === 401 || status === 403)) {
        return Promise.reject(authorizationFailure(status, error.config?.sessionToken, path !== '/auth/me'));
    }
    return Promise.reject(error);
});

export default api;
