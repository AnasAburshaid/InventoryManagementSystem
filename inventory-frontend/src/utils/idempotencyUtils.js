const fallbackStores = new Map();

function readStore(storageKey) {
    try {
        if (typeof sessionStorage !== 'undefined') {
            const raw = sessionStorage.getItem(storageKey);
            return raw ? JSON.parse(raw) : {};
        }
    } catch {
        // Ignore storage errors and fall back to memory
    }
    return fallbackStores.get(storageKey) || {};
}

function writeStore(storageKey, data) {
    try {
        if (typeof sessionStorage !== 'undefined') {
            sessionStorage.setItem(storageKey, JSON.stringify(data));
            return;
        }
    } catch {
        // Ignore storage errors and fall back to memory
    }
    fallbackStores.set(storageKey, data);
}

export function generateIdempotencyId(prefix = 'IDEM') {
    if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
        return crypto.randomUUID();
    }
    return `${prefix}-${Date.now()}-${Math.random().toString(36).slice(2, 10)}`;
}

export function getOrCreatePendingRef(storageKey, entityId, generator = generateIdempotencyId) {
    if (!entityId) return generator();
    const store = readStore(storageKey);
    if (store[entityId]) {
        return store[entityId];
    }
    const created = generator();
    store[entityId] = created;
    writeStore(storageKey, store);
    return created;
}

export function clearPendingRef(storageKey, entityId) {
    if (!entityId) return;
    const store = readStore(storageKey);
    if (entityId in store) {
        delete store[entityId];
        writeStore(storageKey, store);
    }
}
