import api from './api';
import { authorizationFailure } from './authorizationFeedback';

export const assistantService = {
    async actOnPurchaseOrderProposal(proposal, action, changes) {
        const path = '/warehouses/' + proposal.warehouseId + '/purchase-order-proposals/' + proposal.id;
        const body = { token: proposal.token, ...changes };
        const response = action === 'edit' ? await api.put(path, body) : await api.post(path + '/' + action, body);
        return response.data;
    },
    async actOnSalesOrderProposal(proposal, action, changes) {
        const path = '/warehouses/' + proposal.warehouseId + '/sales-order-proposals/' + proposal.id;
        const body = { token: proposal.token, ...changes };
        const response = action === 'edit' ? await api.put(path, body) : await api.post(path + '/' + action, body);
        return response.data;
    },
    async sendMessage(message, history = [], activeWarehouseId = null) {
        const response = await api.post('/assistant/chat', {
            message,
            history,
            activeWarehouseId
        });
        return response.data;
    },

    async streamChatMessage(message, history = [], activeWarehouseId = null, onEvent, signal) {
        const token = localStorage.getItem('jwt_token');
        const baseUrl = api.defaults.baseURL;

        const response = await fetch(`${baseUrl}/assistant/chat-stream`, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                ...(token ? { 'Authorization': `Bearer ${token}` } : {})
            },
            body: JSON.stringify({ message, history, activeWarehouseId }),
            signal
        });

        if (!response.ok) {
            if (response.status === 401 || response.status === 403) {
                throw authorizationFailure(response.status, token);
            }
            let errorText = await response.text();
            try {
                const error = JSON.parse(errorText);
                errorText = error?.message || error?.reply || response.statusText;
            } catch {
                // Non-JSON responses already have their text in errorText.
            }
            throw new Error(errorText || `Request failed with status ${response.status}`);
        }

        const reader = response.body.getReader();
        const decoder = new TextDecoder('utf-8');
        let buffer = '';
        let receivedTerminalEvent = false;

        try {
            while (true) {
                const { done, value } = await reader.read();
                if (done) break;

                buffer += decoder.decode(value, { stream: true });
                const lines = buffer.split('\n');
                buffer = lines.pop() || ''; // Keep trailing incomplete line

                let currentEvent = 'token';
                for (const line of lines) {
                    const trimmed = line.trim();
                    if (!trimmed) {
                        currentEvent = 'token';
                        continue;
                    }

                    if (trimmed.startsWith('event:')) {
                        currentEvent = trimmed.substring(6).trim();
                    } else if (trimmed.startsWith('data:')) {
                        const dataPayload = trimmed.substring(5).trim();
                        if (dataPayload === '[DONE]') {
                            receivedTerminalEvent = true;
                            onEvent?.({ event: 'done' });
                        } else {
                            try {
                                const parsed = JSON.parse(dataPayload);
                                const eventName = parsed.event || currentEvent;
                                if (eventName === 'done' || eventName === 'error') {
                                    receivedTerminalEvent = true;
                                }
                                onEvent?.({ ...parsed, event: eventName });
                            } catch (err) {
                                console.warn('Failed to process an assistant event:', err);
                            }
                        }
                    }
                }
            }

            if (!receivedTerminalEvent) {
                throw new Error('The assistant response was interrupted before completing. Please try again.');
            }
        } finally {
            reader.releaseLock();
        }
    },

    async getSuggestedPrompts() {
        const response = await api.get('/assistant/suggested-prompts');
        return response.data;
    }
};

export default assistantService;
