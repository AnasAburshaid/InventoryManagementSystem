import test from 'node:test';
import assert from 'node:assert/strict';
import { getOrCreatePendingRef, clearPendingRef } from './idempotencyUtils.js';

test('getOrCreatePendingRef persists the same reference across modal close/reopen and failed retries until cleared', () => {
    const storeKey = `test-pending-refs-${Date.now()}`;
    const poId = 'po-123';
    let counter = 0;
    const nextId = () => `ref-${++counter}`;

    // 1. Open modal -> generates first reference
    const firstRef = getOrCreatePendingRef(storeKey, poId, nextId);
    assert.equal(firstRef, 'ref-1');

    // 2. User closes modal without submitting (or request fails) and reopens modal -> must reuse ref-1
    const reopenedRef = getOrCreatePendingRef(storeKey, poId, nextId);
    assert.equal(reopenedRef, 'ref-1');

    // 3. Another retry for the same PO -> still ref-1
    const retryRef = getOrCreatePendingRef(storeKey, poId, nextId);
    assert.equal(retryRef, 'ref-1');

    // 4. Receipt succeeds -> clear pending reference
    clearPendingRef(storeKey, poId);

    // 5. Next genuinely new receipt operation on the same PO -> generates ref-2
    const nextOperationRef = getOrCreatePendingRef(storeKey, poId, nextId);
    assert.equal(nextOperationRef, 'ref-2');

    clearPendingRef(storeKey, poId);
});
